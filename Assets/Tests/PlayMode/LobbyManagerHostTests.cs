using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class LobbyManagerHostTests
    {
        private const ushort TestPort = 47933;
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
        private DungeonAgent _agent;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        private IEnumerator StartHost(bool withCycle = true, bool withEconomy = true, float autoReturnSeconds = 5f)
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
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            if (withCycle)
            {
                _cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
                _cycle = _cycleGo.GetComponent<DayNightCycle>();
                _cycleGo.GetComponent<NetworkObject>().Spawn(true);
            }

            if (withEconomy)
            {
                _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
                _farm = _farmGo.GetComponent<FarmManager>();
                _farmGo.GetComponent<NetworkObject>().Spawn(true);
                _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
                _economy = _economyGo.GetComponent<EconomyManager>();
                _economyGo.GetComponent<NetworkObject>().Spawn(true);
                _dungeonGo = UnityEngine.Object.Instantiate(dungeonPrefab);
                _dungeon = _dungeonGo.GetComponent<DungeonManager>();
                _dungeonGo.GetComponent<NetworkObject>().Spawn(true);
            }

            _lobbyGo = UnityEngine.Object.Instantiate(lobbyPrefab);
            _lobby = _lobbyGo.GetComponent<LobbyManager>();
            _lobby.ConfigureServer(autoReturnSeconds);
            _lobbyGo.GetComponent<NetworkObject>().Spawn(true);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _inventory == null || _agent == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _inventory = _player.GetComponent<PlayerInventory>();
                    _agent = _player.GetComponent<DungeonAgent>();
                }
                if (_player == null || _inventory == null || _agent == null) yield return null;
            }
            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_inventory);
            Assert.IsNotNull(_agent);
            yield return WaitUntil(() => _inventory.IsSpawned
                && (!withCycle || _lobby.BoundCycle == _cycle)
                && (!withEconomy || (_lobby.BoundEconomy == _economy && _lobby.BoundDungeon == _dungeon && _economy.BoundFarm == _farm && _economy.BoundCycle == _cycle)), 3f);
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
            foreach (EconomyManager leftover in UnityEngine.Object.FindObjectsByType<EconomyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (FarmManager leftover in UnityEngine.Object.FindObjectsByType<FarmManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DayNightCycle leftover in UnityEngine.Object.FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            yield return null;
        }

        private void DirtyEconomyAndFarm()
        {
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerBuySeeds()); // money 40 -> 20, seeds 4
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow  (seeds 3)
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water (plot 0 watered)
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(30));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(120)); // money 20 -> 140
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerUnlockNextPlot(actor)); // buys Field 2 (120): money 20, 2 fields / 40 squares
            Assert.AreEqual(2, _farm.UnlockedFieldCount, "Expansion dirty state before restart (Field 2 unlocked).");
            Assert.AreEqual(40, _farm.UnlockedPlotCount);
        }

        private void DirtyInventory()
        {
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(100));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.IsTrue(_inventory.ServerAddRelic(2));
            Assert.IsTrue(_inventory.ServerApplyJump()); // stamina < max
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(1, _inventory.RelicCount);
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.Less(_inventory.Stamina, _inventory.MaxStamina);
        }

        private void AssertCleanRoundState(int expectedRoundNumber, int expectedEpoch)
        {
            Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
            Assert.AreEqual(expectedRoundNumber, _lobby.RoundNumber);

            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.DayDurationSeconds, 0.01f);
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.PhaseRemainingSeconds, 0.01f);
            Assert.IsFalse(_cycle.IsPaused);
            Assert.AreEqual(expectedEpoch, _cycle.ResetEpoch);

            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(0, _economy.SpecialMoney);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(100, _economy.CurrentTax);
            Assert.AreEqual(3, _economy.DueDay);
            Assert.IsFalse(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.IsFalse(_economy.InDungeon);
            Assert.IsFalse(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.None, _economy.GameOverReason);

            Assert.AreEqual(10, _farm.SeedStock, "A fresh round starts with the 10 starter rice seeds.");
            Assert.AreEqual(0, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock);
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);
            Assert.AreEqual(FarmRules.InitialUnlockedPlotCount, _farm.UnlockedPlotCount, "Chessboard expansion resets on a new round.");
            Assert.IsTrue(_farm.IsPlotUnlocked(23), "Field 1 (24 squares) is free again after the round reset.");
            Assert.IsFalse(_farm.IsPlotUnlocked(24), "Field 2 is locked again after the round reset.");
            for (int i = 0; i < _farm.PlotCount; i++)
            {
                Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(i), "Plot " + i + " must be empty after round start.");
            }

            Assert.IsFalse(_dungeon.IsActive);
            Assert.AreEqual(0, _dungeon.RunDay);
            Assert.AreEqual(0, _dungeon.RunSeed);
            Assert.AreEqual(0, _dungeon.PlayerCount);
            Assert.AreEqual(0, _dungeon.RelicCount);

            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.AreEqual(ItemRules.MaxMana, _inventory.Mana, 0.0001f);
            Assert.AreEqual(ItemRules.MaxStamina, _inventory.Stamina, 0.0001f);
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(0, _inventory.BagLevel);

            Assert.Less(FlatDistance(LobbyRules.LobbySpawnPosition(0), _player.transform.position), 0.25f,
                "Player must be teleported back to the lobby spawn.");
        }

        [Test]
        public void Unspawned_Rejects_AndExposesDefaults()
        {
            var go = new GameObject("UnspawnedLobby");
            LobbyManager lobby = go.AddComponent<LobbyManager>();
            Assert.AreEqual(LobbyPhase.Lobby, lobby.Phase);
            Assert.AreEqual(0, lobby.RoundNumber);
            Assert.AreEqual(0, lobby.PlayerCount);
            Assert.AreEqual(ulong.MaxValue, lobby.GetPlayer(0));
            Assert.IsFalse(lobby.ContainsPlayer(0));
            Assert.IsNull(lobby.BoundCycle);
            Assert.IsNull(lobby.BoundEconomy);
            Assert.IsNull(lobby.BoundDungeon);
            Assert.AreEqual(LobbyActionResult.NotServer, lobby.ServerStartRound());
            Assert.IsFalse(lobby.ServerReturnToLobby());
            UnityEngine.Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator Host_PlayerList_TracksConnectedClients()
        {
            yield return StartHost();
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
            Assert.AreEqual(0, _lobby.RoundNumber);
            Assert.AreEqual(1, _lobby.PlayerCount);
            Assert.IsTrue(_lobby.ContainsPlayer(_manager.LocalClientId));
            Assert.AreEqual(_manager.LocalClientId, _lobby.GetPlayer(0));
            Assert.AreEqual(ulong.MaxValue, _lobby.GetPlayer(1));
            yield return null;
            Assert.IsTrue(_cycle.IsPaused, "Lobby holds the day/night clock paused.");
            Assert.IsTrue(_cycle.IsPaused);
        }

        [UnityTest]
        public IEnumerator Host_StartRound_ResetsAllGameState_AndTeleportsPlayers()
        {
            yield return StartHost();
            int rounds = 0;
            int lastRound = 0;
            _lobby.RoundStarted += r => { rounds++; lastRound = r; };

            // Enter Playing first: the lobby clock is paused, so day/dungeon can only advance in a round.
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            AssertCleanRoundState(1, 1);

            DirtyEconomyAndFarm();
            DirtyInventory();

            _cycle.ServerConfigureDayDuration(0.2f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return WaitUntil(() => _dungeon.IsActive && _dungeon.PlayerCount == 1, 3f);
            Assert.IsTrue(_economy.InDungeon);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(_manager.LocalClientId));
            Assert.AreEqual(1, _cycle.DayNumber);

            // Advance to Day 2 Night so both cycle and dungeon are dirty, then end the run via tax game over.
            Assert.IsTrue(_cycle.ServerEndNight());
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _cycle.DayNumber == 2, 3f);
            yield return WaitUntil(() => _dungeon.IsActive && _dungeon.RunDay == 2, 3f);
            for (int guard = 0; guard < 6 && !_economy.IsGameOver; guard++)
            {
                _economy.ServerAdvanceDay(_economy.DueDay + 1);
            }
            Assert.IsTrue(_economy.IsGameOver);
            yield return WaitUntil(() => _lobby.Phase == LobbyPhase.GameOver, 3f);
            Assert.IsTrue(_lobby.ServerReturnToLobby());
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);

            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            AssertCleanRoundState(2, 2);
            Assert.AreEqual(2, rounds);
            Assert.AreEqual(2, lastRound);
        }

        [UnityTest]
        public IEnumerator Host_MissingManagers_ReturnsMissingManagers()
        {
            yield return StartHost(withCycle: false, withEconomy: false);
            Assert.AreEqual(LobbyActionResult.MissingManagers, _lobby.ServerStartRound());
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
            Assert.AreEqual(0, _lobby.RoundNumber);
        }

        [UnityTest]
        public IEnumerator Host_StartRound_SecondCall_IsRejected_AndReturnToLobbyNeedsGameOver()
        {
            yield return StartHost();
            Assert.IsFalse(_lobby.ServerReturnToLobby(), "Cannot return to lobby while already in lobby.");
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            Assert.AreEqual(LobbyActionResult.NotInLobby, _lobby.ServerStartRound());
            Assert.AreEqual(1, _lobby.RoundNumber);
            Assert.IsFalse(_lobby.ServerReturnToLobby(), "Cannot return to lobby while playing.");
            Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
        }

        [UnityTest]
        public IEnumerator Host_GameOver_EndsDungeon_PausesDay_AutoReturns_ThenStartNewRound()
        {
            yield return StartHost(autoReturnSeconds: 0.3f);
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            int gameOvers = 0;
            GameOverReason lastReason = GameOverReason.None;
            _lobby.GameOverShown += r => { gameOvers++; lastReason = r; };

            DirtyEconomyAndFarm();
            _cycle.ServerConfigureDayDuration(0.2f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _dungeon.IsActive, 3f);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(_economy.DueDay + 1)); // round 1 settle -> overdue 1
            Assert.AreEqual(1, _economy.ServerAdvanceDay(_economy.DueDay + 1)); // round 2 settle -> overdue 2
            Assert.AreEqual(1, _economy.ServerAdvanceDay(_economy.DueDay + 1)); // round 3 settle -> overdue 3 -> game over
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.OverdueRounds, _economy.GameOverReason);
            yield return null;

            Assert.AreEqual(LobbyPhase.GameOver, _lobby.Phase);
            Assert.AreEqual(1, gameOvers);
            Assert.AreEqual(GameOverReason.OverdueRounds, lastReason);
            Assert.IsFalse(_dungeon.IsActive, "Game over ends an active dungeon run.");
            Assert.AreEqual(0, _dungeon.PlayerCount);
            Assert.IsFalse(_economy.InDungeon);
            Assert.IsTrue(_cycle.IsPaused);
            Assert.Less(FlatDistance(LobbyRules.LobbySpawnPosition(0), _player.transform.position), 0.25f);
            Assert.IsTrue(_farm.IsSeized, "Lobby return does not reset the economy; Start does.");

            yield return WaitUntil(() => _lobby.Phase == LobbyPhase.Lobby, 3f);
            Assert.AreEqual(1, gameOvers, "Auto-return must not re-fire GameOverShown.");
            Assert.IsTrue(_cycle.IsPaused, "Lobby keeps the clock paused.");
            Assert.IsTrue(_economy.IsGameOver);

            int started = 0;
            _lobby.RoundStarted += r => started++;
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            AssertCleanRoundState(2, 2);
            Assert.AreEqual(1, started);
        }

        [UnityTest]
        public IEnumerator Host_GameOverReason_IsReplicated_AndClearedOnNewRound()
        {
            yield return StartHost(autoReturnSeconds: 30f);
            Assert.AreEqual(GameOverReason.None, _lobby.GameOverReason);
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            for (int guard = 0; guard < 6 && !_economy.IsGameOver; guard++)
            {
                _economy.ServerAdvanceDay(_economy.DueDay + 1);
            }
            Assert.IsTrue(_economy.IsGameOver);
            yield return null;
            Assert.AreEqual(LobbyPhase.GameOver, _lobby.Phase);
            Assert.AreEqual(GameOverReason.OverdueRounds, _lobby.GameOverReason, "Clients read the reason from LobbyManager.");
            Assert.AreEqual(LobbyRules.FormatGameOverTitle(GameOverReason.OverdueRounds), LobbyRules.FormatGameOverTitle(_lobby.GameOverReason));
            Assert.IsTrue(_lobby.ServerReturnToLobby());
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            Assert.AreEqual(GameOverReason.None, _lobby.GameOverReason, "New round clears the last game-over reason.");
        }

        [UnityTest]
        public IEnumerator Host_ReturnToLobby_ConfirmWorksImmediately_OnlyInGameOver()
        {
            yield return StartHost(autoReturnSeconds: 30f);
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            for (int guard = 0; guard < 6 && !_economy.IsGameOver; guard++)
            {
                _economy.ServerAdvanceDay(_economy.DueDay + 1);
            }
            Assert.IsTrue(_economy.IsGameOver);
            yield return null;
            Assert.AreEqual(LobbyPhase.GameOver, _lobby.Phase);
            Assert.IsTrue(_lobby.ServerReturnToLobby(), "Host confirm returns immediately.");
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
            Assert.IsFalse(_lobby.ServerReturnToLobby(), "Second return is rejected.");
            Assert.IsTrue(_cycle.IsPaused);
        }
    }
}


