using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class LobbySceneTests
    {
        private const ushort TestPort = 47935;
        private const string Canvas = "LobbyCanvas/";

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator LoadCoopScene()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
            // Coop_Test now carries a SaveManager (Plan 9). Point every loaded scene SaveManager at an
            // in-memory store so these lobby tests neither read a leftover save (which would swap
            // Start for Continue/New Game) nor write to the real save folder. (NGO moves each loaded
            // NetworkManager to DontDestroyOnLoad, so earlier loads can still be resident.)
            foreach (SaveManager save in UnityEngine.Object.FindObjectsByType<SaveManager>(FindObjectsSortMode.None))
            {
                save.ConfigureServer(new MemorySaveStore());
            }
        }

        private static IEnumerator StopHost(NetworkSession session, NetworkManager nm)
        {
            session.Leave();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (nm.IsListening && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsListening) candidate.Shutdown();
            }
            yield return null;
            yield return null;
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null) UnityEngine.Object.Destroy(candidate.gameObject);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasLobbyWiring_WithoutHost()
        {
            yield return LoadCoopScene();
            LobbyHud hud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
            Assert.IsNotNull(hud, "LobbyHud missing from Coop_Test.");
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            LobbyBootstrap bootstrap = nm.GetComponent<LobbyBootstrap>();
            Assert.IsNotNull(bootstrap, "LobbyBootstrap must sit on the NetworkManager object.");
            Assert.IsNotNull(bootstrap.GetComponent<NetworkManager>());
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<LobbyManager>(), "LobbyManager must only exist after hosting starts.");

            bool lobbyPrefabRegistered = false;
            foreach (NetworkPrefab entry in nm.NetworkConfig.Prefabs.Prefabs)
            {
                if (entry.Prefab != null && entry.Prefab.GetComponent<LobbyManager>() != null) lobbyPrefabRegistered = true;
            }
            Assert.IsTrue(lobbyPrefabRegistered, "LobbyManager prefab must be registered on NetworkManager.");

            Assert.IsTrue(hud.transform.Find(Canvas + "MainPanel").gameObject.activeSelf);
            Assert.IsFalse(hud.transform.Find(Canvas + "LobbyPanel").gameObject.activeSelf);
            Assert.IsFalse(hud.transform.Find(Canvas + "GameOverPanel").gameObject.activeSelf);
            Assert.IsNotNull(hud.transform.Find(Canvas + "MainPanel/SoloButton").GetComponent<Button>());
            Assert.IsNotNull(hud.transform.Find(Canvas + "MainPanel/CoopButton").GetComponent<Button>());
            Assert.IsNotNull(hud.transform.Find(Canvas + "MainPanel/SettingsButton").GetComponent<Button>());
            Assert.IsNotNull(hud.transform.Find(Canvas + "MainPanel/QuitButton").GetComponent<Button>());
            Assert.AreEqual("SOLO", hud.transform.Find(Canvas + "MainPanel/SoloButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("COOP", hud.transform.Find(Canvas + "MainPanel/CoopButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("SETTINGS", hud.transform.Find(Canvas + "MainPanel/SettingsButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("QUIT", hud.transform.Find(Canvas + "MainPanel/QuitButton/Label").GetComponent<Text>().text);
            Assert.AreEqual(LobbyRules.MainTitleText, hud.transform.Find(Canvas + "MainPanel/TitleBanner/TitleText").GetComponent<Text>().text);
            Assert.IsNotNull(hud.transform.Find(Canvas + "MainPanel/Backdrop").GetComponent<RawImage>().texture, "Backdrop renders the lobby artwork.");

            // HostButton keeps its legacy GameObject name (CoopSceneTests) but shows the lobby label;
            // the co-op panel lives under ConnectionCanvas and is hidden until COOP is pressed.
            ConnectionMenu menu = UnityEngine.Object.FindFirstObjectByType<ConnectionMenu>();
            Assert.IsNotNull(menu);
            Assert.IsFalse(menu.IsPanelVisible);
            const string CoopPanel = "ConnectionCanvas/ConnectionPanel/";
            Text hostLabel = menu.transform.Find(CoopPanel + "HostButton/Label").GetComponent<Text>();
            Assert.AreEqual("Create Room", hostLabel.text);
            Assert.AreEqual("Join", menu.transform.Find(CoopPanel + "JoinButton/Label").GetComponent<Text>().text);

            // Existing HUDs stay hidden before hosting (legacy invariants).
            GameObject economyCanvasGo = GameObject.Find("EconomyCanvas");
            Assert.IsTrue(economyCanvasGo == null || !economyCanvasGo.GetComponent<Canvas>().enabled);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DayNightCycle>());
        }

        [UnityTest]
        public IEnumerator Host_LegacyStartHost_SkipsLobby_StartsInPlaying()
        {
            yield return LoadCoopScene();
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            NetworkSession session = nm.GetComponent<NetworkSession>();
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => nm.IsHost && nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            LobbyManager lobby = null;
            DayNightCycle cycle = null;
            yield return WaitUntil(() => (lobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>()) != null && lobby.IsSpawned
                && (cycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>()) != null && cycle.IsSpawned, 5f);
            yield return WaitUntil(() => lobby.BoundCycle == cycle, 3f);
            yield return null;
            Assert.IsFalse(session.StartInLobby);
            Assert.AreEqual(LobbyPhase.Playing, lobby.Phase);
            Assert.AreEqual(1, lobby.RoundNumber);
            Assert.IsFalse(cycle.IsPaused, "Legacy StartHost must not hold the clock paused.");
            LobbyHud hud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
            yield return WaitUntil(() => hud.BoundLobby == lobby, 2f);
            yield return null;
            Assert.IsFalse(hud.IsMainPanelVisible);
            Assert.IsFalse(hud.IsLobbyPanelVisible);
            Assert.IsFalse(hud.IsGameOverPanelVisible);
            yield return StopHost(session, nm);
        }

        [UnityTest]
        public IEnumerator Host_CreateRoom_PausesDay_StartResetsDirtyState_GameOverReturnsToLobby_StartAgain()
        {
            yield return LoadCoopScene();
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            NetworkSession session = nm.GetComponent<NetworkSession>();
            LobbyHud hud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort, true));
            yield return WaitUntil(() => nm.IsHost && nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            LobbyManager lobby = null;
            DayNightCycle cycle = null;
            EconomyManager economy = null;
            FarmManager farm = null;
            yield return WaitUntil(() => (lobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>()) != null && lobby.IsSpawned
                && (cycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>()) != null && cycle.IsSpawned
                && (economy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>()) != null && economy.IsSpawned
                && (farm = UnityEngine.Object.FindFirstObjectByType<FarmManager>()) != null && farm.IsSpawned, 5f);
            yield return WaitUntil(() => lobby.BoundCycle == cycle && lobby.BoundEconomy == economy && economy.BoundFarm == farm, 3f);
            yield return WaitUntil(() => hud.BoundLobby == lobby, 2f);
            yield return null;

            Assert.IsTrue(session.StartInLobby);
            Assert.AreEqual(LobbyPhase.Lobby, lobby.Phase);
            Assert.AreEqual(0, lobby.RoundNumber);
            Assert.IsTrue(cycle.IsPaused, "Create Room holds the day/night clock paused.");
            Assert.IsTrue(hud.IsLobbyPanelVisible);
            Assert.IsFalse(hud.IsMainPanelVisible);
            Assert.AreEqual("Player 1 (Host) (You)", hud.PlayerListText);
            float frozen = cycle.PhaseRemainingSeconds;
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(frozen, cycle.PhaseRemainingSeconds, 0.0001f, "Paused lobby clock does not tick.");

            // Dirty state while in lobby: economy + farm.
            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerBuySeeds()); // money 20, seeds 4
            ulong actor = nm.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerAddSpecialMoney(30));

            Button start = hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            Assert.IsTrue(start.gameObject.activeSelf);
            start.onClick.Invoke();
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Playing, 2f);
            yield return null;

            Assert.AreEqual(1, lobby.RoundNumber);
            Assert.IsFalse(hud.IsLobbyPanelVisible);
            Assert.IsFalse(cycle.IsPaused);
            Assert.AreEqual(1, cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, cycle.CurrentPhase);
            Assert.AreEqual(1, cycle.ResetEpoch);
            Assert.AreEqual(40, economy.Money);
            Assert.AreEqual(0, economy.SpecialMoney);
            Assert.AreEqual(1, economy.Round);
            Assert.AreEqual(3, economy.DueDay);
            Assert.AreEqual(10, farm.SeedStock, "A fresh round starts with the 10 starter rice seeds.");
            Assert.AreEqual(0, farm.RiceStock);
            Assert.AreEqual(FarmPlotState.Empty, farm.GetPlot(0));

            // Dirty again, then real tax game over via overdue rounds.
            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerBuySeeds()); // money 20
            for (int guard = 0; guard < 6 && !economy.IsGameOver; guard++)
            {
                economy.ServerAdvanceDay(economy.DueDay + 1);
            }
            Assert.IsTrue(economy.IsGameOver);
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.GameOver, 2f);
            yield return null;
            Assert.IsTrue(hud.IsGameOverPanelVisible);
            Assert.IsFalse(hud.IsLobbyPanelVisible);
            Assert.AreEqual(LobbyRules.FormatGameOverTitle(economy.GameOverReason), hud.GameOverTitleText);
            Assert.IsTrue(cycle.IsPaused);
            Assert.IsTrue(economy.IsGameOver, "Returning to lobby does not reset the economy.");

            Button back = hud.transform.Find(Canvas + "GameOverPanel/ReturnToLobbyButton").GetComponent<Button>();
            Assert.IsTrue(back.gameObject.activeSelf);
            back.onClick.Invoke();
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Lobby, 2f);
            yield return null;
            Assert.IsTrue(hud.IsLobbyPanelVisible);
            Assert.IsTrue(cycle.IsPaused);

            Button startAgain = hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            startAgain.onClick.Invoke();
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Playing, 2f);
            yield return null;
            Assert.AreEqual(2, lobby.RoundNumber);
            Assert.AreEqual(2, cycle.ResetEpoch);
            Assert.AreEqual(1, cycle.DayNumber);
            Assert.IsFalse(cycle.IsPaused);
            Assert.AreEqual(40, economy.Money);
            Assert.AreEqual(0, economy.Debt);
            Assert.AreEqual(1, economy.Round);
            Assert.AreEqual(3, economy.DueDay);
            Assert.IsFalse(economy.IsGameOver);
            Assert.IsFalse(farm.IsSeized);
            Assert.AreEqual(FarmPlotState.Empty, farm.GetPlot(0));
            yield return StopHost(session, nm);
        }

        [UnityTest]
        public IEnumerator Host_QuitGame_LeavesSession_AndReturnsToMainMenu()
        {
            yield return LoadCoopScene();
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            NetworkSession session = nm.GetComponent<NetworkSession>();
            LobbyHud hud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort, true));
            yield return WaitUntil(() => nm.IsHost && nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            LobbyManager lobby = null;
            yield return WaitUntil(() => (lobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>()) != null && lobby.IsSpawned, 5f);
            yield return WaitUntil(() => hud.BoundLobby == lobby, 2f);
            yield return null;

            int quitCalled = 0;
            bool activeAtQuit = true;
            hud.QuitHandler = () =>
            {
                quitCalled++;
                activeAtQuit = session.IsActive;
            };

            Button quit = hud.transform.Find(Canvas + "LobbyPanel/QuitButton").GetComponent<Button>();
            Assert.IsTrue(quit.gameObject.activeSelf);
            quit.onClick.Invoke();
            yield return WaitUntil(() => quitCalled == 1, 2f);
            Assert.IsFalse(activeAtQuit, "Quit leaves netcode before the quit handler runs.");
            Assert.IsFalse(session.IsActive);
            Assert.AreEqual(NetworkSession.DisconnectedStatus, session.Status);
            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<LobbyManager>() == null, 3f);
            yield return null;
            yield return null;
            Assert.IsTrue(hud.IsMainPanelVisible, "Back at the main menu after quitting the room.");
            Assert.IsFalse(hud.IsLobbyPanelVisible);
            ConnectionMenu menu = UnityEngine.Object.FindFirstObjectByType<ConnectionMenu>();
            Assert.IsNotNull(menu);
            Button hostButton = menu.transform.Find("ConnectionCanvas/ConnectionPanel/HostButton").GetComponent<Button>();
            Assert.IsTrue(hostButton.interactable, "ConnectionMenu is usable again after leaving.");
            Assert.IsFalse(menu.IsPanelVisible, "After leaving, the co-op panel stays closed on the main menu.");
        }

        [UnityTest]
        public IEnumerator Hud_CoopButton_OpensConnectionPanel_AndCreateRoomEntersLobby()
        {
            yield return LoadCoopScene();
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            NetworkSession session = nm.GetComponent<NetworkSession>();
            LobbyHud hud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
            ConnectionMenu menu = UnityEngine.Object.FindFirstObjectByType<ConnectionMenu>();
            Assert.IsNotNull(menu);
            nm.SetSingleton();
            yield return null;

            Assert.IsTrue(hud.IsMainPanelVisible);
            Assert.IsFalse(menu.IsPanelVisible);
            hud.transform.Find(Canvas + "MainPanel/CoopButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(menu.IsPanelVisible, "COOP opens the connection panel.");
            Assert.IsTrue(hud.IsMainPanelVisible, "The main menu stays behind the co-op panel.");

            menu.transform.Find("ConnectionCanvas/ConnectionPanel/PortInput").GetComponent<InputField>().text = TestPort.ToString();
            menu.transform.Find("ConnectionCanvas/ConnectionPanel/HostButton").GetComponent<Button>().onClick.Invoke();
            LobbyManager lobby = null;
            yield return WaitUntil(() => session.IsActive && nm.IsHost
                && (lobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>()) != null && lobby.IsSpawned
                && lobby.Phase == LobbyPhase.Lobby, 5f);
            yield return WaitUntil(() => hud.BoundLobby == lobby, 2f);
            yield return null;
            yield return null;

            Assert.IsTrue(session.StartInLobby, "Create Room hosts through the lobby flow.");
            Assert.IsFalse(menu.IsPanelVisible, "Co-op panel hides once the session is live.");
            Assert.IsTrue(hud.IsLobbyPanelVisible);
            Assert.IsFalse(hud.IsMainPanelVisible);
            Assert.IsTrue(hud.transform.Find(Canvas + "LobbyPanel/LeaveButton").gameObject.activeInHierarchy, "Lobby panel offers Leave Room.");

            yield return StopHost(session, nm);
            yield return WaitUntil(() => hud.IsMainPanelVisible, 2f);
            Assert.IsFalse(menu.IsPanelVisible, "After leaving, the co-op panel stays closed on the main menu.");
        }

        [UnityTest]
        public IEnumerator Hud_SoloButton_StartsHost_AndEntersPlayingImmediately()
        {
            yield return LoadCoopScene();
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            NetworkSession session = nm.GetComponent<NetworkSession>();
            LobbyHud hud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
            nm.SetSingleton();
            yield return null;

            Assert.IsTrue(hud.IsMainPanelVisible);
            hud.transform.Find(Canvas + "MainPanel/SoloButton").GetComponent<Button>().onClick.Invoke();
            yield return WaitUntil(() => session.IsActive && nm.IsHost, 5f);
            LobbyManager lobby = null;
            DayNightCycle cycle = null;
            EconomyManager economy = null;
            yield return WaitUntil(() => (lobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>()) != null && lobby.IsSpawned
                && (cycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>()) != null && cycle.IsSpawned
                && (economy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>()) != null && economy.IsSpawned, 5f);
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Playing && lobby.BoundCycle == cycle && lobby.BoundEconomy == economy, 5f);
            yield return null;
            yield return null;

            Assert.IsTrue(session.StartInLobby, "SOLO hosts through the lobby flow so reset/save/host UI stay identical.");
            Assert.AreEqual(LobbyPhase.Playing, lobby.Phase, "SOLO enters Playing without stopping in the lobby.");
            Assert.AreEqual(1, lobby.RoundNumber);
            Assert.AreEqual(1, cycle.DayNumber);
            Assert.IsFalse(cycle.IsPaused);
            Assert.AreEqual(EconomyRules.StartingMoney, economy.Money);
            Assert.IsFalse(hud.IsMainPanelVisible);
            Assert.IsFalse(hud.IsLobbyPanelVisible);
            Assert.IsFalse(hud.IsSoloPending);
            yield return StopHost(session, nm);
        }

        [UnityTest]
        public IEnumerator Hud_SoloButton_WithResumableSave_ContinuesSavedRun()
        {
            yield return LoadCoopScene();
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            NetworkSession session = nm.GetComponent<NetworkSession>();
            LobbyHud hud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
            SaveManager save = nm.GetComponent<SaveManager>();
            Assert.IsNotNull(save, "Coop_Test NetworkManager carries SaveManager.");
            var store = save.Store as MemorySaveStore;
            Assert.IsNotNull(store, "LobbySceneTests configures SaveManager with a MemorySaveStore.");
            var dto = new SaveFileDto
            {
                Version = SaveRules.CurrentVersion,
                SavedAtUtc = string.Empty,
                DayNumber = 4,
                RoundNumber = 2,
                Economy = new SaveEconomyDto { Money = 120, Debt = 0, SpecialMoney = 0, Round = 1, DueDay = 6, RoundPaid = false, OverdueRounds = 0 },
                Farm = new SaveFarmDto { SeedStock = 0, FertilizerStock = 0, RiceStock = 0, Plots = new SavePlotDto[0] },
                Players = new[]
                {
                    new SavePlayerDto
                    {
                        Slot = 0,
                        ItemIds = new System.Collections.Generic.List<string>(),
                        SelectedIndex = -1,
                        Mana = ItemRules.MaxMana,
                        Stamina = ItemRules.MaxStamina,
                        ManaPotions = 0,
                        BagLevel = 0,
                        Hp = CombatRules.MaxHp,
                        RelicFloors = new System.Collections.Generic.List<int>(),
                        Parts = new System.Collections.Generic.List<SavePartDto>(),
                    },
                },
            };
            store.Write(SaveRules.SaveFileName, SaveJson.ToJson(dto));
            nm.SetSingleton();
            yield return null;

            hud.transform.Find(Canvas + "MainPanel/SoloButton").GetComponent<Button>().onClick.Invoke();
            yield return WaitUntil(() => session.IsActive && nm.IsHost, 5f);
            LobbyManager lobby = null;
            DayNightCycle cycle = null;
            EconomyManager economy = null;
            yield return WaitUntil(() => (lobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>()) != null && lobby.IsSpawned
                && (cycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>()) != null && cycle.IsSpawned
                && (economy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>()) != null && economy.IsSpawned, 5f);
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Playing && lobby.BoundCycle == cycle && lobby.BoundEconomy == economy, 5f);
            yield return null;
            yield return null;

            Assert.AreEqual(LobbyPhase.Playing, lobby.Phase);
            Assert.AreEqual(4, cycle.DayNumber, "SOLO continues the saved run instead of overwriting it.");
            Assert.AreEqual(2, lobby.RoundNumber);
            Assert.AreEqual(120, economy.Money);
            Assert.IsFalse(cycle.IsPaused);
            Assert.IsFalse(hud.IsLobbyPanelVisible);
            yield return StopHost(session, nm);
        }
    }
}

