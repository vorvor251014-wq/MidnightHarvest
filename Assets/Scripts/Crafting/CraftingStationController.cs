using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChromaDemo
{
    /// <summary>
    /// Local-player workbench interaction for the CraftingTable prefab (Plan 8, Mode A): the
    /// table is a plain scene object (not networked), so every peer runs this controller against
    /// its own local player. Raycasts up to 4 m for a CraftingTableView collider, shows the
    /// workbench prompt, and on E opens CraftingHud (blocking FirstPersonController input and
    /// unlocking the cursor until Close/Esc). Crafting itself is still server-authoritative via
    /// PlayerInventory.RequestCraft. Safe without a session/player or without a CraftingHud.
    /// </summary>
    [RequireComponent(typeof(CraftingTableView))]
    public sealed class CraftingStationController : MonoBehaviour
    {
        public const float DefaultInteractRange = CraftRules.InteractRange;

        [SerializeField] private float interactRange = DefaultInteractRange;

        private InputAction _openAction;
        private InputAction _closeAction;
        private CraftingHud _hud;
        private PlayerInventory _inventory;
        private FarmManager _farm;
        private EconomyManager _economy;
        private FirstPersonController _fpc;
        private Camera _camera;
        private Transform _playerRoot;
        private bool _fpcBlockedByPanel;
        private bool _restoreFpcPending;
        private int _restoreFpcFrame;

        private const int HitBufferSize = 16;
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[HitBufferSize];

        public float InteractRange
        {
            get => interactRange;
            set => interactRange = Mathf.Max(0.1f, value);
        }

        public CraftPrompt CurrentPrompt { get; private set; } = CraftPrompt.None;

        public bool IsPanelOpen { get; private set; }

        public CraftingHud BoundHud => _hud;

        public PlayerInventory BoundInventory => _inventory;

        public bool CursorAllowsInteraction => _fpc == null || (_fpc.IsCursorLocked && !_fpc.IsInputBlocked);

        private void Awake()
        {
            _hud = GetComponentInChildren<CraftingHud>(true);
            _openAction = new InputAction("CraftOpen", InputActionType.Button, "<Keyboard>/e");
            _closeAction = new InputAction("CraftClose", InputActionType.Button, "<Keyboard>/escape");
            if (_hud != null)
            {
                _hud.RecipeClicked += HandleRecipeClicked;
                _hud.CloseRequested += ClosePanel;
            }
        }

        private void OnEnable()
        {
            EnableAction(_openAction);
            EnableAction(_closeAction);
        }

        private void OnDisable()
        {
            if (IsPanelOpen)
            {
                ClosePanelInternal(true);
            }

            CurrentPrompt = CraftPrompt.None;
            if (_hud != null)
            {
                _hud.ShowPrompt(string.Empty);
            }

            DisableAction(_openAction);
            DisableAction(_closeAction);
        }

        private void OnDestroy()
        {
            if (_hud != null)
            {
                _hud.RecipeClicked -= HandleRecipeClicked;
                _hud.CloseRequested -= ClosePanel;
            }

            if (_openAction != null)
            {
                _openAction.Dispose();
                _openAction = null;
            }

            if (_closeAction != null)
            {
                _closeAction.Dispose();
                _closeAction = null;
            }
        }

        private static void EnableAction(InputAction action)
        {
            if (action != null)
            {
                action.Enable();
            }
        }

        private static void DisableAction(InputAction action)
        {
            if (action != null)
            {
                action.Disable();
            }
        }

        private bool ResolveLocalPlayer()
        {
            foreach (NetworkManager candidate in FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate == null || !candidate.IsListening || candidate.LocalClient == null || candidate.LocalClient.PlayerObject == null)
                {
                    continue;
                }

                GameObject playerObject = candidate.LocalClient.PlayerObject.gameObject;
                _playerRoot = playerObject.transform;
                _inventory = playerObject.GetComponent<PlayerInventory>();
                _fpc = playerObject.GetComponent<FirstPersonController>();
                if (_camera == null || _camera.transform.IsChildOf(_playerRoot) == false)
                {
                    _camera = playerObject.GetComponentInChildren<Camera>(true);
                }

                return _inventory != null;
            }

            _playerRoot = null;
            _inventory = null;
            _fpc = null;
            _camera = null;
            return false;
        }

        private void EnsureManagers()
        {
            NetworkManager nm = _inventory != null ? _inventory.NetworkManager : null;
            if (nm == null)
            {
                _farm = null;
                _economy = null;
                return;
            }

            if (_farm == null || !_farm.IsSpawned || _farm.NetworkManager != nm)
            {
                _farm = null;
                foreach (FarmManager candidate in FindObjectsByType<FarmManager>(FindObjectsSortMode.None))
                {
                    if (candidate.IsSpawned && candidate.NetworkManager == nm)
                    {
                        _farm = candidate;
                        break;
                    }
                }
            }

            if (_economy == null || !_economy.IsSpawned || _economy.NetworkManager != nm)
            {
                _economy = null;
                foreach (EconomyManager candidate in FindObjectsByType<EconomyManager>(FindObjectsSortMode.None))
                {
                    if (candidate.IsSpawned && candidate.NetworkManager == nm)
                    {
                        _economy = candidate;
                        break;
                    }
                }
            }
        }

        private void Update()
        {
            RestoreFpcIfDue();
            if (!ResolveLocalPlayer())
            {
                if (IsPanelOpen)
                {
                    ClosePanelInternal(false);
                }

                CurrentPrompt = CraftPrompt.None;
                if (_hud != null)
                {
                    _hud.ShowPrompt(string.Empty);
                }

                return;
            }

            EnsureManagers();

            if (IsPanelOpen)
            {
                // Close when the player is teleported away (nightfall into the dungeon, lobby
                // return, respawn) so the panel never blocks input from elsewhere.
                if (_playerRoot != null && HorizontalDistance(_playerRoot.position, transform.position) > InteractRange + 0.5f)
                {
                    ClosePanel();
                    return;
                }

                if (_hud != null)
                {
                    _hud.RefreshView(_inventory, _farm, _economy);
                }

                if (_closeAction != null && _closeAction.WasPressedThisFrame())
                {
                    ClosePanel();
                }

                return;
            }

            if (!CursorAllowsInteraction)
            {
                CurrentPrompt = CraftPrompt.None;
                if (_hud != null)
                {
                    _hud.ShowPrompt(string.Empty);
                }

                return;
            }

            CraftPrompt prompt = EvaluatePrompt();
            if (_hud != null)
            {
                _hud.ShowPrompt(prompt.Text);
            }

            if (prompt.IsActionable && _openAction != null && _openAction.WasPressedThisFrame())
            {
                OpenPanel();
            }
        }

        public CraftPrompt RefreshPrompt()
        {
            RestoreFpcIfDue();
            if (!ResolveLocalPlayer())
            {
                CurrentPrompt = CraftPrompt.None;
                if (_hud != null)
                {
                    _hud.ShowPrompt(string.Empty);
                }

                return CraftPrompt.None;
            }

            EnsureManagers();
            if (!CursorAllowsInteraction)
            {
                CurrentPrompt = CraftPrompt.None;
                if (_hud != null)
                {
                    _hud.ShowPrompt(string.Empty);
                }

                return CraftPrompt.None;
            }

            CraftPrompt prompt = EvaluatePrompt();
            if (_hud != null)
            {
                _hud.ShowPrompt(prompt.Text);
            }

            return prompt;
        }

        public CraftPrompt EvaluatePrompt()
        {
            CraftPrompt prompt = CraftPrompt.None;
            if (_inventory != null && _inventory.IsSpawned && _camera != null && _camera.gameObject.activeInHierarchy)
            {
                Ray ray = new Ray(_camera.transform.position, _camera.transform.forward);
                int hitCount = Physics.RaycastNonAlloc(ray, _hitBuffer, InteractRange, ~0, QueryTriggerInteraction.Ignore);
                Collider nearest = null;
                float nearestDistance = float.MaxValue;
                for (int i = 0; i < hitCount; i++)
                {
                    Collider candidate = _hitBuffer[i].collider;
                    if (candidate == null || IsOwnPlayerCollider(candidate))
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
                    CraftingTableView view = nearest.GetComponentInParent<CraftingTableView>();
                    if (view != null)
                    {
                        bool gameOver = _economy != null && _economy.IsGameOver;
                        prompt = CraftRules.ResolveWorkbenchPrompt(gameOver, RecipeDatabase.Count);
                    }
                }
            }

            CurrentPrompt = prompt;
            return prompt;
        }

        private bool IsOwnPlayerCollider(Collider collider)
        {
            if (_playerRoot == null)
            {
                return false;
            }

            Transform owner = collider.transform;
            return owner == _playerRoot || owner.IsChildOf(_playerRoot);
        }

        public bool TryInteract()
        {
            CraftPrompt prompt = EvaluatePrompt();
            if (IsPanelOpen || !CursorAllowsInteraction || _inventory == null || !prompt.IsActionable)
            {
                return false;
            }

            return OpenPanel();
        }

        public bool OpenPanel()
        {
            if (IsPanelOpen)
            {
                return true;
            }

            if (!ResolveLocalPlayer() || _hud == null || _inventory == null || !_inventory.IsSpawned)
            {
                return false;
            }

            EnsureManagers();
            _hud.Open(_inventory, _farm, _economy);
            _hud.ShowPrompt(string.Empty);
            IsPanelOpen = true;
            if (_fpc != null)
            {
                _fpc.SetInputBlocked(true);
                _fpc.UnlockCursor();
                _fpcBlockedByPanel = true;
            }

            return true;
        }

        public void ClosePanel()
        {
            if (!IsPanelOpen)
            {
                return;
            }

            IsPanelOpen = false;
            if (_hud != null)
            {
                _hud.Close();
            }

            if (_fpc != null && _fpcBlockedByPanel)
            {
                // Defer the FPC restore to the next frame: if this close was triggered by Esc,
                // FirstPersonController.Update (same frame, possibly later in the order) would
                // otherwise see Esc again now that input is unblocked and unlock the cursor.
                _restoreFpcPending = true;
                _restoreFpcFrame = Time.frameCount + 1;
            }
            else
            {
                _fpcBlockedByPanel = false;
            }
        }

        private void RestoreFpcIfDue()
        {
            if (!_restoreFpcPending || IsPanelOpen || Time.frameCount < _restoreFpcFrame)
            {
                return;
            }

            _restoreFpcPending = false;
            _fpcBlockedByPanel = false;
            if (_fpc != null)
            {
                if (_fpc.IsInputBlocked)
                {
                    _fpc.SetInputBlocked(false);
                }

                _fpc.LockCursor();
            }
        }

        private void ClosePanelInternal(bool restoreImmediately)
        {
            IsPanelOpen = false;
            if (_hud != null)
            {
                _hud.Close();
            }

            _restoreFpcPending = false;
            if (restoreImmediately && _fpc != null && _fpcBlockedByPanel)
            {
                if (_fpc.IsInputBlocked)
                {
                    _fpc.SetInputBlocked(false);
                }

                _fpc.LockCursor();
            }

            _fpcBlockedByPanel = false;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void HandleRecipeClicked(int row)
        {
            RecipeDefinition recipe = RecipeDatabase.FindByIndex(row);
            if (recipe == null || _inventory == null || !_inventory.IsSpawned)
            {
                return;
            }

            _inventory.RequestCraft(recipe.Id);
        }
    }
}
