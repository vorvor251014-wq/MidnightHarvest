using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Lobby + main menu UI built in code with legacy uGUI. Main menu follows the owner's sketch:
    /// a full-screen night-farm backdrop, a horizontal title banner (MIDNIGHT HARVEST) on top and a
    /// vertical column of four buttons on the left: SOLO / COOP / SETTINGS / QUIT.
    /// SOLO hosts a single-player session and enters Playing immediately (continuing a saved run
    /// when one exists), COOP opens the connection panel (Create Room / Join), SETTINGS opens the
    /// composed AudioSettingsPanel and QUIT leaves + quits. The lobby panel (player list,
    /// Start/Continue/New Game/Leave Room), game-over overlay (result, Return to Lobby) and ending
    /// overlay stay as before. Binds the spawned LobbyManager automatically; client peers only read
    /// replicated state. While an overlay is visible the local cursor is unlocked.
    /// </summary>
    public sealed class LobbyHud : MonoBehaviour
    {
        public const string CanvasName = "LobbyCanvas";
        public const string MainPanelName = "MainPanel";
        public const string BackdropName = "Backdrop";
        public const string BackdropShadeName = "BackdropShade";
        public const string BackdropTextureResource = "UI/LobbyBackground";
        public const string TitleBannerName = "TitleBanner";
        public const string TitleTextName = "TitleText";
        public const string SoloButtonName = "SoloButton";
        public const string CoopButtonName = "CoopButton";
        public const string SettingsButtonName = "SettingsButton";
        public const string QuitButtonName = "QuitButton";
        public const string MainStatusTextName = "MainStatusText";
        public const string LobbyPanelName = "LobbyPanel";
        public const string LobbyTitleTextName = "LobbyTitleText";
        public const string PlayerListTextName = "PlayerListText";
        public const string LobbyStatusTextName = "LobbyStatusText";
        public const string StartButtonName = "StartButton";
        public const string LeaveRoomButtonName = "LeaveButton";
        public const string GameOverPanelName = "GameOverPanel";
        public const string GameOverTitleTextName = "GameOverTitleText";
        public const string GameOverHintTextName = "GameOverHintText";
        public const string ReturnToLobbyButtonName = "ReturnToLobbyButton";
        public const string EndingPanelName = "EndingPanel";
        public const string EndingTitleTextName = "EndingTitleText";
        public const string EndingBodyTextName = "EndingBodyText";
        public const string EndingHintTextName = "EndingHintText";
        public const string SettingsRootName = "SettingsRoot";
        public const string ContinueButtonName = "ContinueButton";
        public const string NewGameButtonName = "NewGameButton";
        public const string SaveSummaryTextName = "SaveSummaryText";

        // SaveManager is on the NetworkManager object, so it binds within a frame or two of the
        // host starting; wait this long for it before assuming this build has no SaveManager.
        private const float SoloSaveBindGraceSeconds = 0.5f;
        private const float SoloLobbyWaitLimitSeconds = 5f;

        [SerializeField] private NetworkSession session;

        private NetworkSession _session;
        private LobbyManager _lobby;
        private SaveManager _save;
        private ConnectionMenu _connectionMenu;
        private Font _font;
        private Canvas _canvas;
        private GameObject _mainPanel;
        private RawImage _backdrop;
        private GameObject _lobbyPanel;
        private GameObject _gameOverPanel;
        private GameObject _endingPanel;
        private Text _playerListText;
        private Text _lobbyStatusText;
        private Text _mainStatusText;
        private Text _gameOverTitleText;
        private Text _gameOverHintText;
        private Text _endingTitleText;
        private Text _endingBodyText;
        private Text _endingHintText;
        private Button _soloButton;
        private Button _coopButton;
        private Button _startButton;
        private Button _returnToLobbyButton;
        private Button _endingReturnToLobbyButton;
        private Button _continueButton;
        private Button _newGameButton;
        private Text _saveSummaryText;
        private AudioSettingsPanel _settingsPanel;
        private bool _lastOverlayNeedsCursor;
        private bool _soloPending;
        private float _soloWaitSeconds;
        private readonly List<ulong> _playerBuffer = new List<ulong>();

        public Action QuitHandler { get; set; }

        public LobbyManager BoundLobby => _lobby;

        public NetworkSession BoundSession => _session;

        public AudioSettingsPanel SettingsPanel => _settingsPanel;

        public ConnectionMenu CoopMenu => _connectionMenu;

        /// <summary>Full-screen lobby artwork image (cover-cropped via uvRect, never stretched).</summary>
        public RawImage BackdropImage => _backdrop;

        public bool IsMainPanelVisible => _mainPanel != null && _mainPanel.activeSelf;

        public bool IsLobbyPanelVisible => _lobbyPanel != null && _lobbyPanel.activeSelf;

        public bool IsGameOverPanelVisible => _gameOverPanel != null && _gameOverPanel.activeSelf;

        public bool IsSettingsOpen => _settingsPanel != null && _settingsPanel.IsOpen;

        /// <summary>True between pressing SOLO and the hosted lobby auto-starting the run.</summary>
        public bool IsSoloPending => _soloPending;

        public string MainStatusText => _mainStatusText != null ? _mainStatusText.text : string.Empty;

        public string TitleText => GetText(TitleTextName);

        public string PlayerListText => _playerListText != null ? _playerListText.text : string.Empty;

        public string LobbyStatusText => _lobbyStatusText != null ? _lobbyStatusText.text : string.Empty;

        public string GameOverTitleText => _gameOverTitleText != null ? _gameOverTitleText.text : string.Empty;

        public string GameOverHintText => _gameOverHintText != null ? _gameOverHintText.text : string.Empty;

        public bool IsEndingPanelVisible => _endingPanel != null && _endingPanel.activeSelf;

        public string EndingTitleText => _endingTitleText != null ? _endingTitleText.text : string.Empty;

        public string EndingBodyText => _endingBodyText != null ? _endingBodyText.text : string.Empty;

        public string EndingHintText => _endingHintText != null ? _endingHintText.text : string.Empty;

        public SaveManager BoundSaveManager => _save;

        public string SaveSummaryText => _saveSummaryText != null ? _saveSummaryText.text : string.Empty;

        public bool IsContinueVisible => _continueButton != null && _continueButton.gameObject.activeSelf;

        public bool IsNewGameVisible => _newGameButton != null && _newGameButton.gameObject.activeSelf;

        private string GetText(string childName)
        {
            if (_mainPanel == null)
            {
                return string.Empty;
            }

            Transform child = _mainPanel.transform.Find(childName);
            if (child == null)
            {
                child = _mainPanel.transform.Find(TitleBannerName + "/" + childName);
            }

            if (child == null)
            {
                return string.Empty;
            }

            Text text = child.GetComponent<Text>();
            return text != null ? text.text : string.Empty;
        }

        private void Awake()
        {
            _session = session != null ? session : FindFirstObjectByType<NetworkSession>();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUi();
            ResolveConnectionMenu();
        }

        private void Start()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var eventSystemGo = new GameObject("LobbyEventSystem");
                eventSystemGo.transform.SetParent(transform, false);
                eventSystemGo.AddComponent<EventSystem>();
                InputSystemUIInputModule inputModule = eventSystemGo.AddComponent<InputSystemUIInputModule>();
                inputModule.AssignDefaultActions();
            }
        }

        private void Update()
        {
            if (_session == null)
            {
                _session = FindFirstObjectByType<NetworkSession>();
            }

            ResolveConnectionMenu();

            LobbyManager found = null;
            foreach (LobbyManager candidate in FindObjectsByType<LobbyManager>(FindObjectsSortMode.None))
            {
                if (candidate.IsSpawned)
                {
                    found = candidate;
                    break;
                }
            }

            if (found != _lobby)
            {
                Bind(found);
            }

            if (_lobby != null && !_lobby.IsSpawned)
            {
                Bind(null);
            }

            ResolveSaveManager();
            UpdateSoloFlow();
            RefreshUi();
            UpdateBackdropUv();
            UpdateCursor();
        }

        /// <summary>
        /// Cover UV crop: returns the sub-rect of a texture with aspect textureAspect that fills a
        /// view with aspect viewAspect without distorting it (crops the overflowing dimension, centred).
        /// </summary>
        public static Rect ComputeCoverUv(float textureAspect, float viewAspect)
        {
            if (textureAspect <= 0f || viewAspect <= 0f || float.IsNaN(textureAspect) || float.IsNaN(viewAspect))
            {
                return new Rect(0f, 0f, 1f, 1f);
            }

            float width = 1f;
            float height = 1f;
            if (viewAspect > textureAspect)
            {
                // View is wider than the artwork: crop the top/bottom.
                height = textureAspect / viewAspect;
            }
            else if (viewAspect < textureAspect)
            {
                // View is taller than the artwork: crop the left/right.
                width = viewAspect / textureAspect;
            }

            return new Rect((1f - width) * 0.5f, (1f - height) * 0.5f, width, height);
        }

        private void UpdateBackdropUv()
        {
            if (_backdrop == null || _backdrop.texture == null || _canvas == null)
            {
                return;
            }

            RectTransform canvasRect = _canvas.transform as RectTransform;
            if (canvasRect == null)
            {
                return;
            }

            Rect rect = canvasRect.rect;
            if (rect.width <= 0.01f || rect.height <= 0.01f)
            {
                return;
            }

            float textureAspect = (float)_backdrop.texture.width / _backdrop.texture.height;
            _backdrop.uvRect = ComputeCoverUv(textureAspect, rect.width / rect.height);
        }

        private void ResolveConnectionMenu()
        {
            if (_connectionMenu == null)
            {
                _connectionMenu = FindFirstObjectByType<ConnectionMenu>();
            }
        }

        /// <summary>
        /// Binds the SaveManager that belongs to the live session. NGO moves every loaded
        /// NetworkManager (and anything on it, including Coop_Test's SaveManager) to
        /// DontDestroyOnLoad, so stale SaveManagers from earlier scenes/sessions can linger;
        /// a plain FindFirstObjectByType could pick one of those instead of the active host.
        /// Only an enabled SaveManager whose BoundNetworkManager matches the active lobby/session
        /// NetworkManager is accepted, and the binding is re-evaluated if that manager changes.
        /// </summary>
        private void ResolveSaveManager()
        {
            NetworkManager activeManager = ResolveActiveNetworkManager();
            if (_save != null && (!_save.isActiveAndEnabled || !IsSaveManagerFor(_save, activeManager)))
            {
                _save = null;
            }

            if (_save != null || activeManager == null)
            {
                return;
            }

            SaveManager fallback = null;
            foreach (SaveManager candidate in FindObjectsByType<SaveManager>(FindObjectsSortMode.None))
            {
                if (candidate == null || !candidate.isActiveAndEnabled || !IsSaveManagerFor(candidate, activeManager))
                {
                    continue;
                }

                if (candidate.gameObject == activeManager.gameObject)
                {
                    // Prefer the SaveManager that sits on the active NetworkManager object itself.
                    _save = candidate;
                    return;
                }

                if (fallback == null)
                {
                    fallback = candidate;
                }
            }

            _save = fallback;
        }

        private NetworkManager ResolveActiveNetworkManager()
        {
            if (_lobby != null && _lobby.IsSpawned && _lobby.NetworkManager != null)
            {
                return _lobby.NetworkManager;
            }

            if (_session != null)
            {
                NetworkManager sessionManager = _session.GetComponent<NetworkManager>();
                if (sessionManager != null)
                {
                    return sessionManager;
                }
            }

            return null;
        }

        private static bool IsSaveManagerFor(SaveManager candidate, NetworkManager activeManager)
        {
            return candidate != null && activeManager != null && candidate.BoundNetworkManager == activeManager;
        }

        public void Bind(LobbyManager lobby)
        {
            _lobby = lobby;
        }

        public void OpenSettings()
        {
            if (_settingsPanel == null || _settingsPanel.IsOpen)
            {
                return;
            }

            // Settings is a modal panel in front; close the co-op sub panel so they cannot overlap.
            if (_connectionMenu != null && _connectionMenu.IsPanelVisible)
            {
                _connectionMenu.HidePanel();
            }

            _settingsPanel.Open();
        }

        /// <summary>COOP button: reveals the create-room / join connection panel.</summary>
        public void OpenCoop()
        {
            ResolveConnectionMenu();
            Sfx.Play2D(SfxId.UiClick);
            if (_connectionMenu == null)
            {
                SetMainStatus("Co-op menu is not available in this scene.");
                Sfx.Play2D(SfxId.UiError);
                return;
            }

            _connectionMenu.TogglePanel();
        }

        /// <summary>
        /// SOLO button: hosts a single-player session and enters Playing right away. A resumable
        /// save is continued; otherwise a fresh Day 1 run starts. Never waits in the lobby.
        /// </summary>
        public void RequestSolo()
        {
            Sfx.Play2D(SfxId.UiClick);
            if (_session == null)
            {
                _session = FindFirstObjectByType<NetworkSession>();
            }

            if (_session == null)
            {
                SetMainStatus("No NetworkSession in scene.");
                Sfx.Play2D(SfxId.UiError);
                return;
            }

            if (_session.IsActive || _soloPending)
            {
                return;
            }

            SetMainStatus(string.Empty);
            ushort port = ResolvePreferredPort();
            if (!_session.StartHost(port, true))
            {
                SetMainStatus(LobbyRules.SoloFailedStatus);
                Sfx.Play2D(SfxId.UiError);
                return;
            }

            _soloPending = true;
            _soloWaitSeconds = 0f;
            if (_connectionMenu != null && _connectionMenu.IsPanelVisible)
            {
                _connectionMenu.HidePanel();
            }
        }

        private ushort ResolvePreferredPort()
        {
            if (_connectionMenu != null && _connectionMenu.TryGetPort(out ushort port))
            {
                return port;
            }

            return ConnectionSettings.DefaultPort;
        }

        private void UpdateSoloFlow()
        {
            if (!_soloPending)
            {
                return;
            }

            if (_session == null || !_session.IsActive)
            {
                _soloPending = false;
                return;
            }

            _soloWaitSeconds += Time.unscaledDeltaTime;
            bool inLobby = _lobby != null && _lobby.IsSpawned && _lobby.IsServer && _lobby.Phase == LobbyPhase.Lobby;
            if (!inLobby)
            {
                if (!_lobbyIsPending())
                {
                    _soloPending = false;
                }

                return;
            }

            bool saveReady = _save != null && _save.IsHostActive;
            if (!saveReady && _soloWaitSeconds < SoloSaveBindGraceSeconds)
            {
                return;
            }

            _soloPending = false;
            bool ok = false;
            if (saveReady && _save.HasResumableSave)
            {
                ok = _save.ServerContinue();
            }

            if (!ok)
            {
                ok = _lobby.ServerStartRound() == LobbyActionResult.Ok;
            }

            if (ok)
            {
                Sfx.Play2D(SfxId.UiConfirm);
            }
            else
            {
                SetMainStatus(LobbyRules.SoloFailedStatus);
                Sfx.Play2D(SfxId.UiError);
            }
        }

        private bool _lobbyIsPending()
        {
            // While the lobby object is still spawning (first frames after StartHost) keep waiting.
            return _lobby == null && _soloWaitSeconds < SoloLobbyWaitLimitSeconds;
        }

        public void RequestStart()
        {
            bool ok = _lobby != null && _lobby.IsServer && _lobby.IsSpawned
                && _lobby.ServerStartRound() == LobbyActionResult.Ok;
            Sfx.Play2D(ok ? SfxId.UiConfirm : SfxId.UiError);
        }

        public void RequestReturnToLobby()
        {
            bool ok = _lobby != null && _lobby.IsServer && _lobby.IsSpawned && _lobby.ServerReturnToLobby();
            Sfx.Play2D(ok ? SfxId.UiConfirm : SfxId.UiError);
        }

        public void RequestContinue()
        {
            bool ok = _save != null && _save.IsHostActive && _save.ServerContinue();
            Sfx.Play2D(ok ? SfxId.UiConfirm : SfxId.UiError);
        }

        public void RequestNewGame()
        {
            bool ok = _save != null && _save.IsHostActive && _save.ServerNewGame();
            Sfx.Play2D(ok ? SfxId.UiConfirm : SfxId.UiError);
        }

        /// <summary>Lobby panel "Leave Room": disconnect but stay in the game (back to main menu).</summary>
        public void RequestLeaveRoom()
        {
            Sfx.Play2D(SfxId.UiClick);
            if (_session != null && _session.IsActive)
            {
                _session.Leave();
            }
        }

        public void RequestQuit()
        {
            Sfx.Play2D(SfxId.UiClick);
            if (_save != null)
            {
                _save.FlushBeforeQuit();
            }

            NetworkSession targetSession = _session != null ? _session : FindFirstObjectByType<NetworkSession>();
            if (targetSession != null && targetSession.IsActive)
            {
                targetSession.Leave();
                StartCoroutine(FinishQuitWhenDisconnected(targetSession));
                return;
            }

            CompleteQuit();
        }

        private IEnumerator FinishQuitWhenDisconnected(NetworkSession targetSession)
        {
            float deadline = Time.realtimeSinceStartup + 0.5f;
            while (targetSession != null && targetSession.IsActive && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            CompleteQuit();
        }

        private void CompleteQuit()
        {
            PlayerPrefs.Save();
            Action handler = QuitHandler;
            if (handler != null)
            {
                handler();
            }
            else
            {
                DefaultQuit();
            }
        }

        private static void DefaultQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetMainStatus(string text)
        {
            if (_mainStatusText != null)
            {
                _mainStatusText.text = text ?? string.Empty;
            }
        }

        private void RefreshUi()
        {
            if (_mainPanel == null)
            {
                return;
            }

            bool sessionActive = _session != null && _session.IsActive;
            SetPanelActive(_mainPanel, !sessionActive);

            bool spawned = _lobby != null && _lobby.IsSpawned;
            bool inLobby = spawned && _lobby.Phase == LobbyPhase.Lobby && !_soloPending;
            bool inGameOver = spawned && _lobby.Phase == LobbyPhase.GameOver;
            bool inEnding = spawned && _lobby.Phase == LobbyPhase.Ending;
            SetPanelActive(_lobbyPanel, inLobby);
            SetPanelActive(_gameOverPanel, inGameOver);
            SetPanelActive(_endingPanel, inEnding);

            if (inLobby)
            {
                ulong localClientId = _lobby.NetworkManager != null ? _lobby.NetworkManager.LocalClientId : 0UL;
                _playerBuffer.Clear();
                for (int i = 0; i < _lobby.PlayerCount; i++)
                {
                    _playerBuffer.Add(_lobby.GetPlayer(i));
                }

                _playerListText.text = LobbyRules.FormatPlayerList(_playerBuffer, localClientId);
                _lobbyStatusText.text = LobbyRules.FormatLobbyStatus(_lobby.PlayerCount, _lobby.IsServer);
                SaveFileDto resumable = (_lobby.IsServer && _save != null && _save.IsHostActive) ? _save.ResumableSave : null;
                bool hasSave = resumable != null;
                _startButton.gameObject.SetActive(_lobby.IsServer && !hasSave);
                _startButton.interactable = _lobby.IsServer;
                _continueButton.gameObject.SetActive(_lobby.IsServer && hasSave);
                _newGameButton.gameObject.SetActive(_lobby.IsServer && hasSave);
                _continueButton.interactable = _lobby.IsServer && hasSave;
                _newGameButton.interactable = _lobby.IsServer && hasSave;
                if (hasSave)
                {
                    string summary = SaveRules.FormatContinueSummary(resumable);
                    string line = _save.Profile != null ? SaveRules.FormatProfileLine(_save.Profile) : string.Empty;
                    _saveSummaryText.text = string.IsNullOrEmpty(line) ? summary : summary + "\n" + line;
                    _saveSummaryText.gameObject.SetActive(true);
                }
                else
                {
                    _saveSummaryText.text = string.Empty;
                    _saveSummaryText.gameObject.SetActive(false);
                }
            }

            if (inGameOver)
            {
                _gameOverTitleText.text = LobbyRules.FormatGameOverTitle(_lobby.GameOverReason);
                _gameOverHintText.text = _lobby.IsServer ? LobbyRules.GameOverHostHintText : LobbyRules.GameOverReturningText;
                _returnToLobbyButton.gameObject.SetActive(_lobby.IsServer);
            }

            if (inEnding)
            {
                _endingTitleText.text = EndingRules.EndingTitleText;
                _endingBodyText.text = EndingRules.FormatEndingBody(_lobby.EndingHolderNumber);
                _endingHintText.text = _lobby.IsServer ? EndingRules.EndingHostHintText : EndingRules.EndingClientHintText;
                _endingReturnToLobbyButton.gameObject.SetActive(_lobby.IsServer);
            }
        }

        private void UpdateCursor()
        {
            bool overlayNeedsCursor = IsLobbyPanelVisible || IsGameOverPanelVisible || IsEndingPanelVisible || IsSettingsOpen;
            FirstPersonController fpc = ResolveLocalFpc();
            if (fpc != null)
            {
                if (overlayNeedsCursor)
                {
                    fpc.SetInputBlocked(true);
                    fpc.UnlockCursor();
                }
                else if (_lastOverlayNeedsCursor)
                {
                    fpc.SetInputBlocked(false);
                    fpc.LockCursor();
                }
            }

            _lastOverlayNeedsCursor = overlayNeedsCursor;
        }

        private FirstPersonController ResolveLocalFpc()
        {
            if (_lobby == null)
            {
                return null;
            }

            NetworkManager nm = _lobby.NetworkManager;
            if (nm == null || nm.LocalClient == null || nm.LocalClient.PlayerObject == null)
            {
                return null;
            }

            return nm.LocalClient.PlayerObject.GetComponent<FirstPersonController>();
        }

        private static void SetPanelActive(GameObject panel, bool active)
        {
            if (panel != null && panel.activeSelf != active)
            {
                panel.SetActive(active);
            }
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject(CanvasName, typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // ---- Main menu (owner sketch): backdrop, top-centre title banner, left button column.
            _mainPanel = CreateUiObject(MainPanelName, canvasGo.transform);
            StretchFull((RectTransform)_mainPanel.transform, 0f, 0f);

            // Owner artwork: LobbyBackground.jpg from Resources (imported as Sprite). Shown via a
            // RawImage so the uvRect can cover-crop it for any screen aspect without stretching;
            // falls back to the procedural night sky if the resource is missing.
            GameObject backdropGo = CreateUiObject(BackdropName, _mainPanel.transform);
            StretchFull((RectTransform)backdropGo.transform, 0f, 0f);
            _backdrop = backdropGo.AddComponent<RawImage>();
            Sprite lobbyArt = Resources.Load<Sprite>(BackdropTextureResource);
            _backdrop.texture = lobbyArt != null && lobbyArt.texture != null ? lobbyArt.texture : CreateBackdropTexture();
            _backdrop.color = Color.white;
            _backdrop.raycastTarget = false;

            // Subtle dark shade so the banner and the button column stay readable over the artwork.
            GameObject shadeGo = CreateUiObject(BackdropShadeName, _mainPanel.transform);
            StretchFull((RectTransform)shadeGo.transform, 0f, 0f);
            Image shadeImage = shadeGo.AddComponent<Image>();
            shadeImage.color = new Color(0f, 0f, 0f, 0.28f);
            shadeImage.raycastTarget = false;

            GameObject bannerGo = CreateUiObject(TitleBannerName, _mainPanel.transform);
            RectTransform bannerRect = (RectTransform)bannerGo.transform;
            bannerRect.anchorMin = new Vector2(0.5f, 1f);
            bannerRect.anchorMax = new Vector2(0.5f, 1f);
            bannerRect.pivot = new Vector2(0.5f, 1f);
            bannerRect.anchoredPosition = new Vector2(0f, -24f);
            bannerRect.sizeDelta = new Vector2(660f, 92f);
            Image bannerImage = bannerGo.AddComponent<Image>();
            Sprite bannerSprite = UiTheme.Sprite("panel_parchment");
            if (bannerSprite != null)
            {
                bannerImage.sprite = bannerSprite;
                bannerImage.type = Image.Type.Sliced;
                bannerImage.pixelsPerUnitMultiplier = 4f;
                bannerImage.color = Color.white;
            }
            else
            {
                bannerImage.color = new Color(0.05f, 0.06f, 0.11f, 0.88f);
            }

            bannerImage.raycastTarget = false;
            CreateAccentStrip("AccentTop", bannerGo.transform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(0f, 3f));
            CreateAccentStrip("AccentBottom", bannerGo.transform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(0f, 3f));
            Text title = CreateText(TitleTextName, bannerGo.transform, LobbyRules.MainTitleText, 46, FontStyle.Bold);
            title.alignment = TextAnchor.MiddleCenter;
            title.color = bannerSprite != null ? UiTheme.Ink : new Color(1f, 0.87f, 0.58f, 1f);
            StretchFull((RectTransform)title.transform, 12f, 6f);

            // Keep the text-only title banner; the player chose the new font without a logo.

            const float columnX = 64f;
            const float firstY = 176f;
            const float buttonWidth = 264f;
            const float buttonHeight = 58f;
            const float step = 74f;
            _soloButton = CreateMenuButton(_mainPanel.transform, SoloButtonName, LobbyRules.MainSoloLabel, columnX, firstY, buttonWidth, buttonHeight, RequestSolo);
            _coopButton = CreateMenuButton(_mainPanel.transform, CoopButtonName, LobbyRules.MainCoopLabel, columnX, firstY + step, buttonWidth, buttonHeight, OpenCoop);
            CreateMenuButton(_mainPanel.transform, SettingsButtonName, LobbyRules.MainSettingsLabel, columnX, firstY + step * 2f, buttonWidth, buttonHeight, OpenSettings);
            CreateMenuButton(_mainPanel.transform, QuitButtonName, LobbyRules.MainQuitLabel, columnX, firstY + step * 3f, buttonWidth, buttonHeight, RequestQuit);
            _mainStatusText = CreateText(MainStatusTextName, _mainPanel.transform, string.Empty, 15, FontStyle.Normal);
            SetTopLeft((RectTransform)_mainStatusText.transform, columnX, 486f, 520f, 40f);
            _mainStatusText.color = new Color(1f, 0.76f, 0.6f, 1f);
            _mainStatusText.alignment = TextAnchor.UpperLeft;
            _mainStatusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _mainStatusText.verticalOverflow = VerticalWrapMode.Overflow;

            // Lobby panel (centre).
            _lobbyPanel = CreateUiObject(LobbyPanelName, canvasGo.transform);
            SetCenter((RectTransform)_lobbyPanel.transform, 480f, 512f);
            Image lobbyImage = _lobbyPanel.AddComponent<Image>();
            lobbyImage.color = new Color(0.03f, 0.05f, 0.09f, 0.9f);
            Text lobbyTitle = CreateText(LobbyTitleTextName, _lobbyPanel.transform, LobbyRules.LobbyTitleText, 24, FontStyle.Bold);
            SetTopLeft((RectTransform)lobbyTitle.transform, 24f, 18f, 432f, 32f);
            _playerListText = CreateText(PlayerListTextName, _lobbyPanel.transform, LobbyRules.PlayerListEmptyText, 18, FontStyle.Normal);
            SetTopLeft((RectTransform)_playerListText.transform, 24f, 58f, 432f, 140f);
            _playerListText.alignment = TextAnchor.UpperLeft;
            _playerListText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _playerListText.verticalOverflow = VerticalWrapMode.Overflow;
            _lobbyStatusText = CreateText(LobbyStatusTextName, _lobbyPanel.transform, string.Empty, 16, FontStyle.Normal);
            SetTopLeft((RectTransform)_lobbyStatusText.transform, 24f, 204f, 432f, 26f);
            _startButton = CreateButton(_lobbyPanel.transform, StartButtonName, LobbyRules.StartLabel, 24f, 240f, 432f, 42f, RequestStart);
            CreateButton(_lobbyPanel.transform, LeaveRoomButtonName, LobbyRules.LeaveRoomLabel, 24f, 294f, 138f, 38f, RequestLeaveRoom);
            CreateButton(_lobbyPanel.transform, SettingsButtonName, LobbyRules.SettingsLabel, 171f, 294f, 138f, 38f, OpenSettings);
            CreateButton(_lobbyPanel.transform, QuitButtonName, LobbyRules.QuitLabel, 318f, 294f, 138f, 38f, RequestQuit);
            _saveSummaryText = CreateText(SaveSummaryTextName, _lobbyPanel.transform, string.Empty, 15, FontStyle.Normal);
            SetTopLeft((RectTransform)_saveSummaryText.transform, 24f, 342f, 432f, 44f);
            _saveSummaryText.alignment = TextAnchor.UpperLeft;
            _saveSummaryText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _saveSummaryText.verticalOverflow = VerticalWrapMode.Overflow;
            _continueButton = CreateButton(_lobbyPanel.transform, ContinueButtonName, LobbyRules.ContinueLabel, 24f, 392f, 432f, 42f, RequestContinue);
            _newGameButton = CreateButton(_lobbyPanel.transform, NewGameButtonName, LobbyRules.NewGameLabel, 24f, 440f, 432f, 42f, RequestNewGame);
            _saveSummaryText.gameObject.SetActive(false);
            _continueButton.gameObject.SetActive(false);
            _newGameButton.gameObject.SetActive(false);

            // Game-over overlay (centre).
            _gameOverPanel = CreateUiObject(GameOverPanelName, canvasGo.transform);
            SetCenter((RectTransform)_gameOverPanel.transform, 760f, 210f);
            Image overImage = _gameOverPanel.AddComponent<Image>();
            overImage.color = new Color(0.35f, 0.03f, 0.03f, 0.85f);
            _gameOverTitleText = CreateText(GameOverTitleTextName, _gameOverPanel.transform, string.Empty, 24, FontStyle.Bold);
            SetTopLeft((RectTransform)_gameOverTitleText.transform, 20f, 24f, 720f, 40f);
            _gameOverTitleText.alignment = TextAnchor.MiddleCenter;
            _gameOverHintText = CreateText(GameOverHintTextName, _gameOverPanel.transform, string.Empty, 17, FontStyle.Normal);
            SetTopLeft((RectTransform)_gameOverHintText.transform, 20f, 74f, 720f, 28f);
            _gameOverHintText.alignment = TextAnchor.MiddleCenter;
            _returnToLobbyButton = CreateButton(_gameOverPanel.transform, ReturnToLobbyButtonName, LobbyRules.ReturnToLobbyLabel, 240f, 126f, 280f, 44f, RequestReturnToLobby);

            // Plan 8 hidden ending overlay (centre, celebratory green).
            _endingPanel = CreateUiObject(EndingPanelName, canvasGo.transform);
            SetCenter((RectTransform)_endingPanel.transform, 760f, 260f);
            Image endingImage = _endingPanel.AddComponent<Image>();
            endingImage.color = new Color(0.08f, 0.22f, 0.12f, 0.90f);
            _endingTitleText = CreateText(EndingTitleTextName, _endingPanel.transform, string.Empty, 24, FontStyle.Bold);
            SetTopLeft((RectTransform)_endingTitleText.transform, 20f, 24f, 720f, 40f);
            _endingTitleText.alignment = TextAnchor.MiddleCenter;
            _endingBodyText = CreateText(EndingBodyTextName, _endingPanel.transform, string.Empty, 17, FontStyle.Normal);
            SetTopLeft((RectTransform)_endingBodyText.transform, 20f, 74f, 720f, 56f);
            _endingBodyText.alignment = TextAnchor.MiddleCenter;
            _endingBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _endingBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            _endingHintText = CreateText(EndingHintTextName, _endingPanel.transform, string.Empty, 16, FontStyle.Normal);
            SetTopLeft((RectTransform)_endingHintText.transform, 20f, 136f, 720f, 28f);
            _endingHintText.alignment = TextAnchor.MiddleCenter;
            _endingReturnToLobbyButton = CreateButton(_endingPanel.transform, ReturnToLobbyButtonName, LobbyRules.ReturnToLobbyLabel, 240f, 180f, 280f, 44f, RequestReturnToLobby);

            // Audio settings (composed panel builds its own SettingsPanel under SettingsRoot).
            GameObject settingsRoot = CreateUiObject(SettingsRootName, canvasGo.transform);
            StretchFull((RectTransform)settingsRoot.transform, 0f, 0f);
            _settingsPanel = settingsRoot.AddComponent<AudioSettingsPanel>();

            SetPanelActive(_lobbyPanel, false);
            SetPanelActive(_gameOverPanel, false);
            SetPanelActive(_endingPanel, false);
            UiTheme.Restyle(canvasGo.transform);

            // Midnight Harvest Display font: text-only title banner, panel headings and the primary
            // main-menu buttons. The original Text components (names / messages) stay intact.
            UiTheme.ApplyDisplayFont(title, 50f, 2f);
            UiTheme.ApplyDisplayFont(lobbyTitle, 24f, 1.5f);
            foreach (string primaryButton in new[] { SoloButtonName, CoopButtonName, SettingsButtonName, QuitButtonName })
            {
                Transform buttonTransform = _mainPanel.transform.Find(primaryButton);
                Text buttonLabel = buttonTransform != null ? buttonTransform.Find("Label")?.GetComponent<Text>() : null;
                UiTheme.ApplyDisplayFont(buttonLabel, 24f, 1.5f);
            }

            RefreshUi();
        }

        /// <summary>
        /// Procedural fallback backdrop (used only if Resources/UI/LobbyBackground is missing):
        /// deep navy sky, scattered stars, a warm ember band at the horizon and dark earth below it.
        /// </summary>
        private static Texture2D CreateBackdropTexture()
        {
            const int width = 128;
            const int height = 64;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "MainMenuBackdrop",
            };
            var pixels = new Color[width * height];
            Color earth = new Color(0.05f, 0.045f, 0.06f, 1f);
            Color horizon = new Color(0.42f, 0.24f, 0.11f, 1f);
            Color midSky = new Color(0.09f, 0.09f, 0.2f, 1f);
            Color topSky = new Color(0.025f, 0.035f, 0.09f, 1f);
            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);
                Color rowColor;
                if (t < 0.30f)
                {
                    rowColor = Color.Lerp(earth, horizon, Mathf.SmoothStep(0f, 1f, t / 0.30f * 0.55f));
                }
                else if (t < 0.52f)
                {
                    rowColor = Color.Lerp(horizon, midSky, Mathf.SmoothStep(0f, 1f, (t - 0.30f) / 0.22f));
                }
                else
                {
                    rowColor = Color.Lerp(midSky, topSky, (t - 0.52f) / 0.48f);
                }

                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = rowColor;
                }
            }

            // Deterministic stars in the upper sky.
            uint seed = 0x9E3779B9u;
            for (int i = 0; i < 90; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                int sx = (int)(seed % (uint)width);
                seed = seed * 1664525u + 1013904223u;
                int sy = (int)(height * 0.54f) + (int)(seed % (uint)Mathf.Max(1, (int)(height * 0.44f)));
                if (sy < 0 || sy >= height)
                {
                    continue;
                }

                float brightness = 0.5f + ((seed >> 24) & 0xFF) / 510f;
                pixels[sy * width + sx] = Color.Lerp(pixels[sy * width + sx], new Color(1f, 0.95f, 0.85f, 1f), brightness);
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static void CreateAccentStrip(string name, Transform parent, Vector2 anchor, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            GameObject go = CreateUiObject(name, parent);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(0f, sizeDelta.y);
            Image image = go.AddComponent<Image>();
            image.color = new Color(0.95f, 0.72f, 0.32f, 0.95f);
            image.raycastTarget = false;
            // Stretch horizontally: anchor min/max x span the full parent width.
            rect.anchorMin = new Vector2(0f, anchor.y);
            rect.anchorMax = new Vector2(1f, anchor.y);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = sizeDelta;
        }

        private Button CreateMenuButton(Transform parent, string name, string label, float x, float y, float width, float height, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateUiObject(name, parent);
            SetTopLeft((RectTransform)go.transform, x, y, width, height);
            Image background = go.AddComponent<Image>();
            background.color = new Color(0.09f, 0.11f, 0.18f, 0.92f);

            Button button = go.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(onClick);

            GameObject accentGo = CreateUiObject("Accent", go.transform);
            RectTransform accentRect = (RectTransform)accentGo.transform;
            accentRect.anchorMin = new Vector2(0f, 0f);
            accentRect.anchorMax = new Vector2(0f, 1f);
            accentRect.pivot = new Vector2(0f, 0.5f);
            accentRect.anchoredPosition = Vector2.zero;
            accentRect.sizeDelta = new Vector2(5f, 0f);
            Image accentImage = accentGo.AddComponent<Image>();
            accentImage.color = new Color(0.95f, 0.72f, 0.32f, 0.9f);
            accentImage.raycastTarget = false;

            Text text = CreateText("Label", go.transform, label, 24, FontStyle.Bold);
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.97f, 0.94f, 0.87f, 1f);
            StretchFull((RectTransform)text.transform, 0f, 0f);
            return button;
        }

        private Button CreateButton(Transform parent, string name, string label, float x, float y, float width, float height, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateUiObject(name, parent);
            SetTopLeft((RectTransform)go.transform, x, y, width, height);
            Image background = go.AddComponent<Image>();
            background.color = new Color(0.22f, 0.3f, 0.42f, 0.95f);

            Button button = go.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(onClick);

            Text text = CreateText("Label", go.transform, label, 16, FontStyle.Normal);
            text.alignment = TextAnchor.MiddleCenter;
            StretchFull((RectTransform)text.transform, 0f, 0f);
            return button;
        }

        private Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style)
        {
            GameObject go = CreateUiObject(name, parent);
            Text text = go.AddComponent<Text>();
            text.font = _font;
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            return text;
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetCenter(RectTransform rect, float width, float height)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void StretchFull(RectTransform rect, float paddingX, float paddingY)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(paddingX, paddingY);
            rect.offsetMax = new Vector2(-paddingX, -paddingY);
        }
    }
}
