using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChromaDemo
{
    /// <summary>
    /// Owner-only dungeon interaction on the local player (Plan 6/7): raycasts from the camera up to
    /// InteractRange to find a dungeon view marker (Exit / Stairs / Relic / Part pickup / Body /
    /// Vendor station / Finale altar), resolves the prompt through DungeonRules/CombatRules/
    /// MonsterRules and sends intent to DungeonManager (or PlayerInventory.RequestBuyWithSpecialMoney
    /// for vendor shops) when E is pressed. E is context-sensitive: it acts on any actionable target
    /// (Exit while carrying a body on floor 1 revives it), and while carrying a body with no
    /// interactable target in sight it drops the carried body. Binds the scene DungeonHud to the
    /// active manager and pushes its prompt. Remote copies are disabled.
    /// </summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public sealed class DungeonInteractor : NetworkBehaviour
    {
        public const float DefaultInteractRange = DungeonRules.InteractionRange;

        [SerializeField] private Camera playerCamera;
        [SerializeField] private float interactRange = DefaultInteractRange;

        private InputAction _interactAction;
        private FirstPersonController _fpc;
        private PlayerInventory _inventory;
        private DungeonManager _manager;
        private EconomyManager _economy;
        private DungeonHud _hud;
        private bool _actionsEnabled;
        private ShopWindow _shopWindow;
        private bool _shopOpen;
        private bool _shopSellRelicsMode;
        private DungeonVendorKind _shopVendorKind;
        private ShopOfferKind _shopOfferKind;
        private string _shopItemId = string.Empty;

        /// <summary>True while the vendor shop window opened from this interactor is showing.</summary>
        public bool IsShopOpen => _shopOpen;

        public ShopWindow CurrentShopWindow => _shopWindow;

        private const int HitBufferSize = 32;
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[HitBufferSize];

        private DungeonExitView _hitExit;
        private DungeonStairsView _hitStairs;
        private DungeonRelicView _hitRelic;
        private DungeonVendorStationView _hitVendor;
        private DungeonFinaleAltarView _hitAltar;
        private DungeonBodyView _hitBody;
        private DungeonPartView _hitPart;

        public float InteractRange
        {
            get => interactRange;
            set => interactRange = Mathf.Max(0.1f, value);
        }

        public DungeonManager BoundManager => _manager;

        public PlayerInventory BoundInventory => _inventory;

        public DungeonPrompt CurrentPrompt { get; private set; } = DungeonPrompt.None;

        public bool CursorAllowsInteraction => _fpc == null || _fpc.IsCursorLocked;

        private void Awake()
        {
            _fpc = GetComponent<FirstPersonController>();
            _inventory = GetComponent<PlayerInventory>();
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>(true);
            }

            _interactAction = new InputAction("DungeonInteract", InputActionType.Button, "<Keyboard>/e");
        }

        private void OnEnable()
        {
            if (IsSpawned && IsOwner)
            {
                EnableActions();
            }
        }

        public override void OnNetworkSpawn()
        {
            enabled = IsOwner;
            if (IsOwner)
            {
                EnableActions();
            }
        }

        private void OnDisable()
        {
            DisableActions();
            if (_shopWindow != null && _shopWindow.IsOpen)
            {
                _shopWindow.Close();
            }

            _shopOpen = false;
            CurrentPrompt = DungeonPrompt.None;
            if (_hud != null)
            {
                if (_hud.BoundManager == _manager)
                {
                    _hud.Unbind();
                }

                _hud = null;
            }
        }

        public override void OnDestroy()
        {
            DisableActions();
            if (_interactAction != null)
            {
                _interactAction.Dispose();
                _interactAction = null;
            }

            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            if (!_actionsEnabled)
            {
                EnableActions();
            }

            EnsureManager();
            EnsureHud();

            if (_shopOpen)
            {
                // Vendor window owns the screen: E (again) or Esc/Close (handled inside the window) closes it.
                if (_shopWindow == null || !_shopWindow.IsOpen)
                {
                    CloseVendorShop();
                }
                else if (_interactAction != null && _interactAction.WasPressedThisFrame())
                {
                    _shopWindow.Close();
                }

                return;
            }

            if (!CursorAllowsInteraction)
            {
                CurrentPrompt = DungeonPrompt.None;
                PushPrompt();
                return;
            }

            DungeonPrompt prompt = RefreshPrompt();
            if (_interactAction != null && _interactAction.WasPressedThisFrame())
            {
                if (prompt.HasTarget && (prompt.Kind == DungeonPromptKind.VendorSell || prompt.Kind == DungeonPromptKind.VendorShop))
                {
                    OpenVendorShop(prompt.Kind, _hitVendor);
                }
                else if (prompt.IsActionable || (IsCarryingBodyLocal() && !prompt.HasTarget))
                {
                    TryInteract();
                }
            }
        }

        /// <summary>Opens the trade window for a dungeon vendor; trades happen from its Sell/Buy button.</summary>
        public void OpenVendorShop(DungeonPromptKind promptKind, DungeonVendorStationView vendor)
        {
            if (vendor == null || (promptKind != DungeonPromptKind.VendorSell && promptKind != DungeonPromptKind.VendorShop))
            {
                return;
            }

            if (_shopWindow == null)
            {
                _shopWindow = ShopWindow.Ensure();
            }

            _shopSellRelicsMode = promptKind == DungeonPromptKind.VendorSell;
            _shopVendorKind = vendor.Kind;
            _shopOfferKind = vendor.OfferKind;
            _shopItemId = vendor.ItemId ?? string.Empty;
            _shopOpen = true;
            if (_fpc != null)
            {
                _fpc.SetInputBlocked(true);
                _fpc.UnlockCursor();
            }

            CurrentPrompt = DungeonPrompt.None;
            PushPrompt();
            _shopWindow.Open(VendorShopTitle(), BuildVendorShopState);
            Sfx.Play2D(SfxId.UiClick);
        }

        private void CloseVendorShop()
        {
            _shopOpen = false;
            if (_fpc != null)
            {
                _fpc.SetInputBlocked(false);
                _fpc.LockCursor();
            }
        }

        private string VendorShopTitle()
        {
            if (_shopSellRelicsMode)
            {
                return "Relic Appraiser";
            }

            switch (_shopOfferKind)
            {
                case ShopOfferKind.Gear:
                    ItemDefinition item = ItemDatabase.Find(_shopItemId);
                    return item != null ? item.DisplayName : "Dungeon Vendor";
                case ShopOfferKind.ManaPotion:
                    return "Mana Potion";
                case ShopOfferKind.BagUpgrade:
                    return "Bag Upgrade";
                default:
                    return "Dungeon Vendor";
            }
        }

        private ShopWindowState BuildVendorShopState()
        {
            var state = new ShopWindowState { Title = VendorShopTitle(), Rows = new ShopWindowRow[0] };
            if (_manager == null || !_manager.IsSpawned)
            {
                return state;
            }

            EnsureEconomy();
            bool inDungeon = _manager.LocalPlayerStatus == DungeonPlayerStatus.InDungeon;
            int special = _economy != null ? _economy.SpecialMoney : 0;
            if (_shopSellRelicsMode)
            {
                int relicCount = _inventory != null ? _inventory.RelicCount : 0;
                int relicValue = _inventory != null ? _inventory.RelicValue : 0;
                DungeonPrompt prompt = DungeonRules.ResolveVendorSellPrompt(inDungeon, relicCount, relicValue);
                state.Info = "Special money: " + special + "   |   Relics carried: " + relicCount + " (value " + relicValue + ")";
                state.Rows = new[]
                {
                    new ShopWindowRow
                    {
                        Label = prompt.Text,
                        ButtonLabel = "Sell",
                        Enabled = prompt.IsActionable,
                        OnClick = () =>
                        {
                            if (_manager != null && _manager.IsSpawned)
                            {
                                _manager.RequestSellRelics();
                            }
                        },
                    },
                };
                return state;
            }

            if (_inventory == null || !_inventory.IsSpawned)
            {
                return state;
            }

            DungeonVendorKind vendorKind = _shopVendorKind;
            ShopOfferKind offerKind = _shopOfferKind;
            string itemId = _shopItemId;
            ItemDefinition item = offerKind == ShopOfferKind.Gear ? ItemDatabase.Find(itemId) : null;
            bool gameOver = _economy != null && _economy.IsGameOver;
            DungeonPrompt shopPrompt = DungeonRules.ResolveVendorShopPrompt(
                vendorKind,
                offerKind,
                itemId,
                item,
                special,
                inDungeon,
                gameOver,
                _inventory.Weight,
                _inventory.Capacity,
                offerKind == ShopOfferKind.Gear && _inventory.HasItem(itemId),
                _inventory.BagLevel);
            state.Info = "Special money: " + special + "   |   Weight: " + _inventory.Weight.ToString("F1") + "/" + _inventory.Capacity.ToString("F0") + " kg";
            state.Rows = new[]
            {
                new ShopWindowRow
                {
                    Label = shopPrompt.Text,
                    ButtonLabel = "Buy",
                    Enabled = shopPrompt.IsActionable,
                    OnClick = () =>
                    {
                        if (_inventory != null && _inventory.IsSpawned)
                        {
                            _inventory.RequestBuyWithSpecialMoney(offerKind, itemId);
                        }
                    },
                },
            };
            return state;
        }

        private bool IsCarryingBodyLocal()
        {
            if (_manager == null || !_manager.IsSpawned || NetworkManager == null)
            {
                return false;
            }

            return _manager.TryGetCarriedBody(NetworkManager.LocalClientId, out _);
        }

        public DungeonPrompt EvaluatePrompt()
        {
            DungeonPrompt prompt = DungeonPrompt.None;
            _hitExit = null;
            _hitStairs = null;
            _hitRelic = null;
            _hitVendor = null;
            _hitAltar = null;
            _hitBody = null;
            _hitPart = null;
            if (_manager != null && _manager.IsSpawned && playerCamera != null && playerCamera.gameObject.activeInHierarchy)
            {
                Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
                // Gather every hit (unsorted) with NonAlloc, ignore our own colliders, then take the nearest solid.
                int hitCount = Physics.RaycastNonAlloc(ray, _hitBuffer, InteractRange, ~0, QueryTriggerInteraction.Ignore);
                Collider nearest = null;
                float nearestDistance = float.MaxValue;
                for (int i = 0; i < hitCount; i++)
                {
                    Collider candidate = _hitBuffer[i].collider;
                    if (candidate == null || IsOwnCollider(candidate))
                    {
                        continue;
                    }

                    if (_hitBuffer[i].distance < nearestDistance)
                    {
                        nearestDistance = _hitBuffer[i].distance;
                        nearest = candidate;
                    }
                }

                if (nearest != null)
                {
                    bool inDungeon = _manager.LocalPlayerStatus == DungeonPlayerStatus.InDungeon;
                    int floor = _manager.LocalFloor;
                    float weight = _inventory != null ? _inventory.Weight : 0f;
                    float capacity = _inventory != null ? _inventory.Capacity : 0f;
                    ulong localClientId = _manager.NetworkManager != null ? _manager.NetworkManager.LocalClientId : 0UL;
                    bool carryingBody = _manager.TryGetCarriedBody(localClientId, out ulong carriedBodyId);
                    int carriedNumber = carryingBody ? _manager.GetPlayerNumber(carriedBodyId) : 0;

                    DungeonExitView exit = nearest.GetComponentInParent<DungeonExitView>();
                    if (exit != null)
                    {
                        _hitExit = exit;
                        prompt = DungeonRules.ResolveExitPrompt(inDungeon, floor, carryingBody, carriedNumber);
                    }
                    else
                    {
                        DungeonStairsView stairs = nearest.GetComponentInParent<DungeonStairsView>();
                        if (stairs != null)
                        {
                            _hitStairs = stairs;
                            prompt = DungeonRules.ResolveStairsPrompt(stairs.Direction, inDungeon, floor);
                        }
                        else
                        {
                            DungeonRelicView relic = nearest.GetComponentInParent<DungeonRelicView>();
                            if (relic != null)
                            {
                                _hitRelic = relic;
                                bool taken = !relic.gameObject.activeInHierarchy
                                    || (_manager.TryGetRelic(relic.RelicId, out DungeonRelicEntry entry) && entry.Taken);
                                prompt = DungeonRules.ResolveRelicPrompt(relic.Floor, taken, inDungeon, floor, weight, capacity);
                            }
                            else
                            {
                                DungeonPartView part = nearest.GetComponentInParent<DungeonPartView>();
                                if (part != null)
                                {
                                    _hitPart = part;
                                    bool foundPart = _manager.TryGetPart(part.DropId, out DungeonPartEntry partEntry);
                                    bool partTaken = !part.gameObject.activeInHierarchy || (foundPart && partEntry.Taken);
                                    prompt = MonsterRules.ResolvePartPrompt(
                                        partTaken,
                                        inDungeon,
                                        foundPart ? partEntry.Floor : 0,
                                        floor,
                                        part.PartKind,
                                        part.Count,
                                        weight,
                                        capacity);
                                }
                                else
                                {
                                    DungeonBodyView body = nearest.GetComponentInParent<DungeonBodyView>();
                                    if (body != null)
                                    {
                                        _hitBody = body;
                                        ulong bodyClientId = body.ClientId;
                                        bool bodyExists = _manager.TryGetPlayer(bodyClientId, out DungeonPlayerEntry bodyEntry);
                                        int bodyNumber = _manager.GetPlayerNumber(bodyClientId);
                                        prompt = CombatRules.ResolveBodyPrompt(
                                            inDungeon,
                                            floor,
                                            bodyExists ? bodyEntry.Floor : 0,
                                            bodyExists,
                                            bodyExists && bodyEntry.Status == DungeonPlayerStatus.Body,
                                            bodyNumber,
                                            carryingBody);
                                    }
                                    else
                                    {
                                        DungeonVendorStationView vendor = nearest.GetComponentInParent<DungeonVendorStationView>();
                                        if (vendor != null)
                                        {
                                            _hitVendor = vendor;
                                            if (vendor.Kind == DungeonVendorKind.SellRelics)
                                            {
                                                prompt = DungeonRules.ResolveVendorSellPrompt(
                                                    inDungeon,
                                                    _inventory != null ? _inventory.RelicCount : 0,
                                                    _inventory != null ? _inventory.RelicValue : 0);
                                            }
                                            else if (vendor.Kind == DungeonVendorKind.Shop)
                                            {
                                                EnsureEconomy();
                                                ItemDefinition item = vendor.OfferKind == ShopOfferKind.Gear ? ItemDatabase.Find(vendor.ItemId) : null;
                                                prompt = DungeonRules.ResolveVendorShopPrompt(
                                                    vendor.Kind,
                                                    vendor.OfferKind,
                                                    vendor.ItemId,
                                                    item,
                                                    _economy != null ? _economy.SpecialMoney : 0,
                                                    inDungeon,
                                                    _economy != null && _economy.IsGameOver,
                                                    weight,
                                                    capacity,
                                                    vendor.OfferKind == ShopOfferKind.Gear && _inventory != null && _inventory.HasItem(vendor.ItemId),
                                                    _inventory != null ? _inventory.BagLevel : 0);
                                            }
                                        }
                                        else
                                        {
                                            DungeonFinaleAltarView altar = nearest.GetComponentInParent<DungeonFinaleAltarView>();
                                            if (altar != null)
                                            {
                                                _hitAltar = altar;
                                                prompt = DungeonRules.ResolveFinaleAltarPrompt(inDungeon, floor, _manager.BossDefeated, _manager.Ending);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            CurrentPrompt = prompt;
            return prompt;
        }

        private bool IsOwnCollider(Collider collider)
        {
            Transform owner = collider.transform;
            return owner == transform || owner.IsChildOf(transform);
        }

        public bool TryInteract()
        {
            DungeonPrompt prompt = EvaluatePrompt();
            if (!IsSpawned || !IsOwner || !CursorAllowsInteraction || _manager == null)
            {
                return false;
            }

            if (!prompt.IsActionable)
            {
                if (!prompt.HasTarget && IsCarryingBodyLocal())
                {
                    _manager.RequestDropBody();
                    return true;
                }

                return false;
            }

            switch (prompt.Kind)
            {
                case DungeonPromptKind.Exit:
                    _manager.RequestExtract();
                    return true;
                case DungeonPromptKind.Stairs:
                    if (_hitStairs == null)
                    {
                        return false;
                    }

                    if (_hitStairs.Direction == DungeonStairsDirection.Up)
                    {
                        _manager.RequestAscend();
                    }
                    else
                    {
                        _manager.RequestDescend();
                    }

                    return true;
                case DungeonPromptKind.Relic:
                    if (_hitRelic == null)
                    {
                        return false;
                    }

                    _manager.RequestPickupRelic(_hitRelic.RelicId);
                    return true;
                case DungeonPromptKind.VendorSell:
                    _manager.RequestSellRelics();
                    return true;
                case DungeonPromptKind.VendorShop:
                    if (_hitVendor == null || _inventory == null)
                    {
                        return false;
                    }

                    _inventory.RequestBuyWithSpecialMoney(_hitVendor.OfferKind, _hitVendor.ItemId);
                    return true;
                case DungeonPromptKind.Revive:
                    _manager.RequestReviveCarried();
                    return true;
                case DungeonPromptKind.Part:
                    if (_hitPart == null)
                    {
                        return false;
                    }

                    _manager.RequestPickupPart(_hitPart.DropId);
                    return true;
                case DungeonPromptKind.Body:
                    if (_hitBody == null)
                    {
                        return false;
                    }

                    _manager.RequestPickupBody(_hitBody.ClientId);
                    return true;
                case DungeonPromptKind.FinaleAltar:
                    _manager.RequestClaimRoyalBlade();
                    return true;
                default:
                    return false;
            }
        }

        public DungeonPrompt RefreshPrompt()
        {
            if (!IsSpawned || !IsOwner)
            {
                return DungeonPrompt.None;
            }

            EnsureManager();
            EnsureHud();

            if (!CursorAllowsInteraction)
            {
                CurrentPrompt = DungeonPrompt.None;
                PushPrompt();
                return DungeonPrompt.None;
            }

            DungeonPrompt prompt = EvaluatePrompt();
            PushPrompt();
            return prompt;
        }

        private void EnsureManager()
        {
            if (_manager == null || !_manager.IsSpawned || _manager.NetworkManager != NetworkManager)
            {
                foreach (DungeonManager candidate in FindObjectsByType<DungeonManager>(FindObjectsSortMode.None))
                {
                    if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                    {
                        _manager = candidate;
                        return;
                    }
                }

                _manager = null;
            }
        }

        private void EnsureEconomy()
        {
            if (_economy == null || !_economy.IsSpawned || _economy.NetworkManager != NetworkManager)
            {
                foreach (EconomyManager candidate in FindObjectsByType<EconomyManager>(FindObjectsSortMode.None))
                {
                    if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                    {
                        _economy = candidate;
                        return;
                    }
                }

                _economy = null;
            }
        }

        private void EnsureHud()
        {
            if (_hud == null)
            {
                _hud = FindFirstObjectByType<DungeonHud>();
            }

            if (_hud != null && _manager != null && _hud.BoundManager != _manager)
            {
                _hud.Bind(_manager);
            }
        }

        private void PushPrompt()
        {
            if (_hud != null)
            {
                _hud.SetPrompt(CurrentPrompt.Text ?? string.Empty);
            }
        }

        private void EnableActions()
        {
            if (_actionsEnabled)
            {
                return;
            }

            if (_interactAction != null)
            {
                _interactAction.Enable();
            }

            _actionsEnabled = true;
        }

        private void DisableActions()
        {
            if (!_actionsEnabled)
            {
                return;
            }

            if (_interactAction != null)
            {
                _interactAction.Disable();
            }

            _actionsEnabled = false;
        }
    }
}
