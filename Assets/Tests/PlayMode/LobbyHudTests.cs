using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class LobbyHudTests
    {
        private const ushort TestPort = 47934;
        private const string Canvas = "LobbyCanvas/";
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private NetworkManager _manager;
        private GameObject _managerGo;
        private GameObject _hudGo;
        private LobbyHud _hud;
        private AudioManager _audio;
        private GameObject _audioGo;
        private LobbyManager _lobbyMgr;
        private DayNightCycle _cycleMgr;
        private EconomyManager _economyMgr;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        [SetUp]
        public void SetUp()
        {
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.Destroy(go);
            _spawned.Clear();
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_audioGo != null) UnityEngine.Object.Destroy(_audioGo);
            yield return null;
            yield return null;
            foreach (LobbyManager leftover in UnityEngine.Object.FindObjectsByType<LobbyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DayNightCycle leftover in UnityEngine.Object.FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (EconomyManager leftover in UnityEngine.Object.FindObjectsByType<EconomyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (NetworkPlayer leftover in UnityEngine.Object.FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (NetworkManager leftover in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
        }

        private LobbyHud CreateHud()
        {
            _hudGo = new GameObject("LobbyHud");
            _hud = _hudGo.AddComponent<LobbyHud>();
            return _hud;
        }

        private IEnumerator StartHostWithLobby()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject lobbyPrefab = Resources.Load<GameObject>("Network/LobbyManager");
            Assert.IsNotNull(playerPrefab);
            Assert.IsNotNull(cyclePrefab);
            Assert.IsNotNull(economyPrefab);
            Assert.IsNotNull(lobbyPrefab);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = playerPrefab };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(cyclePrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(lobbyPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            NetworkSession session = _managerGo.AddComponent<NetworkSession>();
            Assert.IsTrue(session.StartHost(TestPort, true));

            GameObject cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
            _spawned.Add(cycleGo);
            _cycleMgr = cycleGo.GetComponent<DayNightCycle>();
            cycleGo.GetComponent<NetworkObject>().Spawn(true);
            GameObject economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _spawned.Add(economyGo);
            _economyMgr = economyGo.GetComponent<EconomyManager>();
            economyGo.GetComponent<NetworkObject>().Spawn(true);
            GameObject lobbyGo = UnityEngine.Object.Instantiate(lobbyPrefab);
            _spawned.Add(lobbyGo);
            _lobbyMgr = lobbyGo.GetComponent<LobbyManager>();
            _lobbyMgr.ConfigureServer(30f);
            lobbyGo.GetComponent<NetworkObject>().Spawn(true);

            yield return WaitUntil(() => _lobbyMgr.BoundCycle == _cycleMgr && _lobbyMgr.BoundEconomy == _economyMgr, 3f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hud_WithoutSession_ShowsMainPanel_AndOpensSettings()
        {
            CreateHud();
            yield return null;
            Assert.IsTrue(_hud.IsMainPanelVisible);
            Assert.IsFalse(_hud.IsLobbyPanelVisible);
            Assert.IsFalse(_hud.IsGameOverPanelVisible);
            Assert.IsFalse(_hud.IsSettingsOpen);
            Assert.AreEqual("SOLO", _hud.transform.Find(Canvas + "MainPanel/SoloButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("COOP", _hud.transform.Find(Canvas + "MainPanel/CoopButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("SETTINGS", _hud.transform.Find(Canvas + "MainPanel/SettingsButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("QUIT", _hud.transform.Find(Canvas + "MainPanel/QuitButton/Label").GetComponent<Text>().text);
            Assert.AreEqual(LobbyRules.MainTitleText, _hud.TitleText);
            Assert.IsNotNull(_hud.transform.Find(Canvas + "MainPanel/TitleBanner"));
            Assert.IsNotNull(_hud.transform.Find(Canvas + "MainPanel/Backdrop"));
            Assert.IsNotNull(_hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>());
            Assert.IsNotNull(_hud.transform.Find(Canvas + "GameOverPanel/ReturnToLobbyButton").GetComponent<Button>());

            _hud.transform.Find(Canvas + "MainPanel/SettingsButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(_hud.IsSettingsOpen);
            Assert.IsTrue(_hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel").gameObject.activeSelf);

            _hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel/CloseButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsFalse(_hud.IsSettingsOpen);
        }

        [Test]
        public void ComputeCoverUv_CropsWithoutStretching_ForAnyAspect()
        {
            Rect same = LobbyHud.ComputeCoverUv(16f / 9f, 16f / 9f);
            Assert.AreEqual(0f, same.x, 0.0001f);
            Assert.AreEqual(0f, same.y, 0.0001f);
            Assert.AreEqual(1f, same.width, 0.0001f);
            Assert.AreEqual(1f, same.height, 0.0001f);

            // 4:3 artwork in a 16:9 view: crop top/bottom, keep full width.
            Rect wider = LobbyHud.ComputeCoverUv(4f / 3f, 16f / 9f);
            Assert.AreEqual(1f, wider.width, 0.0001f);
            Assert.AreEqual(0.75f, wider.height, 0.0001f);
            Assert.AreEqual(0.125f, wider.y, 0.0001f);
            Assert.AreEqual(16f / 9f, (wider.width * (4f / 3f)) / wider.height, 0.0001f, "Cover crop matches the view aspect (no distortion).");

            // 16:9 artwork in a 4:3 (or portrait) view: crop left/right, keep full height.
            Rect taller = LobbyHud.ComputeCoverUv(16f / 9f, 4f / 3f);
            Assert.AreEqual(1f, taller.height, 0.0001f);
            Assert.AreEqual(0.75f, taller.width, 0.0001f);
            Assert.AreEqual(0.125f, taller.x, 0.0001f);
            Assert.AreEqual(4f / 3f, (taller.width * (16f / 9f)) / taller.height, 0.0001f, "Cover crop matches the view aspect (no distortion).");

            // 16:9 artwork in a portrait (9:16) view.
            Rect portrait = LobbyHud.ComputeCoverUv(16f / 9f, 9f / 16f);
            Assert.AreEqual(1f, portrait.height, 0.0001f);
            Assert.AreEqual((9f / 16f) / (16f / 9f), portrait.width, 0.0001f);
            Assert.AreEqual(9f / 16f, (portrait.width * (16f / 9f)) / portrait.height, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Hud_MainMenu_SketchLayout_AndCoopButtonTogglesConnectionPanel()
        {
            var menuGo = new GameObject("ConnectionMenu");
            ConnectionMenu menu = menuGo.AddComponent<ConnectionMenu>();
            CreateHud();
            yield return null;

            Assert.IsNotNull(_hud.CoopMenu, "LobbyHud resolves the scene ConnectionMenu.");
            Assert.IsFalse(menu.IsPanelVisible, "Co-op panel is hidden until COOP is pressed.");

            RectTransform banner = (RectTransform)_hud.transform.Find(Canvas + "MainPanel/TitleBanner");
            Assert.IsNotNull(banner);
            Assert.AreEqual(new Vector2(0.5f, 1f), banner.anchorMin, "Title banner sits at the top centre.");
            Assert.AreEqual(0f, banner.anchoredPosition.x, 0.5f);
            Text title = _hud.transform.Find(Canvas + "MainPanel/TitleBanner/TitleText").GetComponent<Text>();
            Assert.AreEqual(LobbyRules.MainTitleText, title.text);
            RawImage backdrop = _hud.transform.Find(Canvas + "MainPanel/Backdrop").GetComponent<RawImage>();
            Assert.IsNotNull(backdrop, "Backdrop is a RawImage so the artwork can be cover-cropped via uvRect.");
            Assert.IsNotNull(backdrop.texture, "Backdrop renders the lobby artwork texture.");
            Assert.IsTrue(backdrop.texture.name.Contains("LobbyBackground"), "Backdrop uses Resources/UI/LobbyBackground.jpg, found " + backdrop.texture.name);
            Assert.IsNotNull(_hud.transform.Find(Canvas + "MainPanel/BackdropShade").GetComponent<Image>(), "A shade overlay keeps the banner/buttons readable.");
            Rect uv = backdrop.uvRect;
            Assert.Greater(uv.width, 0f);
            Assert.Greater(uv.height, 0f);
            Assert.GreaterOrEqual(uv.x, -0.0001f);
            Assert.GreaterOrEqual(uv.y, -0.0001f);
            Assert.LessOrEqual(uv.x + uv.width, 1.0001f, "Cover crop stays inside the artwork.");
            Assert.LessOrEqual(uv.y + uv.height, 1.0001f, "Cover crop stays inside the artwork.");

            RectTransform solo = (RectTransform)_hud.transform.Find(Canvas + "MainPanel/SoloButton");
            RectTransform coop = (RectTransform)_hud.transform.Find(Canvas + "MainPanel/CoopButton");
            RectTransform settings = (RectTransform)_hud.transform.Find(Canvas + "MainPanel/SettingsButton");
            RectTransform quit = (RectTransform)_hud.transform.Find(Canvas + "MainPanel/QuitButton");
            Assert.AreEqual(solo.anchoredPosition.x, coop.anchoredPosition.x, 0.5f, "Menu buttons share one left column.");
            Assert.AreEqual(coop.anchoredPosition.x, settings.anchoredPosition.x, 0.5f);
            Assert.AreEqual(settings.anchoredPosition.x, quit.anchoredPosition.x, 0.5f);
            Assert.Greater(solo.anchoredPosition.y, coop.anchoredPosition.y, "SOLO is above COOP.");
            Assert.Greater(coop.anchoredPosition.y, settings.anchoredPosition.y, "COOP is above SETTINGS.");
            Assert.Greater(settings.anchoredPosition.y, quit.anchoredPosition.y, "SETTINGS is above QUIT.");
            Assert.Less(solo.anchoredPosition.x, 480f, "Button column is on the left half.");

            coop.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(menu.IsPanelVisible, "COOP reveals the connection panel.");
            menu.transform.Find("ConnectionCanvas/ConnectionPanel/CloseButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsFalse(menu.IsPanelVisible, "Back hides the connection panel.");

            coop.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(menu.IsPanelVisible);
            settings.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(_hud.IsSettingsOpen, "SETTINGS opens the audio settings panel.");
            Assert.IsFalse(menu.IsPanelVisible, "Opening the modal settings closes the co-op panel.");
            _hud.SettingsPanel.Close();
            yield return null;
            UnityEngine.Object.Destroy(menuGo);
        }

        [UnityTest]
        public IEnumerator Hud_SettingsSliders_FollowAudioContract_And_ResetDefaults()
        {
            _audioGo = new GameObject("TestAudioManager");
            _audio = _audioGo.AddComponent<AudioManager>();
            CreateHud();
            yield return null;
            _hud.OpenSettings();
            yield return null;
            Assert.AreEqual(SfxId.UiClick, _audio.LastPlayedSfx);

            Slider master = _hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel/Rows/MasterRow/Slider").GetComponent<Slider>();
            master.value = 0.3f;
            Assert.AreEqual(0.3f, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(0.3f, _audio.MasterVolume, 0.0001f);
            Assert.AreEqual("30%", _hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel/Rows/MasterRow/ValueText").GetComponent<Text>().text);

            _hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel/ResetDefaultsButton").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(AudioSettingsStore.DefaultMaster, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultMaster, _audio.MasterVolume, 0.0001f);
            Assert.AreEqual(SfxId.UiConfirm, _audio.LastPlayedSfx);
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.MasterKey));

            _hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel/CloseButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsFalse(_hud.IsSettingsOpen);
            Assert.AreEqual(SfxId.UiBack, _audio.LastPlayedSfx);
        }

        [UnityTest]
        public IEnumerator Hud_Quit_LeavesSession_ThenInvokesHandler()
        {
            CreateHud();
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            Assert.IsNotNull(playerPrefab);
            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = playerPrefab };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            NetworkSession session = _managerGo.AddComponent<NetworkSession>();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return null;
            yield return null;
            int quitCalled = 0;
            bool activeAtQuit = true;
            _hud.QuitHandler = () =>
            {
                quitCalled++;
                activeAtQuit = session.IsActive;
            };

            _hud.transform.Find(Canvas + "MainPanel/QuitButton").GetComponent<Button>().onClick.Invoke();
            yield return WaitUntil(() => quitCalled == 1, 2f);
            Assert.IsFalse(activeAtQuit, "Quit must leave the netcode session before invoking the quit handler.");
            Assert.IsFalse(session.IsActive);
            Assert.AreEqual(NetworkSession.DisconnectedStatus, session.Status);
            yield return null;
            Assert.IsTrue(_hud.IsMainPanelVisible);
        }

        [UnityTest]
        public IEnumerator Hud_HostLobby_ShowsPlayerList_StartOnlyForHost_AndHidesOnPlaying()
        {
            CreateHud();
            yield return StartHostWithLobby();
            LobbyManager lobby = _lobbyMgr;
            DayNightCycle cycle = _cycleMgr;
            yield return WaitUntil(() => _hud.BoundLobby == lobby, 2f);
            yield return null;

            Assert.IsFalse(_hud.IsMainPanelVisible, "Connected peers hide the pre-connection main panel.");
            Assert.IsTrue(_hud.IsLobbyPanelVisible);
            Assert.IsFalse(_hud.IsGameOverPanelVisible);
            Assert.AreEqual("Player 1 (Host) (You)", _hud.PlayerListText);
            Assert.AreEqual(LobbyRules.FormatLobbyStatus(1, true), _hud.LobbyStatusText);
            Button start = _hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            Assert.IsTrue(start.gameObject.activeSelf);
            Assert.IsTrue(start.interactable);
            Assert.IsTrue(cycle.IsPaused);

            start.onClick.Invoke();
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Playing, 2f);
            yield return null;
            Assert.IsFalse(_hud.IsLobbyPanelVisible);
            Assert.IsFalse(_hud.IsGameOverPanelVisible);
            Assert.IsFalse(cycle.IsPaused);
            Assert.AreEqual(1, lobby.RoundNumber);
        }

        [UnityTest]
        public IEnumerator Hud_BlocksLocalPlayerInput_OnOverlays_AndRestoresWhenPlaying()
        {
            CreateHud();
            yield return StartHostWithLobby();
            LobbyManager lobby = _lobbyMgr;
            EconomyManager economy = _economyMgr;
            yield return WaitUntil(() => _hud.BoundLobby == lobby, 2f);
            NetworkPlayer player = null;
            yield return WaitUntil(() => (player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>()) != null, 3f);
            FirstPersonController fpc = player.GetComponent<FirstPersonController>();
            Assert.IsNotNull(fpc);
            yield return WaitUntil(() => fpc.IsInputBlocked && !fpc.IsCursorLocked, 2f);
            Assert.IsTrue(_hud.IsLobbyPanelVisible);
            Assert.IsTrue(fpc.IsInputBlocked, "Lobby overlay blocks local player input.");
            Assert.IsFalse(fpc.IsCursorLocked, "Lobby overlay unlocks the cursor.");

            Assert.AreEqual(LobbyActionResult.Ok, lobby.ServerStartRound());
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Playing, 2f);
            yield return WaitUntil(() => !fpc.IsInputBlocked && fpc.IsCursorLocked, 2f);
            Assert.IsFalse(_hud.IsLobbyPanelVisible);
            Assert.IsFalse(fpc.IsInputBlocked, "Playing restores player input.");
            Assert.IsTrue(fpc.IsCursorLocked, "Playing relocks the cursor.");

            while (!economy.IsGameOver) economy.ServerAdvanceDay(economy.DueDay + 1);
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.GameOver, 2f);
            yield return WaitUntil(() => fpc.IsInputBlocked && !fpc.IsCursorLocked, 2f);
            Assert.IsTrue(_hud.IsGameOverPanelVisible);
            Assert.IsTrue(fpc.IsInputBlocked, "Game over overlay blocks input.");
            Assert.IsFalse(fpc.IsCursorLocked, "Game over overlay unlocks the cursor.");
        }

        [UnityTest]
        public IEnumerator Hud_GameOverPanel_ShowsResult_And_ReturnToLobbyWorks()
        {
            CreateHud();
            yield return StartHostWithLobby();
            LobbyManager lobby = _lobbyMgr;
            DayNightCycle cycle = _cycleMgr;
            EconomyManager economy = _economyMgr;
            yield return WaitUntil(() => _hud.BoundLobby == lobby, 2f);
            Assert.AreEqual(LobbyActionResult.Ok, lobby.ServerStartRound());
            yield return null;

            while (!economy.IsGameOver) economy.ServerAdvanceDay(economy.DueDay + 1);
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.GameOver, 2f);
            yield return null;

            Assert.IsTrue(_hud.IsGameOverPanelVisible);
            Assert.IsFalse(_hud.IsLobbyPanelVisible);
            Assert.AreEqual(LobbyRules.FormatGameOverTitle(GameOverReason.OverdueRounds), _hud.GameOverTitleText);
            Assert.AreEqual(LobbyRules.GameOverHostHintText, _hud.GameOverHintText);
            Button back = _hud.transform.Find(Canvas + "GameOverPanel/ReturnToLobbyButton").GetComponent<Button>();
            Assert.IsTrue(back.gameObject.activeSelf);

            back.onClick.Invoke();
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Lobby, 2f);
            yield return null;
            Assert.IsTrue(_hud.IsLobbyPanelVisible);
            Assert.IsFalse(_hud.IsGameOverPanelVisible);
            Assert.IsTrue(cycle.IsPaused);
        }
    }
}
