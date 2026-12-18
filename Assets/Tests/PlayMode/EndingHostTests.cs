using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class EndingHostTests
    {
        private const ushort TestPort = 47952;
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

        private IEnumerator StartHostWithLobby(float autoReturnSeconds)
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
            DayNightCycle leftoverCycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (leftoverCycle != null) UnityEngine.Object.Destroy(leftoverCycle.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_ClaimRoyalBlade_ValidatesPreconditionsAndClaimsOnce()
        {
            yield return StartHost();
            var loose = new GameObject("UnspawnedDungeon");
            DungeonManager unspawned = loose.AddComponent<DungeonManager>();
            Assert.AreEqual(DungeonActionResult.NotServer, unspawned.ServerClaimRoyalBlade(0UL));
            Assert.AreEqual(GameEnding.None, unspawned.Ending);
            Assert.AreEqual(EndingRules.NoHolder, unspawned.EndingHolderClientId);
            UnityEngine.Object.Destroy(loose);

            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            Assert.AreEqual(DungeonActionResult.AltarSealed, _dungeon.ServerClaimRoyalBlade(host), "Boss still alive.");
            Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
            Assert.AreEqual(DungeonActionResult.NotOnFloor, _dungeon.ServerClaimRoyalBlade(host), "Host is still on floor 1.");
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            }
            Assert.AreEqual(DungeonActionResult.NoParticipant, _dungeon.ServerClaimRoyalBlade(999UL));
            int events = 0;
            GameEnding seenEnding = GameEnding.None;
            ulong seenHolder = EndingRules.NoHolder;
            _dungeon.EndingReached += (ending, holder) => { events++; seenEnding = ending; seenHolder = holder; };

            Assert.AreEqual(GameEnding.None, _dungeon.Ending);
            Assert.IsFalse(_dungeon.HasEnding);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerClaimRoyalBlade(host));
            Assert.AreEqual(GameEnding.RoyalBlade, _dungeon.Ending);
            Assert.IsTrue(_dungeon.HasEnding);
            Assert.AreEqual(host, _dungeon.EndingHolderClientId);
            Assert.AreEqual(1, events);
            Assert.AreEqual(GameEnding.RoyalBlade, seenEnding);
            Assert.AreEqual(host, seenHolder);
            Assert.AreEqual(DungeonActionResult.EndingAlreadyClaimed, _dungeon.ServerClaimRoyalBlade(host));
            Assert.AreEqual(1, events);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_Ending_WithoutLobby_StaysUntilRunEnds_AndResetsOnNewRun()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerClaimRoyalBlade(host));
            Assert.IsTrue(_dungeon.IsActive, "Without a LobbyManager the run keeps going.");
            Assert.AreEqual(GameEnding.RoyalBlade, _dungeon.Ending);

            Assert.IsTrue(_dungeon.ServerEndRun());
            Assert.AreEqual(GameEnding.None, _dungeon.Ending);
            Assert.AreEqual(EndingRules.NoHolder, _dungeon.EndingHolderClientId);
            Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerClaimRoyalBlade(host));

            Assert.IsTrue(_dungeon.ServerStartRun(2, 999));
            Assert.AreEqual(GameEnding.None, _dungeon.Ending);
            Assert.AreEqual(DungeonActionResult.AltarSealed, _dungeon.ServerClaimRoyalBlade(host), "New run seals the altar again.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_Ending_WithLobby_EntersEndingPhase_NoAutoReturn_ReturnAndStartReset()
        {
            yield return StartHostWithLobby(autoReturnSeconds: 0.2f);
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
            int shown = 0;
            GameEnding shownEnding = GameEnding.None;
            _lobby.EndingShown += e => { shown++; shownEnding = e; };

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerClaimRoyalBlade(host));
            Assert.AreEqual(LobbyPhase.Ending, _lobby.Phase);
            Assert.AreEqual(GameEnding.RoyalBlade, _lobby.Ending);
            Assert.AreEqual(1, _lobby.EndingHolderNumber);
            Assert.AreEqual(1, shown);
            Assert.AreEqual(GameEnding.RoyalBlade, shownEnding);
            Assert.AreEqual(GameOverReason.None, _lobby.GameOverReason);
            Assert.IsFalse(_economy.IsGameOver, "The ending is not a game over.");
            Assert.IsFalse(_dungeon.IsActive, "LobbyManager ends the run when the ending starts.");
            Assert.AreEqual(GameEnding.None, _dungeon.Ending, "Dungeon state is run-scoped and cleared.");
            Assert.IsTrue(_cycle.IsPaused);
            float deadline = Time.realtimeSinceStartup + 0.45f;
            while (Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(LobbyPhase.Ending, _lobby.Phase, "Ending never auto-returns to Lobby.");
            Assert.IsFalse(_dungeon.IsActive, "The dungeon must not restart its Night recovery while the Ending overlay is up.");
            Assert.IsFalse(_economy.InDungeon);

            Assert.IsTrue(_lobby.ServerReturnToLobby());
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
            Assert.AreEqual(GameEnding.None, _lobby.Ending);
            Assert.AreEqual(0, _lobby.EndingHolderNumber);
            yield return null;
            yield return null;
            Assert.IsFalse(_dungeon.IsActive, "No dungeon run may start while back in the Lobby.");
            Assert.IsFalse(_economy.InDungeon);
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
            Assert.AreEqual(GameEnding.None, _lobby.Ending);
            Assert.AreEqual(0, _lobby.EndingHolderNumber);
            Assert.AreEqual(GameEnding.None, _dungeon.Ending);
            yield return null;
        }
    }
}
