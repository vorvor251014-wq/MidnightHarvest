using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class SaveManagerHostTests
    {
        private const ushort TestPort = 47961;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private GameObject _economyGo;
        private GameObject _farmGo;
        private GameObject _dungeonGo;
        private GameObject _lobbyGo;
        private GameObject _floorGo;
        private GameObject _saveGo;
        private NetworkManager _manager;
        private DayNightCycle _cycle;
        private EconomyManager _economy;
        private FarmManager _farm;
        private DungeonManager _dungeon;
        private LobbyManager _lobby;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private PlayerCombat _combat;
        private DungeonAgent _agent;
        private SaveManager _save;
        private MemorySaveStore _store;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private IEnumerator StartHostWithLobby(int startingMoney = EconomyRules.StartingMoney)
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject dungeonPrefab = Resources.Load<GameObject>("Network/DungeonManager");
            GameObject lobbyPrefab = Resources.Load<GameObject>("Network/LobbyManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(cyclePrefab, "Missing Resources/Network/DayNightCycle.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(dungeonPrefab, "Missing Resources/Network/DungeonManager.prefab");
            Assert.IsNotNull(lobbyPrefab, "Missing Resources/Network/LobbyManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(2000f, 0.5f, 2000f);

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

            _cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
            _cycle = _cycleGo.GetComponent<DayNightCycle>();
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _dungeonGo = UnityEngine.Object.Instantiate(dungeonPrefab);
            _dungeon = _dungeonGo.GetComponent<DungeonManager>();
            _dungeonGo.GetComponent<NetworkObject>().Spawn(true);

            _lobbyGo = UnityEngine.Object.Instantiate(lobbyPrefab);
            _lobby = _lobbyGo.GetComponent<LobbyManager>();
            _lobby.ConfigureServer(30f);
            _lobbyGo.GetComponent<NetworkObject>().Spawn(true);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _inventory == null || _agent == null || _combat == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _inventory = _player.GetComponent<PlayerInventory>();
                    _agent = _player.GetComponent<DungeonAgent>();
                    _combat = _player.GetComponent<PlayerCombat>();
                }

                if (_player == null || _inventory == null || _agent == null || _combat == null) yield return null;
            }

            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_inventory);
            Assert.IsNotNull(_agent);
            Assert.IsNotNull(_combat);
            yield return WaitUntil(() => _inventory.IsSpawned
                && _lobby.BoundCycle == _cycle
                && _lobby.BoundEconomy == _economy
                && _lobby.BoundDungeon == _dungeon
                && _economy.BoundFarm == _farm
                && _economy.BoundCycle == _cycle, 3f);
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

        private void StartRound()
        {
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
        }

        private bool ReadSave(out SaveFileDto dto)
        {
            dto = null;
            if (_store == null || !_store.TryRead(SaveRules.SaveFileName, out string raw) || !SaveJson.TryFromJson(raw, out SaveFileDto parsed))
            {
                return false;
            }

            dto = parsed;
            return true;
        }

        private bool ReadProfile(out ProfileDto profile)
        {
            profile = null;
            if (_store == null || !_store.TryRead(SaveRules.ProfileFileName, out string raw) || !SaveJson.TryFromJson(raw, out ProfileDto parsed))
            {
                return false;
            }

            profile = parsed;
            return true;
        }

        private static string ValidSaveJson(int day, int round, int money, int dueDay, string[] itemIds, int selectedIndex = 0)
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
                        SelectedIndex = selectedIndex,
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

        private void CleanupHost()
        {
            if (_saveGo != null) UnityEngine.Object.Destroy(_saveGo);
            if (_lobbyGo != null) UnityEngine.Object.Destroy(_lobbyGo);
            if (_dungeonGo != null) UnityEngine.Object.Destroy(_dungeonGo);
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            _saveGo = null;
            _lobbyGo = null;
            _dungeonGo = null;
            _economyGo = null;
            _farmGo = null;
            _cycleGo = null;
            _managerGo = null;
            _floorGo = null;
            _save = null;
            _lobby = null;
            _dungeon = null;
            _economy = null;
            _farm = null;
            _cycle = null;
            _manager = null;
            _player = null;
            _inventory = null;
            _combat = null;
            _agent = null;
        }

        private IEnumerator StopHost()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            CleanupHost();
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            CleanupHost();
            yield return null;
            yield return null;
            foreach (SaveManager leftover in UnityEngine.Object.FindObjectsByType<SaveManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (LobbyManager leftover in UnityEngine.Object.FindObjectsByType<LobbyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonManager leftover in UnityEngine.Object.FindObjectsByType<DungeonManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonAgent leftover in UnityEngine.Object.FindObjectsByType<DungeonAgent>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (PlayerCombat leftover in UnityEngine.Object.FindObjectsByType<PlayerCombat>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (EconomyManager leftover in UnityEngine.Object.FindObjectsByType<EconomyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (FarmManager leftover in UnityEngine.Object.FindObjectsByType<FarmManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DayNightCycle leftover in UnityEngine.Object.FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
        }

        [UnityTest]
        public IEnumerator Host_StartRound_SavesDay1Snapshot()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);

            StartRound();

            Assert.IsTrue(_save.IsRunActive);
            Assert.IsTrue(_store.Exists(SaveRules.SaveFileName));
            Assert.IsTrue(ReadSave(out SaveFileDto dto));
            Assert.AreEqual(SaveRules.CurrentVersion, dto.Version);
            Assert.IsFalse(string.IsNullOrEmpty(dto.SavedAtUtc));
            Assert.AreEqual(1, dto.DayNumber);
            Assert.AreEqual(1, dto.RoundNumber);
            Assert.AreEqual(EconomyRules.StartingMoney, dto.Economy.Money);
            Assert.AreEqual(EconomyRules.InitialRound, dto.Economy.Round);
            Assert.AreEqual(EconomyRules.InitialDueDay, dto.Economy.DueDay);
            Assert.AreEqual(FarmRules.DefaultPlotCount, dto.Farm.Plots.Length);
            Assert.AreEqual(1, dto.Players.Length);
            Assert.AreEqual(0, dto.Players[0].Slot);
            Assert.AreEqual(0, dto.Players[0].ItemIds.Count);
            Assert.AreEqual(ItemRules.MaxMana, dto.Players[0].Mana, 0.01f);
            Assert.AreEqual(ItemRules.MaxStamina, dto.Players[0].Stamina, 0.01f);
            Assert.AreEqual(CombatRules.MaxHp, dto.Players[0].Hp, 0.01f);
            Assert.IsTrue(ReadProfile(out ProfileDto profile));
            Assert.GreaterOrEqual(profile.HighestDayReached, 1);
            Assert.IsFalse(_save.HasResumableSave, "No Continue while Playing.");
            Assert.IsFalse(_save.ServerContinue());
        }

        [UnityTest]
        public IEnumerator Host_Autosave_DebouncedPoll_WritesAfterMutationWithoutExplicitSave()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store, 0.05f, 0.05f);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            StartRound();

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(10));
            yield return WaitUntil(() =>
            {
                if (!_store.TryRead(SaveRules.SaveFileName, out string raw) || !SaveJson.TryFromJson(raw, out SaveFileDto d))
                {
                    return false;
                }

                return d.Economy.Money == 50;
            }, 2f);
            Assert.IsTrue(_save.ServerSaveNow());
        }

        [UnityTest]
        public IEnumerator Host_Continue_RestoresEconomyFarmDayAndRound()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            StartRound();
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(60));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerBuySeeds());
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerApplyAction(0, FarmAction.Sow, actor));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerApplyAction(0, FarmAction.Water, actor));
            Assert.IsTrue(_farm.ServerAddFertilizer(3));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(45));
            Assert.IsTrue(_cycle.ServerRestoreDay(4));
            Assert.IsTrue(_economy.ServerSetInDungeon(true));
            Assert.IsTrue(_save.ServerSaveNow());

            Assert.IsTrue(ReadSave(out SaveFileDto saved));
            Assert.AreEqual(80, saved.Economy.Money);
            Assert.AreEqual(45, saved.Economy.SpecialMoney);
            Assert.AreEqual(4, saved.DayNumber);
            Assert.AreEqual(FarmPlotStage.Watered, saved.Farm.Plots[0].Stage);
            int savedSeeds = saved.Farm.SeedStock;
            int savedFertilizer = saved.Farm.FertilizerStock;
            yield return StopHost();

            yield return StartHostWithLobby();
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            yield return WaitUntil(() => _save.HasResumableSave, 1f);
            Assert.AreEqual(4, _save.ResumableSave.DayNumber);
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
            Assert.IsTrue(_cycle.IsPaused);

            Assert.IsTrue(_save.ServerContinue());
            Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
            Assert.AreEqual(1, _lobby.RoundNumber);
            Assert.AreEqual(4, _cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.IsFalse(_cycle.IsPaused);
            Assert.AreEqual(_cycle.DayDurationSeconds, _cycle.PhaseRemainingSeconds, 0.05f);
            Assert.AreEqual(80, _economy.Money);
            Assert.AreEqual(45, _economy.SpecialMoney);
            Assert.AreEqual(EconomyRules.InitialDueDay, _economy.DueDay);
            Assert.IsFalse(_economy.InDungeon);
            Assert.IsFalse(_economy.IsGameOver);
            Assert.IsFalse(_dungeon.IsActive);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);
            Assert.AreEqual(savedSeeds, _farm.SeedStock);
            Assert.AreEqual(savedFertilizer, _farm.FertilizerStock);
            Assert.IsTrue(_save.IsRunActive);
            Assert.IsFalse(_save.HasResumableSave);
        }

        [UnityTest]
        public IEnumerator Host_Continue_RestoresPlayerInventoryAndHp_ById()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            StartRound();
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(200));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring"));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCycleSelection());
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 4));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.StormFeather, 1));
            _inventory.ServerDrainMana(30f);
            Assert.IsTrue(_inventory.ServerApplyJump());
            Assert.IsTrue(_combat.ServerRevive(80f));
            Assert.IsTrue(_save.ServerSaveNow());

            Assert.IsTrue(ReadSave(out SaveFileDto saved));
            SavePlayerDto savedPlayer = saved.Players[0];
            Assert.AreEqual(2, savedPlayer.ItemIds.Count);
            Assert.AreEqual(80f, savedPlayer.Hp, 0.001f);
            Assert.AreEqual(2, savedPlayer.ManaPotions);
            Assert.AreEqual(1, savedPlayer.BagLevel);
            yield return StopHost();

            yield return StartHostWithLobby();
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            yield return WaitUntil(() => _save.HasResumableSave, 1f);
            Assert.IsTrue(_save.ServerContinue());

            Assert.AreEqual(2, _inventory.ItemCount);
            Assert.AreEqual(savedPlayer.ItemIds[0], _inventory.GetItemId(0));
            Assert.AreEqual(savedPlayer.ItemIds[1], _inventory.GetItemId(1));
            Assert.AreEqual("water_sprayer", _inventory.GetItemId(0));
            Assert.AreEqual("mana_root_ring", _inventory.GetItemId(1));
            Assert.AreEqual(savedPlayer.SelectedIndex, _inventory.SelectedIndex);
            Assert.AreEqual(savedPlayer.Mana, _inventory.Mana, 1f);
            Assert.AreEqual(savedPlayer.Stamina, _inventory.Stamina, 1f);
            Assert.AreEqual(2, _inventory.ManaPotions);
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.AreEqual(4, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.StormFeather));
            Assert.AreEqual(80f, _combat.Hp, 0.001f);
        }

        [UnityTest]
        public IEnumerator Host_Continue_Rejects_NoSave_FutureVersion_AndNotInLobby()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            Assert.IsFalse(_save.HasResumableSave);
            Assert.IsNull(_save.ResumableSave);
            Assert.IsFalse(_save.ServerContinue());

            UnityEngine.Object.Destroy(_saveGo);
            _saveGo = null;
            _save = null;
            yield return null;
            _store.Write(SaveRules.SaveFileName, "{\"Version\":99}");
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            Assert.IsFalse(_save.HasResumableSave);
            Assert.IsTrue(_store.Exists(SaveRules.CorruptFileName));
            Assert.IsFalse(_store.Exists(SaveRules.SaveFileName));
            Assert.IsTrue(_store.TryRead(SaveRules.CorruptFileName, out string corrupt));
            Assert.AreEqual("{\"Version\":99}", corrupt);
            Assert.IsFalse(_save.ServerContinue());
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);

            _store.Write(SaveRules.SaveFileName, ValidSaveJson(3, 2, 77, 6, null));
            Assert.IsTrue(_save.HasResumableSave);
            StartRound();
            Assert.IsFalse(_save.ServerContinue(), "Continue is only allowed in the Lobby phase.");

            var idleGo = new GameObject("UnspawnedSave");
            idleGo.SetActive(false);
            SaveManager idle = idleGo.AddComponent<SaveManager>();
            Assert.IsFalse(idle.IsHostActive);
            Assert.IsFalse(idle.ServerContinue());
            Assert.IsFalse(idle.HasResumableSave);
            UnityEngine.Object.Destroy(idleGo);
        }

        [UnityTest]
        public IEnumerator Host_Wipe_DeletesSave_AndKeepsProfile()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            StartRound();
            Assert.IsTrue(_save.ServerSaveNow());
            _store.Write(SaveRules.ProfileFileName, SaveJson.ToJson(new ProfileDto
            {
                Version = 1, RoyalBladeUnlocked = true, HighestDayReached = 3, LastEnding = GameEnding.RoyalBlade, LastEndingHolderNumber = 1,
            }));

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerTriggerWipe());

            Assert.IsFalse(_store.Exists(SaveRules.SaveFileName));
            Assert.IsFalse(_save.HasResumableSave);
            Assert.IsFalse(_save.IsRunActive);
            Assert.IsFalse(_save.ServerContinue());
            Assert.IsTrue(ReadProfile(out ProfileDto profile));
            Assert.IsTrue(profile.RoyalBladeUnlocked, "Profile survives a wipe.");
            yield return WaitUntil(() => _lobby.Phase == LobbyPhase.GameOver, 2f);
        }

        [UnityTest]
        public IEnumerator Host_TaxGameOver_DeletesSave()
        {
            yield return StartHostWithLobby(0);
            _store = new MemorySaveStore();
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            StartRound();
            Assert.IsTrue(_save.ServerSaveNow());

            for (int guard = 0; guard < 6 && !_economy.IsGameOver; guard++)
            {
                _economy.ServerAdvanceDay(_economy.DueDay + 1);
            }

            Assert.IsTrue(_economy.IsGameOver);
            Assert.IsFalse(_store.Exists(SaveRules.SaveFileName));
            Assert.IsFalse(_save.HasResumableSave);
            Assert.IsFalse(_save.IsRunActive);
            yield return WaitUntil(() => _lobby.Phase == LobbyPhase.GameOver, 2f);
        }

        [UnityTest]
        public IEnumerator Host_Ending_RecordsProfile_AndDeletesRunSave()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            StartRound();
            _cycle.ServerConfigureDayDuration(0.35f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _dungeon.IsActive, 4f);
            ulong host = _manager.LocalClientId;
            Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            }

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerClaimRoyalBlade(host));
            yield return WaitUntil(() => _lobby.Phase == LobbyPhase.Ending, 2f);

            Assert.IsFalse(_store.Exists(SaveRules.SaveFileName));
            Assert.IsFalse(_save.IsRunActive);
            Assert.IsFalse(_save.HasResumableSave);
            Assert.IsTrue(ReadProfile(out ProfileDto profile));
            Assert.IsTrue(profile.RoyalBladeUnlocked);
            Assert.AreEqual(GameEnding.RoyalBlade, profile.LastEnding);
            Assert.AreEqual(1, profile.LastEndingHolderNumber);
            Assert.IsFalse(string.IsNullOrEmpty(profile.LastEndingUtc));
            Assert.GreaterOrEqual(profile.HighestDayReached, 1);
            Assert.IsTrue(_save.Profile.RoyalBladeUnlocked);

            Assert.IsTrue(_lobby.ServerReturnToLobby());
            yield return null;
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
            Assert.IsFalse(_save.HasResumableSave, "No Continue after the ending.");
        }

        [UnityTest]
        public IEnumerator Host_NewGame_DeletesOldSave_AndStartsFresh()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            _store.Write(SaveRules.SaveFileName, ValidSaveJson(5, 3, 999, 9, new[] { "water_sprayer" }));
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            yield return WaitUntil(() => _save.HasResumableSave, 1f);

            Assert.IsTrue(_save.ServerNewGame());

            Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(1, _lobby.RoundNumber);
            Assert.AreEqual(EconomyRules.StartingMoney, _economy.Money);
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.IsTrue(ReadSave(out SaveFileDto dto));
            Assert.AreEqual(1, dto.DayNumber);
            Assert.AreEqual(EconomyRules.StartingMoney, dto.Economy.Money);
            Assert.AreEqual(0, dto.Players[0].ItemIds.Count);
            Assert.IsTrue(_save.IsRunActive);
            Assert.IsFalse(_save.HasResumableSave);
        }

        [UnityTest]
        public IEnumerator Host_NightStart_WritesEndOfDayCheckpoint_NightFlushRefused_NextMorningAutosaves()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store, 0.05f, 0.05f);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            StartRound();
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(25));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerBuySeeds());
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerApplyAction(0, FarmAction.Sow, actor));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerApplyAction(0, FarmAction.Water, actor));
            _cycle.ServerConfigureDayDuration(0.35f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _dungeon.IsActive, 4f);

            Assert.IsTrue(_store.TryRead(SaveRules.SaveFileName, out string before));
            Assert.IsTrue(SaveJson.TryFromJson(before, out SaveFileDto nightDto));
            Assert.AreEqual(1, nightDto.DayNumber);
            Assert.AreEqual(45, nightDto.Economy.Money);
            Assert.AreEqual(0, nightDto.Economy.SpecialMoney);
            Assert.AreEqual(FarmPlotStage.Watered, nightDto.Farm.Plots[0].Stage);

            _economy.ServerAddSpecialMoney(77);
            _inventory.ServerAddRelic(3);
            Assert.IsFalse(_save.FlushBeforeQuit());
            Assert.IsTrue(_store.TryRead(SaveRules.SaveFileName, out string afterNightFlush));
            Assert.AreEqual(before, afterNightFlush);

            yield return new WaitForSeconds(0.25f);
            Assert.IsTrue(_store.TryRead(SaveRules.SaveFileName, out string stillNight));
            Assert.AreEqual(before, stillNight, "Autosave must stay off during Night.");

            Assert.IsTrue(_cycle.ServerEndNight());
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Day, 2f);
            yield return WaitUntil(() =>
            {
                if (!_store.TryRead(SaveRules.SaveFileName, out string r) || !SaveJson.TryFromJson(r, out SaveFileDto d))
                {
                    return false;
                }

                return d.DayNumber == 2;
            }, 3f);

            Assert.IsTrue(ReadSave(out SaveFileDto morning));
            Assert.AreEqual(2, morning.DayNumber);
            Assert.AreEqual(77, morning.Economy.SpecialMoney);
            Assert.AreEqual(45, morning.Economy.Money);
            Assert.AreEqual(FarmPlotStage.Grown, morning.Farm.Plots[0].Stage);
        }

        [UnityTest]
        public IEnumerator Host_CorruptOrFutureVersionSave_Quarantined_NoResumableSave()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            _store.Write(SaveRules.SaveFileName, "{ broken json");
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);

            Assert.IsFalse(_save.HasResumableSave);
            Assert.IsTrue(_store.Exists(SaveRules.CorruptFileName));
            Assert.IsFalse(_store.Exists(SaveRules.SaveFileName));
            Assert.IsTrue(_store.TryRead(SaveRules.CorruptFileName, out string corrupt));
            Assert.AreEqual("{ broken json", corrupt);
            Assert.IsFalse(_save.ServerContinue());
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);

            UnityEngine.Object.Destroy(_saveGo);
            _saveGo = null;
            _save = null;
            yield return null;
            _store.Write(SaveRules.SaveFileName, "{\"Version\":99}");
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            Assert.IsFalse(_save.HasResumableSave);
            Assert.IsTrue(_store.Exists(SaveRules.CorruptFileName));
            Assert.IsFalse(_store.Exists(SaveRules.SaveFileName));
            Assert.IsTrue(_store.TryRead(SaveRules.CorruptFileName, out string corrupt2));
            Assert.AreEqual("{\"Version\":99}", corrupt2);
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
        }

        [UnityTest]
        public IEnumerator Host_Continue_WithUnknownItemId_SkipsItem()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            _store.Write(SaveRules.SaveFileName, ValidSaveJson(3, 1, 50, 3, new[] { "ghost_item", "water_sprayer", "mana_root_ring" }, 2));
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            yield return WaitUntil(() => _save.HasResumableSave, 1f);

            Assert.AreEqual(2, _save.ResumableSave.Players[0].ItemIds.Count);
            CollectionAssert.AreEqual(new[] { "water_sprayer", "mana_root_ring" }, _save.ResumableSave.Players[0].ItemIds);
            Assert.AreEqual(1, _save.ResumableSave.Players[0].SelectedIndex);

            Assert.IsTrue(_save.ServerContinue());
            Assert.AreEqual(2, _inventory.ItemCount);
            Assert.AreEqual("water_sprayer", _inventory.GetItemId(0));
            Assert.AreEqual("mana_root_ring", _inventory.GetItemId(1));
            Assert.AreEqual(1, _inventory.SelectedIndex);
            Assert.AreEqual(FarmRules.DefaultPlotCount, _farm.PlotCount);
            for (int i = 0; i < _farm.PlotCount; i++)
            {
                Assert.AreEqual(FarmPlotStage.Empty, _farm.GetPlot(i).Stage);
            }
        }

        [UnityTest]
        public IEnumerator SavedRecordApply_AndSlotMapping_RestoresSlotData()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            StartRound();
            var record = new SavePlayerDto
            {
                Slot = 1,
                ItemIds = new List<string> { "storm_staff" },
                SelectedIndex = 0,
                Mana = 33f,
                Stamina = 44f,
                ManaPotions = 3,
                BagLevel = 2,
                Hp = 55f,
                Parts = new List<SavePartDto> { new SavePartDto { Kind = MonsterPartKind.StormFeather, Count = 2 } },
            };

            Assert.IsTrue(SaveManager.ApplySavedRecord(_inventory, _combat, record));
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual("storm_staff", _inventory.GetItemId(0));
            Assert.AreEqual(33f, _inventory.Mana, 0.001f);
            Assert.AreEqual(44f, _inventory.Stamina, 0.001f);
            Assert.AreEqual(3, _inventory.ManaPotions);
            Assert.AreEqual(2, _inventory.BagLevel);
            Assert.AreEqual(2, _inventory.CountOfPart(MonsterPartKind.StormFeather));
            Assert.AreEqual(55f, _combat.Hp, 0.001f);
            Assert.IsFalse(SaveManager.ApplySavedRecord(null, _combat, record));
            Assert.IsFalse(SaveManager.ApplySavedRecord(_inventory, _combat, null));

            var sorted = new List<ulong> { 0UL, 4UL, 9UL };
            Assert.AreEqual(0, SaveRules.ResolveSlotForClient(sorted, 0UL));
            Assert.AreEqual(2, SaveRules.ResolveSlotForClient(sorted, 9UL));
            Assert.IsNull(SaveRules.FindPlayerRecord(new[] { record }, 0));
            Assert.AreEqual(1, SaveRules.FindPlayerRecord(new[] { record }, 1).Slot);
        }

        [UnityTest]
        public IEnumerator Host_QuitFlush_SavesDaytimeMutation_Immediately()
        {
            yield return StartHostWithLobby();
            _store = new MemorySaveStore();
            CreateSaveManager(_store, 10f, 10f);
            yield return WaitUntil(() => _save.IsHostActive, 3f);
            StartRound();

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(30));
            Assert.IsTrue(_save.FlushBeforeQuit());
            Assert.IsTrue(ReadSave(out SaveFileDto dto));
            Assert.AreEqual(70, dto.Economy.Money);
        }
    }
}

