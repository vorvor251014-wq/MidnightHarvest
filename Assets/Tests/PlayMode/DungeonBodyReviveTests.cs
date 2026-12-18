using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class DungeonBodyReviveTests
    {
        private const ushort TestPort = 47942;
        private const ulong SynA = 7UL;
        private const ulong SynB = 8UL;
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

        private static void AssertSameXZ(Vector3 expected, Vector3 actual, float tolerance = 0.01f)
        {
            Assert.AreEqual(expected.x, actual.x, tolerance, "x");
            Assert.AreEqual(expected.z, actual.z, tolerance, "z");
        }

        private IEnumerator StartHost(int startingMoney = 40, int forcedSeed = 0)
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
            if (forcedSeed > 0) _dungeon.ConfigureServer(forcedSeed);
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

        private void AddSynthetic(ulong clientId)
        {
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(clientId), "Synthetic participant must be accepted.");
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

        [UnityTest]
        public IEnumerator Host_MarkDead_BecomesBody_NotOut_AndBlocksExtract()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            AddSynthetic(SynA);
            int downed = 0;
            ulong downedId = ulong.MaxValue;
            int downedFloor = 0;
            _dungeon.PlayerDowned += (id, floor) => { downed++; downedId = id; downedFloor = floor; };
            int ended = 0;
            _dungeon.RunEnded += () => ended++;

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
            Assert.IsTrue(_dungeon.TryGetPlayer(host, out DungeonPlayerEntry body));
            Assert.AreEqual(DungeonPlayerStatus.Body, body.Status);
            Assert.AreEqual((byte)1, body.Floor);
            Assert.AreEqual(DungeonPlayerEntry.NoCarrier, body.CarrierClientId);
            Assert.AreEqual(DungeonPlayerStatus.Body, _dungeon.LocalPlayerStatus);
            Assert.AreEqual("Down", DungeonRules.FormatStatusLine(_dungeon.LocalPlayerStatus));
            Assert.IsTrue(_dungeon.IsActive, "A teammate is still alive: the run continues.");
            Assert.AreEqual(1, downed);
            Assert.AreEqual(host, downedId);
            Assert.AreEqual(1, downedFloor);
            Assert.AreEqual(0, ended);
            Assert.IsFalse(_economy.IsGameOver);
            Assert.IsFalse(DungeonRules.IsOut(DungeonPlayerStatus.Body));

            Assert.AreEqual(DungeonActionResult.AlreadyOut, _dungeon.ServerMarkDead(host));
            Assert.AreEqual(DungeonActionResult.AlreadyOut, _dungeon.ServerExtract(host));
            Assert.AreEqual(DungeonActionResult.AlreadyOut, _dungeon.ServerDescend(host));
        }

        [UnityTest]
        public IEnumerator Host_PickupBody_Validates_AndCarries()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            AddSynthetic(SynA);
            AddSynthetic(SynB);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(SynA));
            int picked = 0;
            ulong pickedBody = ulong.MaxValue;
            ulong pickedCarrier = ulong.MaxValue;
            _dungeon.BodyPickedUp += (b, c) => { picked++; pickedBody = b; pickedCarrier = c; };
            int dropped = 0;
            _dungeon.BodyDropped += (b, c, f) => dropped++;

            Assert.AreEqual(DungeonActionResult.InvalidBody, _dungeon.ServerPickupBody(host, host));
            Assert.AreEqual(DungeonActionResult.InvalidBody, _dungeon.ServerPickupBody(999UL, host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(SynA, host));
            Assert.AreEqual(1, picked);
            Assert.AreEqual(SynA, pickedBody);
            Assert.AreEqual(host, pickedCarrier);
            Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry carried));
            Assert.AreEqual(host, carried.CarrierClientId);
            Assert.IsTrue(_dungeon.IsCarryingBody(host));
            Assert.IsTrue(_dungeon.TryGetCarriedBody(host, out ulong carriedId));
            Assert.AreEqual(SynA, carriedId);
            Assert.AreEqual(2, _dungeon.GetPlayerNumber(SynA));
            Assert.AreEqual(0, _dungeon.GetPlayerNumber(999UL));

            Assert.AreEqual(DungeonActionResult.BodyTaken, _dungeon.ServerPickupBody(SynA, host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(SynB));
            Assert.AreEqual(DungeonActionResult.AlreadyOut, _dungeon.ServerPickupBody(SynB, SynB), "A body cannot carry.");
            Assert.AreEqual(DungeonActionResult.AlreadyCarrying, _dungeon.ServerPickupBody(SynB, host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDropBody(host));
            Assert.AreEqual(1, dropped);
            Assert.IsFalse(_dungeon.IsCarryingBody(host));
            Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry afterDrop));
            Assert.AreEqual(DungeonPlayerEntry.NoCarrier, afterDrop.CarrierClientId);
            Assert.AreEqual(DungeonActionResult.NotCarrying, _dungeon.ServerDropBody(host));
        }

        [UnityTest]
        public IEnumerator Host_CarriedBody_FollowsFloors_AndIsDroppedWhenCarrierDies()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            AddSynthetic(SynA);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(SynA));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(SynA, host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry on2));
            Assert.AreEqual((byte)2, on2.Floor);
            Assert.AreEqual(host, on2.CarrierClientId);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry on3));
            Assert.AreEqual((byte)3, on3.Floor);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(host));
            Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry back2));
            Assert.AreEqual((byte)2, back2.Floor);
            Assert.AreEqual(host, back2.CarrierClientId);

            int droppedEvents = 0;
            ulong droppedBody = ulong.MaxValue;
            ulong droppedCarrier = ulong.MaxValue;
            int droppedFloor = -1;
            _dungeon.BodyDropped += (b, c, f) => { droppedEvents++; droppedBody = b; droppedCarrier = c; droppedFloor = f; };
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
            Assert.AreEqual(1, droppedEvents);
            Assert.AreEqual(SynA, droppedBody);
            Assert.AreEqual(host, droppedCarrier);
            Assert.AreEqual(2, droppedFloor);
            // Both participants are bodies now -> wipe (economy without lobby keeps the night).
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
            Assert.IsFalse(_dungeon.IsActive);
            Assert.AreEqual(0, _dungeon.PlayerCount);
        }

        [UnityTest]
        public IEnumerator Host_ReviveCarriedBody_RequiresFloor1AndCarrying_RevivesInPlace()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            AddSynthetic(SynA);
            Assert.AreEqual(DungeonActionResult.NotCarrying, _dungeon.ServerReviveCarriedBody(host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(SynA));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(SynA, host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.AreEqual(DungeonActionResult.NotOnFloor, _dungeon.ServerReviveCarriedBody(host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(host));

            int revived = 0;
            ulong revivedId = ulong.MaxValue;
            ulong reviveCarrier = ulong.MaxValue;
            _dungeon.PlayerRevived += (id, carrier) => { revived++; revivedId = id; reviveCarrier = carrier; };
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerReviveCarriedBody(host));
            Assert.AreEqual(1, revived);
            Assert.AreEqual(SynA, revivedId);
            Assert.AreEqual(host, reviveCarrier);
            Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry alive));
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, alive.Status);
            Assert.AreEqual((byte)1, alive.Floor);
            Assert.AreEqual(DungeonPlayerEntry.NoCarrier, alive.CarrierClientId);
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus, "The carrier stays in the dungeon.");
            Assert.AreEqual(DungeonActionResult.NotCarrying, _dungeon.ServerReviveCarriedBody(host));

            // Extract while carrying is rejected; dropping then extracting abandons the body.
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(SynA));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(SynA, host));
            Assert.AreEqual(DungeonActionResult.CarryingBody, _dungeon.ServerExtract(host));
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDropBody(host));
            int leftBehind = 0;
            ulong leftId = ulong.MaxValue;
            _dungeon.PlayerLeftBehind += id => { leftBehind++; leftId = id; };
            int ended = 0;
            _dungeon.RunEnded += () => ended++;
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(host));
            Assert.AreEqual(1, leftBehind);
            Assert.AreEqual(SynA, leftId);
            Assert.AreEqual(0, _dungeon.PlayerCount, "The finished run clears its participant list.");
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(2, _cycle.DayNumber);
            Assert.AreEqual(1, ended);
            Assert.IsFalse(_economy.IsGameOver, "Escaped + left body is not a wipe.");
            _cycle.ServerConfigureDayDuration(10f);
        }

        [UnityTest]
        public IEnumerator Host_LeftBehindBody_LosesCarriedItems_WhileEscapedKeepsTheirs()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            AddSynthetic(SynA);
            _inventory.ServerAddRelic(1);
            _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2);
            Assert.AreEqual(1, _inventory.RelicCount);
            Assert.AreEqual(2, _inventory.MonsterPartCount);

            int leftBehind = 0;
            ulong leftId = ulong.MaxValue;
            _dungeon.PlayerLeftBehind += id => { leftBehind++; leftId = id; };
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
            Assert.AreEqual(0, leftBehind);
            Assert.AreEqual(1, _inventory.RelicCount, "Items stay on the body until it is abandoned.");
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(SynA));
            Assert.AreEqual(1, leftBehind);
            Assert.AreEqual(host, leftId);
            Assert.AreEqual(0, _inventory.RelicCount, "Left behind = empty-handed next day.");
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(0, _dungeon.PlayerCount, "The finished run clears its participant list.");
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(2, _cycle.DayNumber);
            Assert.IsFalse(_economy.IsGameOver);
            _cycle.ServerConfigureDayDuration(10f);
            yield return null;
            AssertSameXZ(PlayerSlots.SpawnPosition(0), _agent.LastTeleportPosition, 0.01f);
        }

        [UnityTest]
        public IEnumerator Host_BodyAbandoned_WhenNightForceEnded_AndEventsFireOnce()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            AddSynthetic(SynA);
            _inventory.ServerAddRelic(1);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
            int leftBehind = 0;
            _dungeon.PlayerLeftBehind += _ => leftBehind++;
            int ended = 0;
            _dungeon.RunEnded += () => ended++;
            Assert.IsTrue(_cycle.ServerEndNight());
            Assert.AreEqual(1, leftBehind);
            Assert.AreEqual(1, ended);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.IsFalse(_dungeon.IsActive);
            Assert.AreEqual(0, _dungeon.PlayerCount);
            Assert.AreEqual(0, _dungeon.PartCount);
            Assert.AreEqual(0, _dungeon.RelicCount);
            AssertSameXZ(PlayerSlots.SpawnPosition(0), _agent.LastTeleportPosition, 0.01f);
            _cycle.ServerConfigureDayDuration(10f);
        }

        [UnityTest]
        public IEnumerator Host_PartDrop_AddPickupTooHeavyAndTaken()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            int added = 0;
            ushort addedId = 0;
            MonsterPartKind addedKind = MonsterPartKind.None;
            int addedCount = 0;
            _dungeon.PartDropAdded += (id, kind, count) => { added++; addedId = id; addedKind = kind; addedCount = count; };
            Assert.AreEqual(-1, _dungeon.ServerAddPartDrop(MonsterPartKind.None, 1, 1, Vector3.zero));
            Assert.AreEqual(-1, _dungeon.ServerAddPartDrop(MonsterPartKind.ManaSlimeGel, 0, 1, Vector3.zero));

            Vector3 pos = new Vector3(301f, 0.3f, 2f);
            int dropId = _dungeon.ServerAddPartDrop(MonsterPartKind.ManaSlimeGel, 2, 1, pos);
            Assert.AreEqual(0, dropId);
            Assert.AreEqual(1, _dungeon.PartCount);
            Assert.AreEqual(1, added);
            Assert.AreEqual((ushort)0, addedId);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, addedKind);
            Assert.AreEqual(2, addedCount);
            DungeonPartEntry entry = _dungeon.GetPart(0);
            Assert.AreEqual((ushort)0, entry.DropId);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, entry.PartKind);
            Assert.AreEqual((byte)1, entry.Floor);
            Assert.AreEqual((ushort)2, entry.Count);
            Assert.AreEqual(pos, entry.Position);
            Assert.IsFalse(entry.Taken);
            Assert.IsFalse(_dungeon.IsPartTaken(0));

            int taken = 0;
            ushort takenId = 0;
            ulong takenBy = ulong.MaxValue;
            _dungeon.PartTaken += (id, by) => { taken++; takenId = id; takenBy = by; };
            Assert.AreEqual(DungeonActionResult.NoParticipant, _dungeon.ServerPickupPart(0, 999UL));
            Assert.AreEqual(DungeonActionResult.InvalidPart, _dungeon.ServerPickupPart(99, host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupPart(0, host));
            Assert.AreEqual(1, taken);
            Assert.AreEqual((ushort)0, takenId);
            Assert.AreEqual(host, takenBy);
            Assert.IsTrue(_dungeon.IsPartTaken(0));
            Assert.AreEqual(2, _inventory.MonsterPartCount);
            Assert.AreEqual(1.0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(DungeonActionResult.PartTaken, _dungeon.ServerPickupPart(0, host));

            int floor2 = _dungeon.ServerAddPartDrop(MonsterPartKind.WaterCrabShell, 1, 2, pos);
            Assert.AreEqual(DungeonActionResult.NotOnFloor, _dungeon.ServerPickupPart((ushort)floor2, host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));

            int heavyId = _dungeon.ServerAddPartDrop(MonsterPartKind.WardenCrownShard, 7, 2, pos);
            Assert.AreEqual(DungeonActionResult.TooHeavy, _dungeon.ServerPickupPart((ushort)heavyId, host), "1.0 + 10.5 > 10.0");
            Assert.AreEqual(2, _inventory.MonsterPartCount);
            Assert.IsFalse(_dungeon.IsPartTaken((ushort)heavyId));

            int exactId = _dungeon.ServerAddPartDrop(MonsterPartKind.WardenCrownShard, 6, 2, pos);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupPart((ushort)exactId, host), "1.0 + 9.0 == 10.0 fits.");
            Assert.AreEqual(8, _inventory.MonsterPartCount);
            Assert.AreEqual(10f, _inventory.Weight, 0.0001f);

            int overId = _dungeon.ServerAddPartDrop(MonsterPartKind.StormFeather, 1, 2, pos);
            Assert.AreEqual(DungeonActionResult.TooHeavy, _dungeon.ServerPickupPart((ushort)overId, host));
            Assert.AreEqual(DungeonActionResult.NotOnFloor, _dungeon.ServerExtract(host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(host));
            Assert.AreEqual(-1, _dungeon.ServerAddPartDrop(MonsterPartKind.ManaSlimeGel, 1, 1, pos), "No drops after the run ends.");
            _cycle.ServerConfigureDayDuration(10f);
        }

        [UnityTest]
        public IEnumerator Host_BossDefeated_SetsFlag_ChangesAltarPrompt_ResetsOnNewRun()
        {
            yield return StartHost();
            yield return EnterNight();
            Assert.IsFalse(_dungeon.BossDefeated);
            int defeated = 0;
            _dungeon.BossDefeatedEvent += () => defeated++;
            Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
            Assert.AreEqual(1, defeated);
            Assert.IsTrue(_dungeon.BossDefeated);
            Assert.IsFalse(_dungeon.ServerMarkBossDefeated(), "Second call is a no-op.");
            Assert.AreEqual(1, defeated);
            Assert.AreEqual("The royal altar hums, waiting for the royal blade.", DungeonRules.ResolveFinaleAltarPrompt(true, 5, _dungeon.BossDefeated).Text);
            Assert.AreEqual("The royal altar is silent.", DungeonRules.ResolveFinaleAltarPrompt(true, 5, false).Text);

            Assert.IsTrue(_dungeon.ServerEndRun());
            Assert.IsFalse(_dungeon.BossDefeated, "Flag resets with the run.");
            Assert.IsFalse(_dungeon.ServerMarkBossDefeated(), "Not active -> false.");
            var unspawnedGo = new GameObject("UnspawnedDungeon7");
            DungeonManager unspawned = unspawnedGo.AddComponent<DungeonManager>();
            Assert.IsFalse(unspawned.ServerMarkBossDefeated());
            Assert.IsFalse(unspawned.ServerAddTestParticipant(7UL));
            UnityEngine.Object.Destroy(unspawnedGo);
        }
    }
}
