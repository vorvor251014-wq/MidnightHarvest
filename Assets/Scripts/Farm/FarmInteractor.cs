using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChromaDemo
{
    /// <summary>
    /// Owner-only farm interaction on the local player: raycasts from the camera up to
    /// InteractRange, resolves the contextual prompt through FarmRules and sends intent to the
    /// server with FarmManager.RequestInteract when E is pressed. Remote copies are disabled.
    /// </summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public sealed class FarmInteractor : NetworkBehaviour
    {
        public const float DefaultInteractRange = FarmRules.InteractRange;

        [SerializeField] private Camera playerCamera;
        [SerializeField] private float interactRange = DefaultInteractRange;

        private InputAction _interactAction;
        private FirstPersonController _fpc;
        private FarmManager _farm;
        private FarmHud _hud;
        private bool _actionEnabled;
        private ShopWindow _shopWindow;
        private bool _shopOpen;

        /// <summary>True while the farm expansion window opened by this interactor is showing.</summary>
        public bool IsShopOpen => _shopOpen;

        public ShopWindow CurrentShopWindow => _shopWindow;

        public float InteractRange
        {
            get => interactRange;
            set => interactRange = Mathf.Max(0.1f, value);
        }

        public FarmManager BoundFarm => _farm;

        public FarmPrompt CurrentPrompt { get; private set; } = FarmPrompt.None;

        public bool CursorAllowsInteraction => _fpc == null || _fpc.IsCursorLocked;

        private void Awake()
        {
            _fpc = GetComponent<FirstPersonController>();
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>(true);
            }

            _interactAction = new InputAction("FarmInteract", InputActionType.Button, "<Keyboard>/e");
        }

        private void OnEnable()
        {
            if (IsSpawned && IsOwner)
            {
                EnableAction();
            }
        }

        public override void OnNetworkSpawn()
        {
            enabled = IsOwner;
            if (IsOwner)
            {
                EnableAction();
            }
        }

        private void OnDisable()
        {
            DisableAction();
            if (_shopWindow != null && _shopWindow.IsOpen)
            {
                _shopWindow.Close();
            }

            _shopOpen = false;
            CurrentPrompt = FarmPrompt.None;
            PushPrompt();
        }

        public override void OnDestroy()
        {
            DisableAction();
            if (_interactAction != null)
            {
                _interactAction.Dispose();
                _interactAction = null;
            }

            base.OnDestroy();
        }

        public void Bind(FarmManager farm)
        {
            _farm = farm;
        }

        public void Unbind()
        {
            _farm = null;
            CurrentPrompt = FarmPrompt.None;
            PushPrompt();
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            if (!_actionEnabled)
            {
                EnableAction();
            }

            if (_hud == null)
            {
                _hud = FindFirstObjectByType<FarmHud>();
            }

            if (_shopOpen)
            {
                // Expansion window owns the screen: E (again) or Esc/Close (handled inside the window) closes it.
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
                CurrentPrompt = FarmPrompt.None;
                PushPrompt();
                return;
            }

            FarmPrompt prompt = RefreshPrompt();
            if (_interactAction == null || !_interactAction.WasPressedThisFrame())
            {
                return;
            }

            if (prompt.IsActionable && _farm != null)
            {
                _farm.RequestInteract(prompt.PlotIndex);
            }
            else if (prompt.HasTarget && prompt.Status == FarmActionResult.PlotLocked && _farm != null)
            {
                OpenExpansionShop();
            }
        }

        /// <summary>Opens the Farm Expansion trade window (buy the next locked field).</summary>
        public void OpenExpansionShop()
        {
            if (_shopWindow == null)
            {
                _shopWindow = ShopWindow.Ensure();
            }

            _shopOpen = true;
            if (_fpc != null)
            {
                _fpc.SetInputBlocked(true);
                _fpc.UnlockCursor();
            }

            CurrentPrompt = FarmPrompt.None;
            PushPrompt();
            _shopWindow.Open(FarmRules.ExpansionShopTitle, BuildExpansionState);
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

        private ShopWindowState BuildExpansionState()
        {
            var state = new ShopWindowState { Title = FarmRules.ExpansionShopTitle, Rows = new ShopWindowRow[0] };
            if (_farm == null || !_farm.IsSpawned)
            {
                _farm = FindSpawnedFarm();
            }

            if (_farm == null || !_farm.IsSpawned)
            {
                return state;
            }

            int money = 0;
            EconomyManager economy = FindFirstObjectByType<EconomyManager>();
            if (economy != null && economy.IsSpawned)
            {
                money = economy.Money;
            }

            int unlockedFields = _farm.UnlockedFieldCount;
            int unlockedSquares = _farm.UnlockedPlotCount;
            int totalSquares = _farm.PlotCount;
            state.Info = FarmRules.ExpansionInfoLine(money, unlockedFields, unlockedSquares, totalSquares);
            if (!_farm.CanExpand)
            {
                state.Rows = new[]
                {
                    new ShopWindowRow
                    {
                        Label = FarmRules.AllUnlockedRowText,
                        ButtonLabel = FarmRules.ExpansionButtonLabel,
                        Enabled = false,
                        OnClick = null,
                    },
                };
                return state;
            }

            int nextField = _farm.NextUnlockFieldIndex;
            int cost = _farm.NextUnlockCost;
            bool open = _farm.IsFarmOpen;
            bool enabled = open && economy != null && economy.IsSpawned && money >= cost;
            string label = open
                ? FarmRules.ExpansionRowLabel(nextField, cost)
                : "Farm closed at night";
            state.Rows = new[]
            {
                new ShopWindowRow
                {
                    Label = label,
                    ButtonLabel = FarmRules.ExpansionButtonLabel,
                    Enabled = enabled,
                    OnClick = () =>
                    {
                        if (_farm != null && _farm.IsSpawned)
                        {
                            _farm.RequestUnlockNextPlot();
                        }
                    },
                },
            };
            return state;
        }

        private const int HitBufferSize = 16;
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[HitBufferSize];

        public FarmPrompt EvaluatePrompt()
        {
            FarmPrompt prompt = FarmPrompt.None;
            if (_farm != null && _farm.IsSpawned && playerCamera != null && playerCamera.gameObject.activeInHierarchy)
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
                    FarmPlotView view = nearest.GetComponentInParent<FarmPlotView>();
                    if (view != null && view.PlotIndex >= 0 && view.PlotIndex < _farm.PlotCount)
                    {
                        int index = view.PlotIndex;
                        if (_farm.IsSeized)
                        {
                            prompt = new FarmPrompt(true, index, FarmAction.None, FarmActionResult.FarmClosed, FarmRules.SeizedPromptText);
                        }
                        else if (!_farm.IsPlotUnlocked(index))
                        {
                            prompt = FarmRules.ResolveLockedPrompt(index, _farm.UnlockedFieldCount, _farm.IsFarmOpen);
                        }
                        else
                        {
                            prompt = FarmRules.ResolvePrompt(
                                _farm.GetPlot(index), index, _farm.IsFarmOpen, _farm.SeedStock, _farm.FertilizerStock);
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
            FarmPrompt prompt = EvaluatePrompt();
            if (_farm == null || !prompt.HasTarget)
            {
                return false;
            }

            if (prompt.Status == FarmActionResult.PlotLocked)
            {
                OpenExpansionShop();
                return true;
            }

            if (!prompt.IsActionable)
            {
                return false;
            }

            _farm.RequestInteract(prompt.PlotIndex);
            return true;
        }

        public FarmPrompt RefreshPrompt()
        {
            if (!IsSpawned || !IsOwner)
            {
                return FarmPrompt.None;
            }

            if (_farm == null || !_farm.IsSpawned)
            {
                _farm = FindSpawnedFarm();
            }

            if (_hud == null)
            {
                _hud = FindFirstObjectByType<FarmHud>();
            }

            FarmPrompt prompt = EvaluatePrompt();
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

        private void EnableAction()
        {
            if (_actionEnabled || _interactAction == null)
            {
                return;
            }

            _interactAction.Enable();
            _actionEnabled = true;
        }

        private void DisableAction()
        {
            if (!_actionEnabled || _interactAction == null)
            {
                return;
            }

            _interactAction.Disable();
            _actionEnabled = false;
        }

        private FarmManager FindSpawnedFarm()
        {
            foreach (FarmManager candidate in FindObjectsByType<FarmManager>(FindObjectsSortMode.None))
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
