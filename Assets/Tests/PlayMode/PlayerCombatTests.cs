using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerCombatTests
    {
        private const ushort TestPort = 47944;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private GameObject _economyGo;
        private GameObject _dungeonGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private DayNightCycle _cycle;
        private EconomyManager _economy;
        private DungeonManager _dungeon;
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
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (DungeonManager leftover in UnityEngine.Object.FindObjectsByType<DungeonManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonAgent leftover in UnityEngine.Object.FindObjectsByType<DungeonAgent>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            DayNightCycle leftoverCycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (leftoverCycle != null) UnityEngine.Object.Destroy(leftoverCycle.gameObject);
            yield return null;
        }

        private static NetworkObject SerializedOwner(DungeonBodyView view)
        {
            FieldInfo field = typeof(DungeonBodyView).GetField("ownerNetworkObject", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "DungeonBodyView.ownerNetworkObject field expected.");
            return (NetworkObject)field.GetValue(view);
        }

        [Test]
        public void Prefab_HasPlayerCombat_AndBodyPickupView()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            Assert.IsNotNull(prefab);
            Assert.IsNotNull(prefab.GetComponent<PlayerCombat>(), "NetworkPlayer needs PlayerCombat.");
            Transform pickup = prefab.transform.Find("BodyPickup");
            Assert.IsNotNull(pickup, "NetworkPlayer needs a BodyPickup child.");
            BoxCollider box = pickup.GetComponent<BoxCollider>();
            Assert.IsNotNull(box);
            Assert.IsFalse(box.isTrigger, "DungeonInteractor ignores triggers.");
            DungeonBodyView view = pickup.GetComponent<DungeonBodyView>();
            Assert.IsNotNull(view);
            Assert.IsNotNull(SerializedOwner(view), "DungeonBodyView must reference the player NetworkObject.");

            var go = new GameObject("UnspawnedCombat");
            PlayerCombat unspawned = go.AddComponent<PlayerCombat>();
            Assert.AreEqual(CombatRules.StartingHp, unspawned.Hp, 0.001f);
            Assert.AreEqual(CombatRules.MaxHp, unspawned.MaxHp, 0.001f);
            Assert.AreEqual(0f, unspawned.ServerApplyDamage(10f), 0.0001f);
            Assert.IsFalse(unspawned.ServerRevive());
            Assert.IsFalse(unspawned.ServerResetHp());
            Assert.AreEqual(DungeonPlayerEntry.NoCarrier, unspawned.CarriedBodyClientIdLocal);
            UnityEngine.Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator Host_Spawn_HpIsFull_AndDamageReduces_AtZeroCallsServerMarkDead()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            PlayerCombat combat = _player.GetComponent<PlayerCombat>();
            Assert.IsNotNull(combat);
            Assert.AreEqual(100f, combat.Hp, 0.001f);
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(7UL), "A teammate keeps the run alive after the host drops.");

            var events = new List<(ulong id, float amount, float after)>();
            int died = 0;
            ulong diedId = ulong.MaxValue;
            combat.DamageTaken += (id, amount, after) => events.Add((id, amount, after));
            combat.Died += id => { died++; diedId = id; };

            Assert.AreEqual(25f, combat.ServerApplyDamage(25f), 0.0001f);
            Assert.AreEqual(75f, combat.Hp, 0.0001f);
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(host, events[0].id);
            Assert.AreEqual(25f, events[0].amount, 0.0001f);
            Assert.AreEqual(75f, events[0].after, 0.0001f);
            Assert.AreEqual(0f, combat.ServerApplyDamage(0f), 0.0001f);
            Assert.AreEqual(0f, combat.ServerApplyDamage(-5f), 0.0001f);
            Assert.AreEqual(75f, combat.Hp, 0.0001f);

            Assert.AreEqual(75f, combat.ServerApplyDamage(500f), 0.0001f);
            Assert.AreEqual(0f, combat.Hp, 0.0001f);
            Assert.AreEqual(1, died);
            Assert.AreEqual(host, diedId);
            Assert.AreEqual(DungeonPlayerStatus.Body, _dungeon.LocalPlayerStatus);
            Assert.IsTrue(_dungeon.IsActive, "The teammate is still alive.");
            Assert.AreEqual(0f, combat.ServerApplyDamage(10f), 0.0001f, "Already down.");
            Assert.AreEqual(1, died);
            Assert.AreEqual(2, events.Count);
        }

        [UnityTest]
        public IEnumerator Host_ReviveAndReset_WorkServerOnly()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            PlayerCombat combat = _player.GetComponent<PlayerCombat>();
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(7UL));
            Assert.AreEqual(100f, combat.ServerApplyDamage(500f), 0.0001f);
            Assert.AreEqual(0f, combat.Hp, 0.0001f);
            Assert.AreEqual(DungeonPlayerStatus.Body, _dungeon.LocalPlayerStatus);

            // Synthetic player 7 (alive) picks up the host's body and carries it to the shrine.
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(host, 7UL));
            int revived = 0;
            ulong revivedId = ulong.MaxValue;
            combat.Revived += id => { revived++; revivedId = id; };
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerReviveCarriedBody(7UL));
            Assert.AreEqual(1, revived);
            Assert.AreEqual(host, revivedId);
            Assert.AreEqual(50f, combat.Hp, 0.001f, "Revive restores 50 HP.");
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);
            Vector3 revive = DungeonRules.ReviveSpawnPosition(DungeonGenerator.GenerateFloor(_dungeon.RunSeed, 1));
            yield return WaitUntil(() => FlatDistance(_player.transform.position, revive) < 0.1f, 3f);
            Assert.AreEqual(DungeonRules.ReviveSpawnYaw, _player.transform.eulerAngles.y, 0.5f);

            Assert.IsTrue(combat.ServerRevive());
            Assert.AreEqual(50f, combat.Hp, 0.001f);
            Assert.IsTrue(combat.ServerRevive(999f));
            Assert.AreEqual(100f, combat.Hp, 0.001f);
            Assert.AreEqual(30f, combat.ServerApplyDamage(30f), 0.0001f);
            Assert.AreEqual(70f, combat.Hp, 0.001f);
            Assert.IsTrue(combat.ServerResetHp());
            Assert.AreEqual(100f, combat.Hp, 0.001f);
        }

        [UnityTest]
        public IEnumerator Host_DownedOwnerView_DisablesFpc_FollowsCarrier_AndRestoresOnRevive()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            PlayerCombat combat = _player.GetComponent<PlayerCombat>();
            FirstPersonController fpc = _player.GetComponent<FirstPersonController>();
            DungeonBodyView bodyView = _player.GetComponentInChildren<DungeonBodyView>(true);
            BoxCollider bodyBox = bodyView.GetComponent<BoxCollider>();
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(7UL));
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(8UL));

            // Carrying a body: slow + hint state on the owner.
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(7UL));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(7UL, host));
            yield return null;
            Assert.IsTrue(combat.IsCarryingBodyLocal);
            Assert.AreEqual(7UL, combat.CarriedBodyClientIdLocal);
            Assert.IsFalse(combat.IsDownedLocal);
            Assert.AreEqual(CombatRules.CarrySpeedMultiplier, fpc.SpeedMultiplier, 0.001f);
            combat.RequestDropBody();
            yield return WaitUntil(() => !_dungeon.IsCarryingBody(host), 3f);
            yield return null;
            Assert.IsFalse(combat.IsCarryingBodyLocal);
            Assert.AreEqual(DungeonPlayerEntry.NoCarrier, combat.CarriedBodyClientIdLocal);
            Assert.AreEqual(1f, fpc.SpeedMultiplier, 0.001f);

            // Downed: first-person controls disable and the pickup collider opens for teammates.
            Assert.AreEqual(100f, combat.ServerApplyDamage(500f), 0.0001f);
            yield return null;
            yield return null;
            Assert.IsTrue(combat.IsDownedLocal);
            Assert.IsFalse(fpc.enabled, "Downed players cannot walk or look.");
            Assert.IsTrue(bodyView.IsPickupActive);
            Assert.IsTrue(bodyBox.enabled);

            // Picked up by 8 (still alive): collider closes; revived by 8: controls come back.
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(host, 8UL));
            yield return null;
            yield return null;
            Assert.IsFalse(bodyView.IsPickupActive);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerReviveCarriedBody(8UL));
            yield return null;
            yield return null;
            Assert.IsFalse(combat.IsDownedLocal);
            Assert.IsTrue(fpc.enabled, "Revived players regain controls.");
            Assert.IsTrue(fpc.IsCursorLocked);
            Assert.AreEqual(1f, fpc.SpeedMultiplier, 0.001f);
            Assert.IsFalse(bodyView.IsPickupActive);
        }
    }
}
