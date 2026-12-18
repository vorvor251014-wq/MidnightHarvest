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
    public class SaveHudTests
    {
        private const ushort TestPort = 47962;
        private const string Canvas = "LobbyCanvas/";
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private GameObject _managerGo;
        private GameObject _hudGo;
        private GameObject _saveGo;
        private NetworkManager _manager;
        private LobbyHud _hud;
        private LobbyManager _lobbyMgr;
        private DayNightCycle _cycleMgr;
        private EconomyManager _economyMgr;
        private FarmManager _farmMgr;
        private DungeonManager _dungeonMgr;
        private SaveManager _save;
        private MemorySaveStore _store;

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
            if (_saveGo != null) UnityEngine.Object.Destroy(_saveGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            _saveGo = null;
            _hudGo = null;
            _managerGo = null;
            _save = null;
            _hud = null;
            _lobbyMgr = null;
            _cycleMgr = null;
            _economyMgr = null;
            _farmMgr = null;
            _dungeonMgr = null;
            _manager = null;
            yield return null;
            yield return null;
            foreach (SaveManager leftover in UnityEngine.Object.FindObjectsByType<SaveManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (LobbyManager leftover in UnityEngine.Object.FindObjectsByType<LobbyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (FarmManager leftover in UnityEngine.Object.FindObjectsByType<FarmManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonManager leftover in UnityEngine.Object.FindObjectsByType<DungeonManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DayNightCycle leftover in UnityEngine.Object.FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (EconomyManager leftover in UnityEngine.Object.FindObjectsByType<EconomyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (NetworkPlayer leftover in UnityEngine.Object.FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (NetworkManager leftover in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
        }

        private IEnumerator StartHostWithLobby()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject dungeonPrefab = Resources.Load<GameObject>("Network/DungeonManager");
            GameObject lobbyPrefab = Resources.Load<GameObject>("Network/LobbyManager");
            Assert.IsNotNull(playerPrefab);
            Assert.IsNotNull(cyclePrefab);
            Assert.IsNotNull(economyPrefab);
            Assert.IsNotNull(farmPrefab);
            Assert.IsNotNull(dungeonPrefab);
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
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(dungeonPrefab);
            _manager.AddNetworkPrefab(lobbyPrefab);
            _manager.SetSingleton();
            NetworkSession session = _managerGo.AddComponent<NetworkSession>();
            Assert.IsTrue(session.StartHost(TestPort, true));

            GameObject cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
            _spawned.Add(cycleGo);
            _cycleMgr = cycleGo.GetComponent<DayNightCycle>();
            cycleGo.GetComponent<NetworkObject>().Spawn(true);
            GameObject farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _spawned.Add(farmGo);
            _farmMgr = farmGo.GetComponent<FarmManager>();
            farmGo.GetComponent<NetworkObject>().Spawn(true);
            GameObject economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _spawned.Add(economyGo);
            _economyMgr = economyGo.GetComponent<EconomyManager>();
            economyGo.GetComponent<NetworkObject>().Spawn(true);
            GameObject dungeonGo = UnityEngine.Object.Instantiate(dungeonPrefab);
            _spawned.Add(dungeonGo);
            _dungeonMgr = dungeonGo.GetComponent<DungeonManager>();
            dungeonGo.GetComponent<NetworkObject>().Spawn(true);
            GameObject lobbyGo = UnityEngine.Object.Instantiate(lobbyPrefab);
            _spawned.Add(lobbyGo);
            _lobbyMgr = lobbyGo.GetComponent<LobbyManager>();
            _lobbyMgr.ConfigureServer(30f);
            lobbyGo.GetComponent<NetworkObject>().Spawn(true);

            yield return WaitUntil(() => _lobbyMgr.BoundCycle == _cycleMgr && _lobbyMgr.BoundEconomy == _economyMgr && _lobbyMgr.BoundDungeon == _dungeonMgr, 3f);
            yield return null;
        }

        private SaveManager CreateSaveManager(ISaveStore store, float debounce = 0.05f, float poll = 0.05f)
        {
            _saveGo = new GameObject("SaveManager");
            _saveGo.SetActive(false);
            _save = _saveGo.AddComponent<SaveManager>();
            _save.ConfigureServer(store, _manager, debounce, poll);
            _saveGo.SetActive(true);
            return _save;
        }

        private LobbyHud CreateHud()
        {
            _hudGo = new GameObject("LobbyHud");
            _hud = _hudGo.AddComponent<LobbyHud>();
            return _hud;
        }

        /// <summary>
        /// Builds a SaveManager bound to a separate, inactive NetworkManager (simulating a stale
        /// SaveManager left in DontDestroyOnLoad by an earlier scene/session or another host).
        /// </summary>
        private SaveManager CreateOrphanSaveManager(ISaveStore store, bool dontDestroyOnLoad)
        {
            GameObject orphanManagerGo = new GameObject("OrphanNetworkManager");
            orphanManagerGo.SetActive(false);
            NetworkManager orphanManager = orphanManagerGo.AddComponent<NetworkManager>();
            _spawned.Add(orphanManagerGo);

            GameObject orphanSaveGo = new GameObject("OrphanSaveManager");
            orphanSaveGo.SetActive(false);
            SaveManager orphan = orphanSaveGo.AddComponent<SaveManager>();
            orphan.ConfigureServer(store, orphanManager, 0.05f, 0.05f);
            orphanSaveGo.SetActive(true);
            if (dontDestroyOnLoad)
            {
                UnityEngine.Object.DontDestroyOnLoad(orphanSaveGo);
            }

            _spawned.Add(orphanSaveGo);
            return orphan;
        }

        private static string ValidSaveJson(int day, int round, int money, int dueDay, string[] itemIds)
        {
            var dto = new SaveFileDto
            {
                Version = SaveRules.CurrentVersion,
                SavedAtUtc = string.Empty,
                DayNumber = day,
                RoundNumber = round,
                Economy = new SaveEconomyDto { Money = money, Debt = 0, SpecialMoney = 0, Round = 1, DueDay = dueDay, RoundPaid = false, OverdueRounds = 0 },
                Farm = new SaveFarmDto { SeedStock = 0, FertilizerStock = 0, RiceStock = 0, Plots = new SavePlotDto[0] },
                Players = new[]
                {
                    new SavePlayerDto
                    {
                        Slot = 0,
                        ItemIds = new List<string>(itemIds ?? new string[0]),
                        SelectedIndex = (itemIds != null && itemIds.Length > 0) ? 0 : -1,
                        Mana = ItemRules.MaxMana,
                        Stamina = ItemRules.MaxStamina,
                        ManaPotions = 0,
                        BagLevel = 0,
                        Hp = CombatRules.MaxHp,
                        RelicFloors = new List<int>(),
                        Parts = new List<SavePartDto>(),
                    },
                },
            };
            return SaveJson.ToJson(dto);
        }

        [UnityTest]
        public IEnumerator Hud_WithSave_ShowsContinueAndNewGame_Summary_AndHidesStart_ForHostOnly()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            _store.Write(SaveRules.SaveFileName, ValidSaveJson(4, 2, 120, 6, null));
            _store.Write(SaveRules.ProfileFileName, SaveJson.ToJson(new ProfileDto
            {
                Version = 1, RoyalBladeUnlocked = true, HighestDayReached = 5, LastEnding = GameEnding.RoyalBlade, LastEndingHolderNumber = 1, LastEndingUtc = "2026-12-16T00:00:00Z",
            }));
            CreateSaveManager(_store);
            CreateHud();
            Button start = _hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            yield return WaitUntil(() => _hud.BoundLobby == _lobbyMgr && _save.IsHostActive && _save.HasResumableSave && !start.gameObject.activeSelf, 3f);
            yield return null;

            Assert.IsTrue(_hud.IsLobbyPanelVisible);
            Assert.IsFalse(start.gameObject.activeSelf);
            Assert.IsTrue(_hud.IsContinueVisible);
            Assert.IsTrue(_hud.IsNewGameVisible);
            Button cont = _hud.transform.Find(Canvas + "LobbyPanel/ContinueButton").GetComponent<Button>();
            Button newGame = _hud.transform.Find(Canvas + "LobbyPanel/NewGameButton").GetComponent<Button>();
            Assert.IsTrue(cont.gameObject.activeSelf);
            Assert.IsTrue(cont.interactable);
            Assert.IsTrue(newGame.gameObject.activeSelf);
            Assert.IsTrue(newGame.interactable);
            Assert.AreEqual("Continue", _hud.transform.Find(Canvas + "LobbyPanel/ContinueButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("New Game", _hud.transform.Find(Canvas + "LobbyPanel/NewGameButton/Label").GetComponent<Text>().text);
            Assert.AreEqual(_save, _hud.BoundSaveManager);
            Assert.AreEqual("Saved run: Day 4 - Round 2 - Money 120 - Tax due Day 6\nHidden ending unlocked: The Royal Blade", _hud.SaveSummaryText);
        }

        [UnityTest]
        public IEnumerator Hud_ClickContinue_StartsPlaying_AndRestoresState()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            _store.Write(SaveRules.SaveFileName, ValidSaveJson(3, 2, 77, 6, new[] { "water_sprayer" }));
            CreateSaveManager(_store);
            CreateHud();
            Button start = _hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            yield return WaitUntil(() => _hud.BoundLobby == _lobbyMgr && _save.IsHostActive && !start.gameObject.activeSelf, 3f);
            yield return null;

            Button cont = _hud.transform.Find(Canvas + "LobbyPanel/ContinueButton").GetComponent<Button>();
            Assert.IsTrue(cont.gameObject.activeSelf);
            cont.onClick.Invoke();
            yield return WaitUntil(() => _lobbyMgr.Phase == LobbyPhase.Playing, 2f);

            PlayerInventory inventory = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            Assert.IsNotNull(inventory);
            Assert.AreEqual(3, _cycleMgr.DayNumber);
            Assert.AreEqual(2, _lobbyMgr.RoundNumber);
            Assert.AreEqual(77, _economyMgr.Money);
            Assert.AreEqual(1, inventory.ItemCount);
            Assert.AreEqual("water_sprayer", inventory.GetItemId(0));
            Assert.IsFalse(_hud.IsLobbyPanelVisible);
            Assert.IsFalse(_cycleMgr.IsPaused);
        }

        [UnityTest]
        public IEnumerator Hud_ClickNewGame_DeletesSave_StartsFresh()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            _store.Write(SaveRules.SaveFileName, ValidSaveJson(5, 3, 999, 9, new[] { "water_sprayer" }));
            CreateSaveManager(_store);
            CreateHud();
            Button start = _hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            yield return WaitUntil(() => _hud.BoundLobby == _lobbyMgr && _save.IsHostActive && !start.gameObject.activeSelf, 3f);
            yield return null;

            Button newGame = _hud.transform.Find(Canvas + "LobbyPanel/NewGameButton").GetComponent<Button>();
            Assert.IsTrue(newGame.gameObject.activeSelf);
            newGame.onClick.Invoke();
            yield return WaitUntil(() => _lobbyMgr.Phase == LobbyPhase.Playing, 2f);

            PlayerInventory inventory = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            Assert.AreEqual(1, _cycleMgr.DayNumber);
            Assert.AreEqual(1, _lobbyMgr.RoundNumber);
            Assert.AreEqual(EconomyRules.StartingMoney, _economyMgr.Money);
            Assert.IsNotNull(inventory);
            Assert.AreEqual(0, inventory.ItemCount);
            Assert.IsTrue(_store.TryRead(SaveRules.SaveFileName, out string raw));
            Assert.IsTrue(SaveJson.TryFromJson(raw, out SaveFileDto dto));
            Assert.AreEqual(1, dto.DayNumber);
            Assert.AreEqual(EconomyRules.StartingMoney, dto.Economy.Money);
            Assert.AreEqual(0, dto.Players[0].ItemIds.Count);
        }

        [UnityTest]
        public IEnumerator Hud_WithoutSave_OrWithoutSaveManager_ShowsStartOnly()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store);
            CreateHud();
            yield return WaitUntil(() => _hud.BoundLobby == _lobbyMgr && _save.IsHostActive, 2f);
            yield return null;
            yield return null;

            Button start = _hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            Assert.IsTrue(start.gameObject.activeSelf);
            Assert.IsFalse(_hud.IsContinueVisible);
            Assert.IsFalse(_hud.IsNewGameVisible);
            Transform summary = _hud.transform.Find(Canvas + "LobbyPanel/SaveSummaryText");
            Assert.IsNotNull(summary);
            Assert.IsFalse(summary.gameObject.activeSelf);
            Assert.AreEqual(string.Empty, _hud.SaveSummaryText);

            UnityEngine.Object.Destroy(_saveGo);
            _saveGo = null;
            _save = null;
            UnityEngine.Object.Destroy(_hudGo);
            _hudGo = null;
            yield return null;
            CreateHud();
            yield return WaitUntil(() => _hud.BoundLobby == _lobbyMgr, 2f);
            yield return null;

            Assert.IsTrue(_hud.IsLobbyPanelVisible);
            Assert.IsNull(_hud.BoundSaveManager);
            start = _hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            Assert.IsTrue(start.gameObject.activeSelf);
            Assert.IsFalse(_hud.IsContinueVisible);
            Assert.IsFalse(_hud.IsNewGameVisible);
        }

        [UnityTest]
        public IEnumerator Hud_Quit_FlushesDaytimeSaveBeforeLeaving()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store, 10f, 10f);
            CreateHud();
            yield return WaitUntil(() => _hud.BoundLobby == _lobbyMgr && _save.IsHostActive, 2f);

            _hud.RequestStart();
            yield return WaitUntil(() => _lobbyMgr.Phase == LobbyPhase.Playing, 2f);
            Assert.AreEqual(EconomyActionResult.Ok, _economyMgr.ServerAddMoney(30));

            int quitCalled = 0;
            bool activeAtQuit = true;
            NetworkSession session = _managerGo.GetComponent<NetworkSession>();
            _hud.QuitHandler = () =>
            {
                quitCalled++;
                activeAtQuit = session.IsActive;
            };
            _hud.RequestQuit();
            yield return WaitUntil(() => quitCalled == 1, 2f);

            Assert.IsFalse(activeAtQuit, "Quit must leave the netcode session before invoking the quit handler.");
            Assert.IsFalse(session.IsActive);
            Assert.IsTrue(_store.TryRead(SaveRules.SaveFileName, out string raw));
            Assert.IsTrue(SaveJson.TryFromJson(raw, out SaveFileDto dto));
            Assert.AreEqual(EconomyRules.StartingMoney + 30, dto.Economy.Money);
        }

        [UnityTest]
        public IEnumerator Hud_Client_SeesNoSaveButtons_AndPanelLayoutIntact()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            _store.Write(SaveRules.SaveFileName, ValidSaveJson(2, 1, 55, 3, null));
            CreateSaveManager(_store);
            CreateHud();
            Button start = _hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            yield return WaitUntil(() => _hud.BoundLobby == _lobbyMgr && _save.IsHostActive && _save.HasResumableSave && !start.gameObject.activeSelf, 3f);
            yield return null;

            Transform lobbyPanel = _hud.transform.Find(Canvas + "LobbyPanel");
            Assert.IsNotNull(lobbyPanel.Find("StartButton"));
            Assert.IsNotNull(lobbyPanel.Find("SettingsButton"));
            Assert.IsNotNull(lobbyPanel.Find("QuitButton"));
            Assert.IsNotNull(lobbyPanel.Find("ContinueButton"));
            Assert.IsNotNull(lobbyPanel.Find("NewGameButton"));
            Assert.IsNotNull(lobbyPanel.Find("SaveSummaryText"));
            Assert.AreEqual("Player 1 (Host) (You)", _hud.PlayerListText);
            Assert.AreEqual(LobbyRules.FormatLobbyStatus(1, true), _hud.LobbyStatusText);
            Assert.AreEqual("Continue", lobbyPanel.Find("ContinueButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("New Game", lobbyPanel.Find("NewGameButton/Label").GetComponent<Text>().text);
            Assert.IsNotNull(_hud.transform.Find(Canvas + "GameOverPanel/ReturnToLobbyButton"));
            Assert.AreEqual("Continue", LobbyRules.ContinueLabel);
            Assert.AreEqual("New Game", LobbyRules.NewGameLabel);
            Assert.IsTrue(_hud.IsContinueVisible);
        }

        [UnityTest]
        public IEnumerator Hud_IgnoresOrphanSaveManager_InDontDestroyOnLoad_AndBindsActiveHostSave()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            _store.Write(SaveRules.SaveFileName, ValidSaveJson(4, 2, 120, 6, null));

            // Stale SaveManager from another NetworkManager, parked in DontDestroyOnLoad (as NGO does
            // with every loaded NetworkManager in PlayMode sessions). Its store has a different save.
            MemorySaveStore orphanStore = new MemorySaveStore();
            orphanStore.Write(SaveRules.SaveFileName, ValidSaveJson(9, 5, 999, 12, null));
            SaveManager orphan = CreateOrphanSaveManager(orphanStore, true);
            Assert.IsNotNull(orphan);
            Assert.IsFalse(orphan.IsHostActive);

            CreateSaveManager(_store);
            CreateHud();
            Button start = _hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            yield return WaitUntil(() => _hud.BoundLobby == _lobbyMgr && _save.IsHostActive && !start.gameObject.activeSelf, 3f);
            yield return null;
            yield return null;

            Assert.AreSame(_save, _hud.BoundSaveManager,
                "LobbyHud must bind the SaveManager of the live NetworkManager, not a stale DontDestroyOnLoad orphan.");
            Assert.AreNotSame(orphan, _hud.BoundSaveManager);
            Assert.IsFalse(start.gameObject.activeSelf);
            Assert.IsTrue(_hud.IsContinueVisible);
            Assert.IsTrue(_hud.IsNewGameVisible);
            Assert.AreEqual("Saved run: Day 4 - Round 2 - Money 120 - Tax due Day 6", _hud.SaveSummaryText);
        }

        [UnityTest]
        public IEnumerator Hud_WithoutSaveManagerOnActiveManager_DoesNotBindOrphan_AndRebindsWhenOneAppears()
        {
            yield return StartHostWithLobby();

            MemorySaveStore orphanStore = new MemorySaveStore();
            orphanStore.Write(SaveRules.SaveFileName, ValidSaveJson(9, 5, 999, 12, null));
            SaveManager orphan = CreateOrphanSaveManager(orphanStore, true);

            CreateHud();
            yield return WaitUntil(() => _hud.BoundLobby == _lobbyMgr, 2f);
            yield return null;
            yield return null;

            Button start = _hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            Assert.IsNull(_hud.BoundSaveManager, "An orphan SaveManager (other NetworkManager / DontDestroyOnLoad) must never be bound.");
            Assert.IsTrue(start.gameObject.activeSelf);
            Assert.IsFalse(_hud.IsContinueVisible);
            Assert.IsFalse(_hud.IsNewGameVisible);

            // A SaveManager bound to the live NetworkManager shows up later -> HUD binds it.
            _store = new MemorySaveStore();
            _store.Write(SaveRules.SaveFileName, ValidSaveJson(3, 1, 55, 5, null));
            CreateSaveManager(_store);
            yield return WaitUntil(() => _hud.BoundSaveManager == _save && _save.IsHostActive && !start.gameObject.activeSelf, 3f);
            yield return null;
            Assert.AreSame(_save, _hud.BoundSaveManager);
            Assert.AreNotSame(orphan, _hud.BoundSaveManager);
            Assert.IsTrue(_hud.IsContinueVisible);
            Assert.IsFalse(start.gameObject.activeSelf);

            // Disabling the active SaveManager drops the binding instead of falling back to the orphan.
            _saveGo.SetActive(false);
            yield return WaitUntil(() => _hud.BoundSaveManager == null && start.gameObject.activeSelf, 2f);
            Assert.IsNull(_hud.BoundSaveManager);
            Assert.IsFalse(_hud.IsContinueVisible);
            Assert.IsFalse(_hud.IsNewGameVisible);

            // Re-enabling it (or a replacement bound to the same live manager) rebinds cleanly.
            _saveGo.SetActive(true);
            yield return WaitUntil(() => _hud.BoundSaveManager == _save && _hud.IsContinueVisible && !start.gameObject.activeSelf, 3f);
            Assert.AreSame(_save, _hud.BoundSaveManager);
            Assert.IsFalse(start.gameObject.activeSelf);
            Assert.IsTrue(_hud.IsContinueVisible);
        }
    }
}
