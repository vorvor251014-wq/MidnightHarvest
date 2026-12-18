using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChromaDemo
{
    /// <summary>
    /// Owner-only economy interaction on the local player: raycasts from the camera up to
    /// InteractRange, resolves the contextual prompt through EconomyRules and sends intent to the
    /// server with EconomyManager.RequestInteract when E is pressed. Game-over restart moved to
    /// the lobby flow (Plan 6.5, LobbyManager.ServerStartRound). Remote copies are disabled.
    /// </summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public sealed class EconomyInteractor : NetworkBehaviour
    {
        public const float DefaultInteractRange = EconomyRules.InteractRange;

        [SerializeField] private Camera playerCamera;
        [SerializeField] private float interactRange = DefaultInteractRange;

        private InputAction _interactAction;
        private FirstPersonController _fpc;
        private EconomyManager _economy;
        private EconomyHud _hud;
        private bool _actionsEnabled;
        private ShopWindow _shopWindow;
        private bool _shopOpen;
        private EconomyStationKind _shopStation;

        /// <summary>True while the shop window opened from this interactor is showing.</summary>
        public bool IsShopOpen => _shopOpen;

        public ShopWindow CurrentShopWindow => _shopWindow;

        public float InteractRange
        {
            get => interactRange;
            set => interactRange = Mathf.Max(0.1f, value);
        }

        public EconomyManager BoundEconomy => _economy;

        public EconomyPrompt CurrentPrompt { get; private set; } = EconomyPrompt.None;

        public bool CursorAllowsInteraction => _fpc == null || _fpc.IsCursorLocked;

        private void Awake()
        {
            _fpc = GetComponent<FirstPersonController>();
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>(true);
            }

            _interactAction = new InputAction("EconomyInteract", InputActionType.Button, "<Keyboard>/e");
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
            CurrentPrompt = EconomyPrompt.None;
            PushPrompt();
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

        public void Bind(EconomyManager economy)
        {
            _economy = economy;
        }

        public void Unbind()
        {
            _economy = null;
            CurrentPrompt = EconomyPrompt.None;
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

            if (_hud == null)
            {
                _hud = FindFirstObjectByType<EconomyHud>();
            }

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
                CurrentPrompt = EconomyPrompt.None;
                PushPrompt();
                return;
            }

            EconomyPrompt prompt = RefreshPrompt();
            if (_interactAction != null && _interactAction.WasPressedThisFrame()
                && prompt.HasTarget && prompt.Status != EconomyActionResult.GameOver && _economy != null)
            {
                OpenShop(prompt.Station);
            }
        }

        /// <summary>Opens the trade window for an economy station; purchases happen from its buttons.</summary>
        public void OpenShop(EconomyStationKind station)
        {
            if (station == EconomyStationKind.None)
            {
                return;
            }

            if (_shopWindow == null)
            {
                _shopWindow = ShopWindow.Ensure();
            }

            _shopStation = station;
            _shopOpen = true;
            if (_fpc != null)
            {
                _fpc.SetInputBlocked(true);
                _fpc.UnlockCursor();
            }

            CurrentPrompt = EconomyPrompt.None;
            PushPrompt();
            _shopWindow.Open(ShopTitle(station), BuildShopState);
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

        private static string ShopTitle(EconomyStationKind station)
        {
            switch (station)
            {
                case EconomyStationKind.SeedShop:
                    return "Seed Stall";
                case EconomyStationKind.RiceBuyer:
                    return "Rice Buyer";
                case EconomyStationKind.TaxCollector:
                    return "Tax Collector";
                default:
                    return "Shop";
            }
        }

        private ShopWindowState BuildShopState()
        {
            var state = new ShopWindowState { Title = ShopTitle(_shopStation), Rows = new ShopWindowRow[0] };
            if (_economy == null || !_economy.IsSpawned)
            {
                _economy = FindSpawnedEconomy();
            }

            if (_economy == null || !_economy.IsSpawned)
            {
                return state;
            }

            EconomyPrompt prompt = EconomyRules.ResolvePrompt(
                _shopStation,
                _economy.Money,
                _economy.RiceStock,
                _economy.CurrentTax,
                _economy.RoundPaid,
                _economy.Debt,
                _economy.IsGameOver);
            string buttonLabel = _shopStation == EconomyStationKind.SeedShop ? "Buy"
                : _shopStation == EconomyStationKind.RiceBuyer ? "Sell" : "Pay";
            string info = "Money: " + _economy.Money;
            if (_shopStation == EconomyStationKind.TaxCollector)
            {
                info += "   |   Tax due Day " + _economy.DueDay + ": " + _economy.CurrentTax + "   |   Debt: " + _economy.Debt;
            }
            else if (_shopStation == EconomyStationKind.RiceBuyer)
            {
                info += "   |   Rice in store: " + _economy.RiceStock;
            }

            state.Info = info;
            EconomyStationKind station = _shopStation;
            state.Rows = new[]
            {
                new ShopWindowRow
                {
                    Label = prompt.Text,
                    ButtonLabel = buttonLabel,
                    Enabled = prompt.IsActionable,
                    OnClick = () =>
                    {
                        if (_economy != null && _economy.IsSpawned)
                        {
                            _economy.RequestInteract(station);
                        }
                    },
                },
            };
            return state;
        }

        private const int HitBufferSize = 16;
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[HitBufferSize];

        public EconomyPrompt EvaluatePrompt()
        {
            EconomyPrompt prompt = EconomyPrompt.None;
            if (_economy != null && _economy.IsSpawned && playerCamera != null && playerCamera.gameObject.activeInHierarchy)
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
                    EconomyStationView view = nearest.GetComponentInParent<EconomyStationView>();
                    if (view != null && view.Kind != EconomyStationKind.None)
                    {
                        prompt = EconomyRules.ResolvePrompt(
                            view.Kind,
                            _economy.Money,
                            _economy.RiceStock,
                            _economy.CurrentTax,
                            _economy.RoundPaid,
                            _economy.Debt,
                            _economy.IsGameOver);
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
            EconomyPrompt prompt = EvaluatePrompt();
            if (!prompt.IsActionable || _economy == null)
            {
                return false;
            }

            _economy.RequestInteract(prompt.Station);
            return true;
        }

        public EconomyPrompt RefreshPrompt()
        {
            if (!IsSpawned || !IsOwner)
            {
                return EconomyPrompt.None;
            }

            if (_economy == null || !_economy.IsSpawned)
            {
                _economy = FindSpawnedEconomy();
            }

            if (_hud == null)
            {
                _hud = FindFirstObjectByType<EconomyHud>();
            }

            EconomyPrompt prompt = EvaluatePrompt();
            PushPrompt();
            return prompt;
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

        private EconomyManager FindSpawnedEconomy()
        {
            foreach (EconomyManager candidate in FindObjectsByType<EconomyManager>(FindObjectsSortMode.None))
            {
                if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                {
                    return candidate;
                }
            }

            return null;
        }
    }
}
