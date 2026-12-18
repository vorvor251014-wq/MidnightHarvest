using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChromaDemo
{
    /// <summary>
    /// Owner-only item interaction on the local player: raycasts from the camera up to
    /// InteractRange to find an ItemShopView (E buys through PlayerInventory.RequestBuy), and
    /// handles F (use selected item), G (drink mana potion), Q (cycle selection) and T (drop
    /// selected). Binds the scene PlayerHud to the local inventory and pushes its shop prompt.
    /// Remote copies are disabled.
    /// </summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public sealed class ItemInteractor : NetworkBehaviour
    {
        public const float DefaultInteractRange = ItemRules.InteractRange;

        [SerializeField] private Camera playerCamera;
        [SerializeField] private float interactRange = DefaultInteractRange;

        private InputAction _interactAction;
        private InputAction _useAction;
        private InputAction _potionAction;
        private InputAction _cycleAction;
        private InputAction _dropAction;
        private InputAction _selectLeftAction;
        private InputAction _selectRightAction;
        private FirstPersonController _fpc;
        private PlayerInventory _inventory;
        private EconomyManager _economy;
        private PlayerHud _hud;
        private bool _actionsEnabled;
        private ShopWindow _shopWindow;
        private bool _shopOpen;
        private ShopOfferKind _shopOfferKind;
        private string _shopItemId = string.Empty;

        /// <summary>True while the shop window opened from this interactor is showing.</summary>
        public bool IsShopOpen => _shopOpen;

        public ShopWindow CurrentShopWindow => _shopWindow;

        private const int HitBufferSize = 16;
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[HitBufferSize];

        public float InteractRange
        {
            get => interactRange;
            set => interactRange = Mathf.Max(0.1f, value);
        }

        public PlayerInventory BoundInventory => _inventory;

        public EconomyManager BoundEconomy => _economy;

        public ShopPrompt CurrentPrompt { get; private set; } = ShopPrompt.None;

        public bool CursorAllowsInteraction => _fpc == null || _fpc.IsCursorLocked;

        private void Awake()
        {
            _fpc = GetComponent<FirstPersonController>();
            _inventory = GetComponent<PlayerInventory>();
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>(true);
            }

            _interactAction = new InputAction("ItemInteract", InputActionType.Button, "<Keyboard>/e");
            _useAction = new InputAction("ItemUse", InputActionType.Button, "<Keyboard>/f");
            _potionAction = new InputAction("ItemPotion", InputActionType.Button, "<Keyboard>/g");
            _cycleAction = new InputAction("ItemCycle", InputActionType.Button, "<Keyboard>/q");
            _dropAction = new InputAction("ItemDrop", InputActionType.Button, "<Keyboard>/t");
            // Keyboard number keys are named "1" / "2" in the Input System layout.
            _selectLeftAction = new InputAction("SelectHandLeft", InputActionType.Button, "<Keyboard>/1");
            _selectRightAction = new InputAction("SelectHandRight", InputActionType.Button, "<Keyboard>/2");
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
            CurrentPrompt = ShopPrompt.None;
            if (_hud != null)
            {
                if (_hud.BoundInventory == _inventory)
                {
                    _hud.Unbind();
                }

                _hud = null;
            }
        }

        public override void OnDestroy()
        {
            DisableActions();
            DisposeAction(ref _interactAction);
            DisposeAction(ref _useAction);
            DisposeAction(ref _potionAction);
            DisposeAction(ref _cycleAction);
            DisposeAction(ref _dropAction);
            DisposeAction(ref _selectLeftAction);
            DisposeAction(ref _selectRightAction);
            base.OnDestroy();
        }

        private static void DisposeAction(ref InputAction action)
        {
            if (action != null)
            {
                action.Dispose();
                action = null;
            }
        }

        public void BindEconomy(EconomyManager economy)
        {
            _economy = economy;
        }

        public void Unbind()
        {
            _economy = null;
            CurrentPrompt = ShopPrompt.None;
            PushPrompt();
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

            EnsureHud();

            if (_shopOpen)
            {
                // Shop window owns the screen: E (again) or Esc/Close (handled inside the window) closes it.
                if (_shopWindow == null || !_shopWindow.IsOpen)
                {
                    CloseShop();
                }
                else if (_interactAction != null && _interactAction.WasPressedThisFrame())
                {
                    _shopWindow.Close();
                }

                return;
            }

            if (!CursorAllowsInteraction)
            {
                CurrentPrompt = ShopPrompt.None;
                PushPrompt();
                return;
            }

            ShopPrompt prompt = RefreshPrompt();
            if (_inventory == null)
            {
                return;
            }

            if (prompt.HasTarget && _interactAction != null && _interactAction.WasPressedThisFrame() && _inventory != null)
            {
                OpenShop(prompt.OfferKind, prompt.ItemId);
            }

            if (_useAction != null && _useAction.WasPressedThisFrame())
            {
                _inventory.RequestUseSelected();
            }

            if (_potionAction != null && _potionAction.WasPressedThisFrame())
            {
                _inventory.RequestUseManaPotion();
            }

            if (_cycleAction != null && _cycleAction.WasPressedThisFrame())
            {
                _inventory.RequestCycleSelection();
            }

            if (_dropAction != null && _dropAction.WasPressedThisFrame())
            {
                _inventory.RequestDropSelected();
            }

            if (_selectLeftAction != null && _selectLeftAction.WasPressedThisFrame())
            {
                SelectHandSlot(0);
            }

            if (_selectRightAction != null && _selectRightAction.WasPressedThisFrame())
            {
                SelectHandSlot(1);
            }
        }

        /// <summary>
        /// Owner request: keys 1 / 2 select the item shown in the left / right Hand slot.
        /// Slot 0 (left) is the currently selected item (or the first item when nothing is
        /// selected yet). Slot 1 (right) is the next item in [Q] cycle order; with two carried
        /// items pressing 2 (and 1) toggles between them. Selection goes through the
        /// server-authoritative RequestSelectItem RPC (same as clicking a slot in the Inventory).
        /// </summary>
        public void SelectHandSlot(int slot)
        {
            if (_inventory == null || !_inventory.IsSpawned)
            {
                return;
            }

            int count = _inventory.ItemCount;
            if (count <= 0)
            {
                return;
            }

            int selected = _inventory.SelectedIndex;
            int target;
            if (slot == 0)
            {
                target = selected >= 0 && selected < count ? selected : 0;
            }
            else if (slot == 1)
            {
                if (count <= 1 || selected < 0)
                {
                    return; // the right Hand slot shows Empty
                }

                target = (selected + 1) % count;
            }
            else
            {
                return;
            }

            if (target == selected)
            {
                return;
            }

            _inventory.RequestSelectItem(target);
        }

        public ShopPrompt EvaluatePrompt()
        {
            ShopPrompt prompt = ShopPrompt.None;
            if (_inventory != null && _inventory.IsSpawned && playerCamera != null && playerCamera.gameObject.activeInHierarchy)
            {
                Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
                // Physics.Raycast reports a hit at distance 0 for the local player's own
                // CharacterController because the camera sits inside the capsule. Gather every hit
                // (unsorted) with NonAlloc, ignore our own colliders, then take the nearest solid.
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
                    ItemShopView view = nearest.GetComponentInParent<ItemShopView>();
                    if (view != null && view.OfferKind != ShopOfferKind.None)
                    {
                        EnsureEconomy();
                        int money = _economy != null ? _economy.Money : 0;
                        bool gameOver = _economy != null && _economy.IsGameOver;
                        ItemDefinition item = view.OfferKind == ShopOfferKind.Gear ? ItemDatabase.Find(view.ItemId) : null;
                        prompt = ItemRules.ResolveShopPrompt(
                            view.OfferKind,
                            view.ItemId,
                            item,
                            money,
                            gameOver,
                            _inventory.Weight,
                            _inventory.Capacity,
                            view.OfferKind == ShopOfferKind.Gear && _inventory.HasItem(view.ItemId),
                            _inventory.BagLevel);
                    }
                }
            }

            CurrentPrompt = prompt;
            return prompt;
        }

        /// <summary>Opens the trade window for an item shop station; purchases happen from its Buy button.</summary>
        public void OpenShop(ShopOfferKind offerKind, string itemId)
        {
            if (offerKind == ShopOfferKind.None)
            {
                return;
            }

            if (_shopWindow == null)
            {
                _shopWindow = ShopWindow.Ensure();
            }

            _shopOfferKind = offerKind;
            _shopItemId = itemId ?? string.Empty;
            _shopOpen = true;
            if (_fpc != null)
            {
                _fpc.SetInputBlocked(true);
                _fpc.UnlockCursor();
            }

            CurrentPrompt = ShopPrompt.None;
            PushPrompt();
            _shopWindow.Open(ShopTitle(_shopOfferKind, _shopItemId), BuildShopState);
            Sfx.Play2D(SfxId.UiClick);
        }

        private void CloseShop()
        {
            _shopOpen = false;
            if (_fpc != null)
            {
                _fpc.SetInputBlocked(false);
                _fpc.LockCursor();
            }
        }

        private static string ShopTitle(ShopOfferKind offerKind, string itemId)
        {
            switch (offerKind)
            {
                case ShopOfferKind.Gear:
                    ItemDefinition item = ItemDatabase.Find(itemId);
                    return item != null ? item.DisplayName : "Item Shop";
                case ShopOfferKind.ManaPotion:
                    return "Mana Potion";
                case ShopOfferKind.BagUpgrade:
                    return "Bag Upgrade";
                default:
                    return "Item Shop";
            }
        }

        private ShopWindowState BuildShopState()
        {
            var state = new ShopWindowState { Title = ShopTitle(_shopOfferKind, _shopItemId), Rows = new ShopWindowRow[0] };
            EnsureEconomy();
            if (_inventory == null || !_inventory.IsSpawned)
            {
                return state;
            }

            ItemDefinition item = _shopOfferKind == ShopOfferKind.Gear ? ItemDatabase.Find(_shopItemId) : null;
            int money = _economy != null ? _economy.Money : 0;
            bool gameOver = _economy != null && _economy.IsGameOver;
            ShopPrompt prompt = ItemRules.ResolveShopPrompt(
                _shopOfferKind,
                _shopItemId,
                item,
                money,
                gameOver,
                _inventory.Weight,
                _inventory.Capacity,
                _shopOfferKind == ShopOfferKind.Gear && _inventory.HasItem(_shopItemId),
                _inventory.BagLevel);
            state.Info = "Money: " + money + "   |   Weight: " + _inventory.Weight.ToString("F1") + "/" + _inventory.Capacity.ToString("F0") + " kg";
            ShopOfferKind kind = _shopOfferKind;
            string id = _shopItemId;
            state.Rows = new[]
            {
                new ShopWindowRow
                {
                    Label = prompt.Text,
                    ButtonLabel = "Buy",
                    Enabled = prompt.IsActionable,
                    OnClick = () =>
                    {
                        if (_inventory != null && _inventory.IsSpawned)
                        {
                            _inventory.RequestBuy(kind, id);
                        }
                    },
                },
            };
            return state;
        }

        private bool IsOwnCollider(Collider collider)
        {
            Transform owner = collider.transform;
            return owner == transform || owner.IsChildOf(transform);
        }

        public bool TryInteract()
        {
            ShopPrompt prompt = EvaluatePrompt();
            if (!IsSpawned || !IsOwner || !CursorAllowsInteraction || !prompt.IsActionable || _inventory == null)
            {
                return false;
            }

            _inventory.RequestBuy(prompt.OfferKind, prompt.ItemId);
            return true;
        }

        public ShopPrompt RefreshPrompt()
        {
            if (!IsSpawned || !IsOwner)
            {
                return ShopPrompt.None;
            }

            EnsureEconomy();
            EnsureHud();

            if (!CursorAllowsInteraction)
            {
                CurrentPrompt = ShopPrompt.None;
                PushPrompt();
                return ShopPrompt.None;
            }

            ShopPrompt prompt = EvaluatePrompt();
            PushPrompt();
            return prompt;
        }

        private void EnsureEconomy()
        {
            if (_economy == null || !_economy.IsSpawned || _economy.NetworkManager != NetworkManager)
            {
                foreach (EconomyManager candidate in FindObjectsByType<EconomyManager>(FindObjectsSortMode.None))
                {
                    if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                    {
                        BindEconomy(candidate);
                        return;
                    }
                }

                BindEconomy(null);
            }
        }

        private void EnsureHud()
        {
            if (_hud == null)
            {
                _hud = FindFirstObjectByType<PlayerHud>();
                if (_hud != null && _inventory != null)
                {
                    _hud.Bind(_inventory);
                }
            }

            // Owner decision: Tab opens the player's Inventory window. Make sure the local-only
            // window exists for the owner (host or client) without touching the prefab or scene.
            if (InventoryWindow.Instance == null)
            {
                InventoryWindow.Ensure();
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

            EnableAction(_interactAction);
            EnableAction(_useAction);
            EnableAction(_potionAction);
            EnableAction(_cycleAction);
            EnableAction(_dropAction);
            EnableAction(_selectLeftAction);
            EnableAction(_selectRightAction);
            _actionsEnabled = true;
        }

        private static void EnableAction(InputAction action)
        {
            if (action != null)
            {
                action.Enable();
            }
        }

        private void DisableActions()
        {
            if (!_actionsEnabled)
            {
                return;
            }

            DisableAction(_interactAction);
            DisableAction(_useAction);
            DisableAction(_potionAction);
            DisableAction(_cycleAction);
            DisableAction(_dropAction);
            DisableAction(_selectLeftAction);
            DisableAction(_selectRightAction);
            _actionsEnabled = false;
        }

        private static void DisableAction(InputAction action)
        {
            if (action != null)
            {
                action.Disable();
            }
        }
    }
}
