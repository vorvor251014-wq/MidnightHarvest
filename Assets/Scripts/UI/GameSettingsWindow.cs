using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// In-game settings overlay (owner feedback: settings button on the HUD). Wraps the existing
    /// AudioSettingsPanel (volumes, Game Sound toggle, Reset to Defaults, Close) in its own
    /// top-most canvas with a click-blocking backdrop. Purely local: works identically for host
    /// and client; never touches the network or AudioManager lifetime.
    /// While open it unlocks the cursor and blocks FirstPersonController input (same pattern as
    /// the Inventory window); Esc or the panel's Close button closes it and resumes play.
    /// </summary>
    public sealed class GameSettingsWindow : MonoBehaviour
    {
        public const string CanvasName = "GameSettingsCanvas";
        public const string BackdropName = "GameSettingsBackdrop";
        public const string RootName = "GameSettingsRoot";

        private Canvas _canvas;
        private GameObject _backdrop;
        private AudioSettingsPanel _settingsPanel;
        private InputAction _closeAction;
        private FirstPersonController _fpc;
        private bool _open;
        private bool _restorePending;

        public static GameSettingsWindow Instance { get; private set; }

        public bool IsOpen => _open;

        public AudioSettingsPanel Panel => _settingsPanel;

        public FirstPersonController BoundController => _fpc;

        public static GameSettingsWindow Ensure()
        {
            if (Instance != null)
            {
                return Instance;
            }

            GameSettingsWindow existing = FindFirstObjectByType<GameSettingsWindow>(FindObjectsInactive.Include);
            if (existing != null)
            {
                return existing;
            }

            var go = new GameObject("GameSettingsWindow");
            return go.AddComponent<GameSettingsWindow>();
        }

        private void Awake()
        {
            Instance = this;
            _closeAction = new InputAction("GameSettingsClose", InputActionType.Button, "<Keyboard>/escape");
            BuildUi();
            if (_backdrop != null)
            {
                _backdrop.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (_closeAction != null)
            {
                _closeAction.Enable();
            }
        }

        private void OnDisable()
        {
            if (_open)
            {
                CloseImmediate();
            }

            if (_restorePending)
            {
                RestoreInput(false);
            }

            if (_closeAction != null)
            {
                _closeAction.Disable();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_closeAction != null)
            {
                _closeAction.Dispose();
                _closeAction = null;
            }
        }

        private void Update()
        {
            if (_restorePending)
            {
                RestoreInput(false);
            }

            if (!_open)
            {
                return;
            }

            if (_closeAction != null && _closeAction.WasPressedThisFrame())
            {
                Close();
                return;
            }

            if (_fpc == null)
            {
                CloseImmediate();
            }
        }

        /// <summary>Opens the settings overlay for the local player bound to <paramref name="inventory"/>.</summary>
        public void Open(PlayerInventory inventory)
        {
            if (_open)
            {
                return;
            }

            FirstPersonController fpc = inventory != null ? inventory.GetComponent<FirstPersonController>() : null;
            if (fpc == null)
            {
                fpc = ResolveLocalFpc();
            }

            OpenWith(fpc);
        }

        /// <summary>Opens the settings overlay for the local player (resolved from the scene).</summary>
        public void Open()
        {
            if (_open)
            {
                return;
            }

            OpenWith(ResolveLocalFpc());
        }

        private void OpenWith(FirstPersonController fpc)
        {
            if (_settingsPanel == null)
            {
                return;
            }

            _fpc = fpc;
            _open = true;
            _restorePending = false;
            if (_fpc != null)
            {
                _fpc.SetInputBlocked(true);
                _fpc.UnlockCursor();
            }

            if (_backdrop != null && !_backdrop.activeSelf)
            {
                _backdrop.SetActive(true);
            }

            _settingsPanel.Open();
        }

        /// <summary>Clicks the Close button (same path as the panel's Close / Esc).</summary>
        public void ClickClose()
        {
            Close();
        }

        public void Close()
        {
            if (!_open)
            {
                return;
            }

            if (_settingsPanel != null && _settingsPanel.IsOpen)
            {
                // AudioSettingsPanel.Close raises Closed; HandlePanelClosed finishes the close.
                _settingsPanel.Close();
                return;
            }

            _open = false;
            FinishClose(defer: false);
        }

        private void HandlePanelClosed()
        {
            if (!_open)
            {
                return;
            }

            _open = false;
            bool defer = _closeAction != null && _closeAction.WasPressedThisFrame() && isActiveAndEnabled;
            FinishClose(defer);
        }

        private void CloseImmediate()
        {
            _open = false;
            _restorePending = false;
            if (_settingsPanel != null && _settingsPanel.IsOpen)
            {
                _settingsPanel.Close();
            }

            if (_backdrop != null && _backdrop.activeSelf)
            {
                _backdrop.SetActive(false);
            }

            RestoreInput(false);
        }

        private void FinishClose(bool defer)
        {
            if (_backdrop != null && _backdrop.activeSelf)
            {
                _backdrop.SetActive(false);
            }

            // When Esc closes the window, keep input blocked for the rest of this frame so the
            // FirstPersonController does not also read Esc as its own cursor-unlock action.
            RestoreInput(defer);
        }

        private void RestoreInput(bool defer)
        {
            if (_fpc == null)
            {
                _restorePending = false;
                return;
            }

            if (defer)
            {
                _restorePending = true;
                return;
            }

            _restorePending = false;
            FirstPersonController fpc = _fpc;
            _fpc = null;
            fpc.SetInputBlocked(false);
            fpc.LockCursor();
        }

        private static FirstPersonController ResolveLocalFpc()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.LocalClient != null && manager.LocalClient.PlayerObject != null)
            {
                FirstPersonController fpc = manager.LocalClient.PlayerObject.GetComponent<FirstPersonController>();
                if (fpc != null)
                {
                    return fpc;
                }
            }

            foreach (PlayerInventory candidate in FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsSpawned && candidate.IsOwner)
                {
                    FirstPersonController fpc = candidate.GetComponent<FirstPersonController>();
                    if (fpc != null)
                    {
                        return fpc;
                    }
                }
            }

            return null;
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject(CanvasName, typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 30;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var eventSystemGo = new GameObject("GameSettingsEventSystem");
                eventSystemGo.transform.SetParent(transform, false);
                eventSystemGo.AddComponent<EventSystem>();
                InputSystemUIInputModule inputModule = eventSystemGo.AddComponent<InputSystemUIInputModule>();
                inputModule.AssignDefaultActions();
            }

            // Full-screen dim backdrop: blocks clicks on HUD buttons underneath while open.
            _backdrop = new GameObject(BackdropName, typeof(RectTransform));
            _backdrop.transform.SetParent(canvasGo.transform, false);
            RectTransform backdropRect = (RectTransform)_backdrop.transform;
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.pivot = new Vector2(0.5f, 0.5f);
            backdropRect.offsetMin = Vector2.zero;
            backdropRect.offsetMax = Vector2.zero;
            Image backdropImage = _backdrop.AddComponent<Image>();
            backdropImage.color = new Color(0f, 0f, 0f, 0.55f);
            backdropImage.raycastTarget = true;

            // Composed audio settings panel (builds its own SettingsPanel under SettingsRoot).
            var rootGo = new GameObject(RootName, typeof(RectTransform));
            rootGo.transform.SetParent(canvasGo.transform, false);
            RectTransform rootRect = (RectTransform)rootGo.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            _settingsPanel = rootGo.AddComponent<AudioSettingsPanel>();
            if (_settingsPanel != null)
            {
                _settingsPanel.Closed += HandlePanelClosed;
            }
        }
    }
}
