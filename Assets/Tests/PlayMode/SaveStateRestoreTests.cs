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
    public class SaveStateRestoreTests
    {
        private const ushort TestPort = 47960;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private GameObject _economyGo;
        private GameObject _farmGo;
        private GameObject _dungeonGo;
        private GameObject _lobbyGo;
        private GameObject _floorGo;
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

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_lobbyGo != null) UnityEngine.Object.Destroy(_lobbyGo);
            if (_dungeonGo != null) UnityEngine.Object.Destroy(_dungeonGo);
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (LobbyManager leftover in UnityEngine.Object.FindObjectsByType<LobbyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonManager leftover in UnityEngine.Object.FindObjectsByType<DungeonManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonAgent leftover in UnityEngine.Object.FindObjectsByType<DungeonAgent>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (PlayerCombat leftover in UnityEngine.Object.FindObjectsByType<PlayerCombat>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (EconomyManager leftover in UnityEngine.Object.FindObjectsByType<EconomyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (FarmManager leftover in UnityEngine.Object.FindObjectsByType<FarmManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DayNightCycle leftover in UnityEngine.Object.FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            _manager = null;
            _cycle = null;
            _economy = null;
            _farm = null;
            _dungeon = null;
            _lobby = null;
            _player = null;
            _inventory = null;
            _combat = null;
            _agent = null;
            _lobbyGo = null;
            _dungeonGo = null;
            _economyGo = null;
            _farmGo = null;
            _cycleGo = null;
            _managerGo = null;
            _floorGo = null;
        }

        [Test]
        public void DayNightClock_RestoreDay_SetsDayPhaseFullDuration_AndClampsDay()
        {
            var clock = new DayNightClock(210f);
            clock.Tick(50f);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);
            Assert.AreEqual(160f, clock.PhaseRemainingSeconds, 0.001f);

            clock.RestoreDay(5);
            Assert.AreEqual(5, clock.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);
            Assert.AreEqual(210f, clock.PhaseRemainingSeconds, 0.001f);

            clock.RestoreDay(-2);
            Assert.AreEqual(1, clock.DayNumber);
            Assert.AreEqual(210f, clock.PhaseRemainingSeconds, 0.001f);
        }

        [UnityTest]
        public IEnumerator Cycle_ServerRestoreDay_BumpsEpoch_RaisesStateResetOnly_AndReplicates()
        {
            yield return StartHostWithLobby();
            Assert.IsTrue(_cycle.ServerConfigureDayDuration(1f));
            int resets = 0;
            int phaseChanges = 0;
            _cycle.StateReset += () => resets++;
            _cycle.PhaseChanged += _ => phaseChanges++;
            int epochBefore = _cycle.ResetEpoch;

            Assert.IsTrue(_cycle.ServerRestoreDay(4));
            Assert.AreEqual(4, _cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(1f, _cycle.PhaseRemainingSeconds, 0.05f);
            Assert.AreEqual(epochBefore + 1, _cycle.ResetEpoch);
            Assert.AreEqual(1, resets);
            Assert.AreEqual(0, phaseChanges, "Restore must never raise PhaseChanged.");

            var loose = new GameObject("UnspawnedCycle");
            DayNightCycle unspawned = loose.AddComponent<DayNightCycle>();
            Assert.IsFalse(unspawned.ServerRestoreDay(3));
            UnityEngine.Object.Destroy(loose);

            // Enter Playing so the clock runs, force a Night, then restore: still silent and back to Day.
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerResumeRun(1));
            Assert.IsTrue(_cycle.ServerConfigureDayDuration(0.1f));
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            Assert.IsTrue(_dungeon.ServerEndRun());
            int phaseChangesBeforeRestore = phaseChanges;
            Assert.IsTrue(_cycle.ServerRestoreDay(6));
            Assert.AreEqual(6, _cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(0.1f, _cycle.PhaseRemainingSeconds, 0.05f);
            Assert.AreEqual(2, resets);
            Assert.AreEqual(phaseChangesBeforeRestore, phaseChanges, "Restore must not raise PhaseChanged even from Night.");
            Assert.IsTrue(_cycle.ResetEpoch >= epochBefore + 2);
        }

        [UnityTest]
        public IEnumerator Economy_CaptureAndRestore_RoundTrip_AndRejectGuards()
        {
            yield return StartHostWithLobby();
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(100));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(30));
            Assert.IsTrue(_economy.ServerSetInDungeon(true));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendSpecialMoney(5));
            Assert.IsTrue(_economy.ServerSetInDungeon(false));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(_economy.DueDay + 1));

            SaveEconomyDto captured = _economy.CaptureSave();
            Assert.AreEqual(_economy.Money, captured.Money);
            Assert.AreEqual(_economy.Debt, captured.Debt);
            Assert.AreEqual(_economy.SpecialMoney, captured.SpecialMoney);
            Assert.AreEqual(_economy.Round, captured.Round);
            Assert.AreEqual(_economy.DueDay, captured.DueDay);
            Assert.AreEqual(_economy.RoundPaid, captured.RoundPaid);
            Assert.AreEqual(_economy.OverdueRounds, captured.OverdueRounds);
            Assert.IsTrue(captured.Round >= 2, "Settle advanced the round.");
            Assert.AreEqual(25, captured.SpecialMoney);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(5));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(5));
            Assert.IsTrue(_economy.ServerSetInDungeon(true));

            Assert.IsTrue(_economy.ServerRestoreState(captured));
            Assert.AreEqual(captured.Money, _economy.Money);
            Assert.AreEqual(captured.Debt, _economy.Debt);
            Assert.AreEqual(captured.SpecialMoney, _economy.SpecialMoney);
            Assert.AreEqual(captured.Round, _economy.Round);
            Assert.AreEqual(captured.DueDay, _economy.DueDay);
            Assert.AreEqual(captured.RoundPaid, _economy.RoundPaid);
            Assert.AreEqual(captured.OverdueRounds, _economy.OverdueRounds);
            Assert.IsFalse(_economy.InDungeon);
            Assert.IsFalse(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.None, _economy.GameOverReason);

            Assert.IsFalse(_economy.ServerRestoreState(null));
            var loose = new GameObject("UnspawnedEconomy");
            EconomyManager unspawned = loose.AddComponent<EconomyManager>();
            Assert.IsFalse(unspawned.ServerRestoreState(captured));
            UnityEngine.Object.Destroy(loose);
        }

        [UnityTest]
        public IEnumerator Farm_CaptureAndRestore_RoundTrip_PlotsStocks_AndClampsPlotCount()
        {
            yield return StartHostWithLobby();
            ulong actor = _manager.LocalClientId;
            Assert.IsTrue(_farm.ServerAddSeeds(2));
            Assert.IsTrue(_farm.ServerAddFertilizer(1));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerApplyAction(0, FarmAction.Sow, actor));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerApplyAction(0, FarmAction.Water, actor));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerApplyAction(1, FarmAction.Sow, actor));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerApplyAction(1, FarmAction.Water, actor));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerApplyAction(1, FarmAction.Fertilize, actor));

            SaveFarmDto captured = _farm.CaptureSave();
            Assert.AreEqual(FarmRules.DefaultPlotCount, captured.Plots.Length);
            Assert.AreEqual(FarmPlotStage.Watered, captured.Plots[0].Stage);
            Assert.IsFalse(captured.Plots[0].Fertilized);
            Assert.AreEqual(FarmPlotStage.Grown, captured.Plots[1].Stage);
            Assert.IsTrue(captured.Plots[1].Fertilized);
            Assert.AreEqual(_farm.SeedStock, captured.SeedStock);
            Assert.AreEqual(_farm.FertilizerStock, captured.FertilizerStock);
            Assert.AreEqual(_farm.RiceStock, captured.RiceStock);

            Assert.IsTrue(_farm.ServerResetFarm());
            Assert.AreEqual(FarmPlotStage.Empty, _farm.GetPlot(0).Stage);

            Assert.IsTrue(_farm.ServerRestoreState(captured));
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);
            Assert.AreEqual(FarmPlotStage.Grown, _farm.GetPlot(1).Stage);
            Assert.IsTrue(_farm.GetPlot(1).Fertilized);
            Assert.AreEqual(captured.SeedStock, _farm.SeedStock);
            Assert.AreEqual(captured.FertilizerStock, _farm.FertilizerStock);
            Assert.AreEqual(captured.RiceStock, _farm.RiceStock);
            Assert.IsFalse(_farm.IsSeized);

            var oversized = new SaveFarmDto
            {
                SeedStock = -3,
                FertilizerStock = -1,
                RiceStock = -2,
                Plots = new SavePlotDto[99],
            };
            for (int i = 0; i < oversized.Plots.Length; i++)
            {
                oversized.Plots[i] = new SavePlotDto { Stage = (FarmPlotStage)200, Fertilized = true };
            }

            Assert.IsTrue(_farm.ServerRestoreState(oversized));
            Assert.AreEqual(FarmRules.DefaultPlotCount, _farm.PlotCount);
            Assert.AreEqual(FarmPlotStage.Empty, _farm.GetPlot(0).Stage);
            Assert.AreEqual(0, _farm.SeedStock + _farm.FertilizerStock + _farm.RiceStock);
            Assert.IsFalse(_farm.ServerRestoreState(null));

            var loose = new GameObject("UnspawnedFarm");
            Assert.IsFalse(loose.AddComponent<FarmManager>().ServerRestoreState(captured));
            UnityEngine.Object.Destroy(loose);
        }

        [UnityTest]
        public IEnumerator Inventory_CaptureAndRestore_RoundTripsById_RelicsPartsStats()
        {
            yield return StartHostWithLobby();
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(200));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring"));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WaterCrabShell, 1));
            Assert.IsTrue(_inventory.ServerAddRelic(3));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCycleSelection());
            Assert.AreEqual(30f, _inventory.ServerDrainMana(30f), 0.001f);
            Assert.IsTrue(_inventory.ServerApplyJump());
            Assert.IsTrue(_combat.ServerRevive(80f));

            SavePlayerDto captured = _inventory.CaptureSave(1);
            captured.Hp = _combat.Hp;
            Assert.AreEqual(1, captured.Slot);
            CollectionAssert.AreEqual(new[] { "water_sprayer", "mana_root_ring" }, captured.ItemIds);
            Assert.AreEqual(_inventory.SelectedIndex, captured.SelectedIndex);
            Assert.AreEqual(_inventory.Mana, captured.Mana, 0.001f);
            Assert.AreEqual(_inventory.Stamina, captured.Stamina, 0.001f);
            Assert.AreEqual(2, captured.ManaPotions);
            Assert.AreEqual(1, captured.BagLevel);
            Assert.AreEqual(80f, captured.Hp, 0.001f);
            CollectionAssert.AreEqual(new[] { 3 }, captured.RelicFloors);
            Assert.AreEqual(2, captured.Parts.Count);

            float savedMana = _inventory.Mana;
            float savedStamina = _inventory.Stamina;
            int savedSelected = _inventory.SelectedIndex;

            Assert.IsTrue(_inventory.ServerDropAllCarried());
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.IsTrue(_combat.ServerResetHp());
            Assert.AreEqual(CombatRules.MaxHp, _combat.Hp, 0.001f);

            Assert.IsTrue(_inventory.ServerRestoreState(captured));
            Assert.IsTrue(_combat.ServerRestoreHp(captured.Hp));
            Assert.AreEqual(2, _inventory.ItemCount);
            Assert.AreEqual("water_sprayer", _inventory.GetItemId(0));
            Assert.AreEqual("mana_root_ring", _inventory.GetItemId(1));
            Assert.AreEqual(savedSelected, _inventory.SelectedIndex);
            Assert.AreEqual(savedMana, _inventory.Mana, 0.001f);
            Assert.AreEqual(savedStamina, _inventory.Stamina, 0.001f);
            Assert.AreEqual(2, _inventory.ManaPotions);
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.AreEqual(1, _inventory.RelicCount);
            Assert.AreEqual(DungeonRules.RelicSellValue(3), _inventory.RelicValue);
            Assert.AreEqual(2, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.WaterCrabShell));
            Assert.AreEqual(80f, _combat.Hp, 0.001f);

            Assert.IsFalse(_inventory.ServerRestoreState(null));
            var loose = new GameObject("UnspawnedInventory");
            Assert.IsFalse(loose.AddComponent<PlayerInventory>().ServerRestoreState(captured));
            UnityEngine.Object.Destroy(loose);
        }

        [UnityTest]
        public IEnumerator Inventory_ServerRestoreState_DropsUnknownAndDuplicateIds_ClampsSelection()
        {
            yield return StartHostWithLobby();
            var raw = new SavePlayerDto
            {
                Slot = 0,
                ItemIds = new List<string> { "no_such_item", "water_sprayer", "water_sprayer", "", "mana_root_ring" },
                SelectedIndex = 99,
                Mana = float.NaN,
                Stamina = -5f,
                ManaPotions = -1,
                BagLevel = 99,
                RelicFloors = new List<int> { 0, 99 },
                Parts = new List<SavePartDto>
                {
                    new SavePartDto { Kind = MonsterPartKind.None, Count = 5 },
                    new SavePartDto { Kind = MonsterPartKind.ManaSlimeGel, Count = 2 },
                    new SavePartDto { Kind = MonsterPartKind.ManaSlimeGel, Count = 3 },
                },
            };

            Assert.IsTrue(_inventory.ServerRestoreState(raw));
            Assert.AreEqual(2, _inventory.ItemCount);
            Assert.AreEqual("water_sprayer", _inventory.GetItemId(0));
            Assert.AreEqual("mana_root_ring", _inventory.GetItemId(1));
            Assert.AreEqual(1, _inventory.SelectedIndex);
            Assert.AreEqual(ItemRules.MaxMana, _inventory.Mana, 0.001f);
            Assert.AreEqual(0f, _inventory.Stamina, 0.001f);
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(ItemRules.MaxBagLevel, _inventory.BagLevel);
            Assert.AreEqual(2, _inventory.RelicCount);
            Assert.AreEqual(1, _inventory.GetRelicFloor(0));
            Assert.AreEqual(DungeonRules.FloorCount, _inventory.GetRelicFloor(1));
            Assert.AreEqual(1, _inventory.PartStackCount);
            Assert.AreEqual(5, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));

            raw.ItemIds = new List<string>();
            raw.SelectedIndex = 0;
            Assert.IsTrue(_inventory.ServerRestoreState(raw));
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(-1, _inventory.SelectedIndex);

            raw.ItemIds = new List<string> { "water_sprayer" };
            raw.SelectedIndex = -1;
            Assert.IsTrue(_inventory.ServerRestoreState(raw));
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(-1, _inventory.SelectedIndex);
        }

        [UnityTest]
        public IEnumerator Combat_ServerRestoreHp_ClampsAndHandlesInvalidValues()
        {
            yield return StartHostWithLobby();
            Assert.IsTrue(_combat.ServerRestoreHp(42f));
            Assert.AreEqual(42f, _combat.Hp, 0.001f);
            Assert.IsTrue(_combat.ServerRestoreHp(999f));
            Assert.AreEqual(CombatRules.MaxHp, _combat.Hp, 0.001f);
            Assert.IsTrue(_combat.ServerRestoreHp(0f));
            Assert.AreEqual(CombatRules.MaxHp, _combat.Hp, 0.001f);
            Assert.IsTrue(_combat.ServerRestoreHp(-5f));
            Assert.AreEqual(CombatRules.MaxHp, _combat.Hp, 0.001f);
            Assert.IsTrue(_combat.ServerRestoreHp(float.NaN));
            Assert.AreEqual(CombatRules.MaxHp, _combat.Hp, 0.001f);
            Assert.IsTrue(_combat.ServerRestoreHp(0.4f));
            Assert.AreEqual(1f, _combat.Hp, 0.001f);

            var loose = new GameObject("UnspawnedCombat");
            Assert.IsFalse(loose.AddComponent<PlayerCombat>().ServerRestoreHp(10f));
            UnityEngine.Object.Destroy(loose);
        }

        [UnityTest]
        public IEnumerator Lobby_ServerResumeRun_SetsPlaying_RejectsOutsideLobby_AndKeepsState()
        {
            yield return StartHostWithLobby();
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(50));
            Assert.IsTrue(_farm.ServerAddSeeds(1));
            Assert.IsTrue(_cycle.ServerRestoreDay(3));
            int savedSeeds = _farm.SeedStock;
            int roundStarted = 0;
            int seenRound = 0;
            _lobby.RoundStarted += r => { roundStarted++; seenRound = r; };

            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerResumeRun(2));
            Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
            Assert.AreEqual(2, _lobby.RoundNumber);
            Assert.AreEqual(GameOverReason.None, _lobby.GameOverReason);
            Assert.AreEqual(GameEnding.None, _lobby.Ending);
            Assert.IsFalse(_cycle.IsPaused);
            Assert.AreEqual(3, _cycle.DayNumber);
            Assert.AreEqual(90, _economy.Money);
            Assert.AreEqual(savedSeeds, _farm.SeedStock);
            Assert.AreEqual(1, roundStarted);
            Assert.AreEqual(2, seenRound);
            Assert.IsFalse(_dungeon.IsActive);
            Vector3 expected = LobbyRules.LobbySpawnPosition(0);
            Vector3 actual = _player.transform.position;
            Assert.AreEqual(expected.x, actual.x, 0.05f, "x");
            Assert.AreEqual(expected.z, actual.z, 0.05f, "z");

            Assert.AreEqual(LobbyActionResult.NotInLobby, _lobby.ServerResumeRun(3));

            var loose = new GameObject("UnspawnedLobby");
            Assert.AreEqual(LobbyActionResult.NotServer, loose.AddComponent<LobbyManager>().ServerResumeRun(1));
            UnityEngine.Object.Destroy(loose);
            yield return null;
        }
    }
}
