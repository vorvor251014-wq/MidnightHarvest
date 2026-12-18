using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class DungeonWipeTests
    {
        private const ushort TestPort = 47943;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private GameObject _economyGo;
        private GameObject _dungeonGo;
        private GameObject _lobbyGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private DayNightCycle _cycle;
        private EconomyManager _economy;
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

        private static void AssertSameXZ(Vector3 expected, Vector3 actual, float tolerance = 0.01f)
        {
            Assert.AreEqual(expected.x, actual.x, tolerance, "x");
            Assert.AreEqual(expected.z, actual.z, tolerance, "z");
        }

        private IEnumerator StartHost(int startingMoney = 40)
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject dungeonPrefab = Resources.Load<GameObject>("Network/DungeonManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(cyclePrefab, "Missing Resources/Network/DayNightCycle.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");
            Assert.IsNotNull(dungeonPrefab, "Missing Resources/Network/DungeonManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(2000f, 0.5f, 2000f);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(cyclePrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(dungeonPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
            _cycle = _cycleGo.GetComponent<DayNightCycle>();
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _dungeonGo = UnityEngine.Object.Instantiate(dungeonPrefab);
            _dungeon = _dungeonGo.GetComponent<DungeonManager>();
            _dungeonGo.GetComponent<NetworkObject>().Spawn(true);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _agent == null || _inventory == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _agent = _player.GetComponent<DungeonAgent>();
                    _inventory = _player.GetComponent<PlayerInventory>();
                }
                if (_player == null || _agent == null || _inventory == null) yield return null;
            }
            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_agent, "DungeonAgent missing on NetworkPlayer prefab.");
            Assert.IsNotNull(_inventory, "PlayerInventory missing on NetworkPlayer prefab.");
            yield return WaitUntil(() => _inventory.IsSpawned && _dungeon.BoundCycle == _cycle && _dungeon.BoundEconomy == _economy, 3f);
        }

        private IEnumerator StartHostWithLobby(float autoReturnSeconds = 0.2f)
        {
            yield return StartHost();
            GameObject lobbyPrefab = Resources.Load<GameObject>("Network/LobbyManager");
            Assert.IsNotNull(lobbyPrefab, "Missing Resources/Network/LobbyManager.prefab");
            _lobbyGo = UnityEngine.Object.Instantiate(lobbyPrefab);
            _lobby = _lobbyGo.GetComponent<LobbyManager>();
            _lobby.ConfigureServer(autoReturnSeconds);
            _lobbyGo.GetComponent<NetworkObject>().Spawn(true);
            yield return WaitUntil(
                () => _lobby.IsSpawned && _lobby.BoundCycle == _cycle && _lobby.BoundEconomy == _economy && _lobby.BoundDungeon == _dungeon,
                3f);
        }

        private IEnumerator EnterNight()
        {
            _cycle.ServerConfigureDayDuration(0.35f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _dungeon.IsActive, 4f);
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_dungeonGo != null) UnityEngine.Object.Destroy(_dungeonGo);
            if (_lobbyGo != null) UnityEngine.Object.Destroy(_lobbyGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (DungeonManager leftover in UnityEngine.Object.FindObjectsByType<DungeonManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonAgent leftover in UnityEngine.Object.FindObjectsByType<DungeonAgent>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            LobbyManager leftoverLobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>();
            if (leftoverLobby != null) UnityEngine.Object.Destroy(leftoverLobby.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            DayNightCycle leftoverCycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (leftoverCycle != null) UnityEngine.Object.Destroy(leftoverCycle.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_Wipe_WithoutLobby_SetsGameOverWipe_EndsRun_KeepsNight()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            _inventory.ServerAddRelic(1);
            _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 1);
            int wipe = 0;
            _dungeon.WipeStarted += () => wipe++;
            int ended = 0;
            _dungeon.RunEnded += () => ended++;
            int leftBehind = 0;
            _dungeon.PlayerLeftBehind += _ => leftBehind++;
            int gameOverEvents = 0;
            _economy.GameOverStarted += _ => gameOverEvents++;

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
            Assert.AreEqual(1, wipe);
            Assert.AreEqual(1, ended);
            Assert.AreEqual(0, leftBehind, "A wipe is not 'left behind'.");
            Assert.AreEqual(1, gameOverEvents);
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
            Assert.IsFalse(_economy.InDungeon);
            Assert.IsFalse(_dungeon.IsActive);
            Assert.AreEqual(0, _dungeon.PlayerCount);
            Assert.AreEqual(DayNightPhase.Night, _cycle.CurrentPhase, "No lobby: wipe does not advance the night.");
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerMarkDead(host));

            Assert.IsTrue(_economy.ServerRestartRun());
            yield return WaitUntil(() => _dungeon.IsActive, 3f);
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);
            Assert.AreEqual(1, _dungeon.LocalFloor);
            Assert.IsTrue(_economy.InDungeon);
            _cycle.ServerConfigureDayDuration(10f);
        }

        [UnityTest]
        public IEnumerator Host_Wipe_WithLobby_EntersGameOver_WipeTitle_ReturnsToLobby_StartResetsAll()
        {
            yield return StartHostWithLobby(0.2f);
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
            Assert.AreEqual(1, _lobby.RoundNumber);
            _cycle.ServerConfigureDayDuration(0.35f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _dungeon.IsActive, 4f);
            ulong host = _manager.LocalClientId;
            _inventory.ServerAddRelic(1);
            _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 1);
            int shown = 0;
            GameOverReason shownReason = GameOverReason.None;
            _lobby.GameOverShown += r => { shown++; shownReason = r; };
            int wipe = 0;
            _dungeon.WipeStarted += () => wipe++;
            int ended = 0;
            _dungeon.RunEnded += () => ended++;

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
            Assert.AreEqual(1, wipe);
            Assert.AreEqual(1, ended);
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
            Assert.AreEqual(LobbyPhase.GameOver, _lobby.Phase);
            Assert.AreEqual(1, shown);
            Assert.AreEqual(GameOverReason.Wipe, shownReason);
            Assert.AreEqual(GameOverReason.Wipe, _lobby.GameOverReason);
            Assert.AreEqual("GAME OVER - Party wiped in the dungeon", LobbyRules.FormatGameOverTitle(_lobby.GameOverReason));
            Assert.IsFalse(_dungeon.IsActive);
            Assert.IsFalse(_economy.InDungeon);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.IsTrue(_cycle.IsPaused, "GameOver pauses the clock.");
            AssertSameXZ(LobbyRules.LobbySpawnPosition(0), _agent.LastTeleportPosition, 0.01f);

            yield return WaitUntil(() => _lobby.Phase == LobbyPhase.Lobby, 3f);
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
            Assert.AreEqual(2, _lobby.RoundNumber);
            Assert.IsFalse(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.None, _lobby.GameOverReason);
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.IsFalse(_cycle.IsPaused);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.AreEqual(ItemRules.MaxMana, _inventory.Mana, 0.01f);
            _cycle.ServerConfigureDayDuration(10f);
        }

        [UnityTest]
        public IEnumerator Host_TwoPlayers_AllDownWipes_ButOneDownOneEscapedAbandonsOnly()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            const ulong syn = 7UL;
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(syn));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(syn));
            Assert.IsFalse(_economy.IsGameOver, "One body + one alive is not a wipe.");
            Assert.IsTrue(_dungeon.IsActive);
            int wipe = 0;
            _dungeon.WipeStarted += () => wipe++;
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
            Assert.AreEqual(1, wipe);
            Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
            Assert.IsFalse(_dungeon.IsActive);

            Assert.IsTrue(_economy.ServerRestartRun());
            yield return WaitUntil(() => _dungeon.IsActive, 3f);
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(syn));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(syn));
            int leftBehind = 0;
            _dungeon.PlayerLeftBehind += _ => leftBehind++;
            int wipe2 = 0;
            _dungeon.WipeStarted += () => wipe2++;
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(host));
            Assert.AreEqual(1, leftBehind);
            Assert.AreEqual(0, wipe2);
            Assert.IsFalse(_economy.IsGameOver);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(2, _cycle.DayNumber);
            _cycle.ServerConfigureDayDuration(10f);
        }

        [UnityTest]
        public IEnumerator Host_TriggerWipe_Validation_Idempotence_AndMessages()
        {
            yield return StartHost();
            yield return EnterNight();
            Assert.AreEqual("GAME OVER - The party was wiped in the dungeon", EconomyRules.GameOverMessage(GameOverReason.Wipe));
            Assert.AreEqual("GAME OVER - Party wiped in the dungeon", LobbyRules.FormatGameOverTitle(GameOverReason.Wipe));
            Assert.AreEqual("GAME OVER - Farm seized (debt limit reached)", LobbyRules.FormatGameOverTitle(GameOverReason.DebtCeiling));
            Assert.AreEqual("", LobbyRules.FormatGameOverTitle(GameOverReason.None));
            Assert.AreEqual("", EconomyRules.GameOverMessage((GameOverReason)99));

            int events = 0;
            GameOverReason last = GameOverReason.None;
            _economy.GameOverStarted += r => { events++; last = r; };
            int moneyBefore = _economy.Money;
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerTriggerWipe());
            Assert.AreEqual(1, events);
            Assert.AreEqual(GameOverReason.Wipe, last);
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
            Assert.AreEqual(moneyBefore, _economy.Money, "Wipe does not touch money.");
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerTriggerWipe());
            Assert.AreEqual(1, events, "Idempotent: no second event.");
            Assert.IsTrue(_dungeon.IsActive, "Triggering game over directly does not end the run by itself; LobbyManager or the dungeon does.");

            var go = new GameObject("UnspawnedEconomy7");
            EconomyManager unspawned = go.AddComponent<EconomyManager>();
            Assert.AreEqual(EconomyActionResult.NotServer, unspawned.ServerTriggerWipe());
            UnityEngine.Object.Destroy(go);
            _cycle.ServerConfigureDayDuration(10f);
        }
    }
}
