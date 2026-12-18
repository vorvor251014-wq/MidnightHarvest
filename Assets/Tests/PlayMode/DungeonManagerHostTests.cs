using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class DungeonManagerHostTests
    {
        private const ushort TestPort = 47918;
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

        private static float ReadFpcYaw(FirstPersonController fpc)
        {
            FieldInfo field = typeof(FirstPersonController).GetField("_yaw", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "FirstPersonController._yaw field expected.");
            return (float)field.GetValue(fpc);
        }

        private DungeonRelicEntry FirstRelicOnFloor(int floor, params ushort[] excludes)
        {
            for (int i = 0; i < _dungeon.RelicCount; i++)
            {
                DungeonRelicEntry entry = _dungeon.GetRelic(i);
                if (entry.Floor != floor || entry.Taken) continue;
                bool skip = false;
                if (excludes != null)
                {
                    for (int e = 0; e < excludes.Length; e++)
                    {
                        if (excludes[e] == entry.RelicId) { skip = true; break; }
                    }
                }
                if (!skip) return entry;
            }
            Assert.Fail("No available relic on floor " + floor);
            return default(DungeonRelicEntry);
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

        [Test]
        public void Unspawned_RejectsCalls_AndExposesDefaults()
        {
            var go = new GameObject("UnspawnedDungeon");
            DungeonManager dungeon = go.AddComponent<DungeonManager>();
            Assert.IsFalse(dungeon.IsActive);
            Assert.AreEqual(0, dungeon.RunDay);
            Assert.AreEqual(0, dungeon.RunSeed);
            Assert.AreEqual(0, dungeon.PlayerCount);
            Assert.AreEqual(0, dungeon.RelicCount);
            Assert.IsNull(dungeon.BoundCycle);
            Assert.IsNull(dungeon.BoundEconomy);
            Assert.AreEqual(DungeonPlayerStatus.None, dungeon.LocalPlayerStatus);
            Assert.AreEqual(0, dungeon.LocalFloor);
            Assert.AreEqual(DungeonRules.SeedForDay(1), dungeon.EffectiveSeedForDay(1));
            dungeon.ConfigureServer(4242);
            Assert.AreEqual(4242, dungeon.EffectiveSeedForDay(1));
            dungeon.ConfigureServer(-5);
            Assert.AreEqual(DungeonRules.SeedForDay(2), dungeon.EffectiveSeedForDay(2));

            Assert.IsFalse(dungeon.ServerStartRun(1, 1));
            Assert.IsFalse(dungeon.ServerEndRun());
            Assert.AreEqual(DungeonActionResult.NotServer, dungeon.ServerDescend(0));
            Assert.AreEqual(DungeonActionResult.NotServer, dungeon.ServerAscend(0));
            Assert.AreEqual(DungeonActionResult.NotServer, dungeon.ServerExtract(0));
            Assert.AreEqual(DungeonActionResult.NotServer, dungeon.ServerMarkDead(0));
            Assert.AreEqual(DungeonActionResult.NotServer, dungeon.ServerPickupRelic(0, 0));
            Assert.AreEqual(DungeonActionResult.NotServer, dungeon.ServerSellRelics(0));
            dungeon.RequestDescend();
            dungeon.RequestAscend();
            dungeon.RequestExtract();
            dungeon.RequestPickupRelic(0);
            dungeon.RequestSellRelics();
            dungeon.BindCycle(null);
            dungeon.BindEconomy(null);
            bool playerFound = dungeon.TryGetPlayer(0, out DungeonPlayerEntry playerEntry);
            Assert.IsFalse(playerFound);
            Assert.AreEqual(DungeonPlayerStatus.None, playerEntry.Status);
            Assert.IsFalse(dungeon.TryGetRelic(0, out DungeonRelicEntry relicEntry));
            Assert.IsFalse(relicEntry.Taken);
            UnityEngine.Object.DestroyImmediate(go);
        }

        [Test]
        public void Agent_Unspawned_TeleportIsIgnored()
        {
            var go = new GameObject("UnspawnedAgent");
            go.transform.position = new Vector3(1f, 2f, 3f);
            DungeonAgent agent = go.AddComponent<DungeonAgent>();
            Assert.IsFalse(agent.ServerTeleportTo(new Vector3(10f, 0f, 10f), 90f));
            Assert.AreEqual(new Vector3(1f, 2f, 3f), go.transform.position);
            Assert.AreEqual(0, agent.TeleportCount);
            UnityEngine.Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator Host_DayToNight_StartsRun_TeleportsPlayers_AndSetsInDungeon()
        {
            yield return StartHost();
            Assert.IsFalse(_dungeon.IsActive);
            Assert.IsFalse(_economy.InDungeon);
            int startedCount = 0;
            int startedDay = -1;
            int startedSeed = -1;
            _dungeon.RunStarted += (day, seed) => { startedCount++; startedDay = day; startedSeed = seed; };

            yield return EnterNight();

            Assert.IsTrue(_dungeon.IsActive);
            Assert.AreEqual(1, _dungeon.RunDay);
            Assert.AreEqual(DungeonRules.SeedForDay(1), _dungeon.RunSeed);
            Assert.AreEqual(1, startedCount);
            Assert.AreEqual(1, startedDay);
            Assert.AreEqual(DungeonRules.SeedForDay(1), startedSeed);
            Assert.IsTrue(_economy.InDungeon, "Entering the dungeon opens the special-money wallet.");
            Assert.IsTrue(_dungeon.TryGetPlayer(_manager.LocalClientId, out DungeonPlayerEntry entry));
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, entry.Status);
            Assert.AreEqual(1, entry.Floor);
            Assert.AreEqual(1, _dungeon.PlayerCount);
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);
            Assert.AreEqual(1, _dungeon.LocalFloor);
            Assert.AreEqual(1, _cycle.DayNumber, "Night is untimed and stays on the same day number.");

            DungeonFloorLayout floor1 = DungeonGenerator.GenerateFloor(_dungeon.RunSeed, 1);
            Vector3 spawn = DungeonRules.StartSpawnPosition(floor1);
            Assert.Less(FlatDistance(_player.transform.position, spawn), 0.75f, "Player must be teleported to floor 1's spawn.");
            Assert.GreaterOrEqual(_agent.TeleportCount, 1);
            AssertSameXZ(spawn, _agent.LastTeleportPosition);
            Assert.AreEqual(DungeonRules.SpawnYaw, _agent.LastTeleportYaw, 0.01f);

            int expectedRelics = 0;
            for (int floor = 1; floor <= 4; floor++)
            {
                DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(_dungeon.RunSeed, floor);
                for (int i = 0; i < layout.CellCount; i++) expectedRelics += DungeonRules.RelicSpotsForKind(layout.GetCell(i).Kind);
            }
            Assert.AreEqual(expectedRelics, _dungeon.RelicCount);
            Assert.AreEqual(24, expectedRelics);
            for (int i = 0; i < _dungeon.RelicCount; i++)
            {
                DungeonRelicEntry relic = _dungeon.GetRelic(i);
                Assert.AreEqual(i, relic.RelicId);
                Assert.That(relic.Floor, Is.InRange(1, 4));
                Assert.IsFalse(relic.Taken);
                Assert.IsTrue(_dungeon.TryGetRelic(relic.RelicId, out DungeonRelicEntry found));
                Assert.AreEqual(relic, found);
            }
            Assert.IsFalse(_dungeon.IsRelicTaken(0));
        }

        [UnityTest]
        public IEnumerator Host_DescendAscend_MovesFloors_AndTeleportsWithinEachFloor()
        {
            yield return StartHost();
            ulong host = _manager.LocalClientId;
            Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerDescend(host));
            Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerAscend(host));
            Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerExtract(host));
            Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerPickupRelic(0, host));
            Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerSellRelics(host));
            Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerMarkDead(host));

            yield return EnterNight();
            int seed = _dungeon.RunSeed;
            Assert.AreEqual(DungeonActionResult.NoParticipant, _dungeon.ServerDescend(12345));
            Assert.AreEqual(DungeonActionResult.NoParticipant, _dungeon.ServerAscend(12345));
            Assert.AreEqual(1, _dungeon.LocalFloor);

            for (int floor = 2; floor <= 5; floor++)
            {
                Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
                Assert.AreEqual(floor, _dungeon.LocalFloor);
                DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(seed, floor);
                AssertSameXZ(DungeonRules.StartSpawnPosition(layout), _agent.LastTeleportPosition);
                if (floor == 5) Assert.AreEqual(DungeonRoomKind.Finale, layout.GetCell(0).Kind);
            }
            Assert.AreEqual(DungeonRoomKind.Finale, DungeonGenerator.GenerateFloor(seed, 5).GetCell(0).Kind);
            Assert.AreEqual(DungeonActionResult.AtBottom, _dungeon.ServerDescend(host));
            Assert.AreEqual(5, _dungeon.LocalFloor);
            int teleports = _agent.TeleportCount;

            for (int floor = 4; floor >= 1; floor--)
            {
                Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(host));
                Assert.AreEqual(floor, _dungeon.LocalFloor);
                DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(seed, floor);
                AssertSameXZ(DungeonRules.StairsReturnPosition(layout), _agent.LastTeleportPosition);
            }
            Assert.AreEqual(DungeonActionResult.AtTop, _dungeon.ServerAscend(host));
            Assert.AreEqual(1, _dungeon.LocalFloor);
            Assert.AreEqual(teleports + 4, _agent.TeleportCount);
            Assert.IsTrue(_dungeon.IsActive, "Moving between floors never ends the night.");
        }

        [UnityTest]
        public IEnumerator Host_PickupRelic_ValidatesFloor_Taken_AndWeight()
        {
            yield return StartHost();
            ulong host = _manager.LocalClientId;
            yield return EnterNight();

            DungeonRelicEntry first = FirstRelicOnFloor(1);
            Assert.AreEqual(DungeonActionResult.InvalidRelic, _dungeon.ServerPickupRelic(9999, host));
            Assert.AreEqual(DungeonActionResult.NoParticipant, _dungeon.ServerPickupRelic(first.RelicId, 777));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.AreEqual(DungeonActionResult.NotOnFloor, _dungeon.ServerPickupRelic(first.RelicId, host));
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(host));

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade)); // 40 - 25 = 15, capacity 15
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(30));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuyWithSpecialMoney(ShopOfferKind.Gear, "storm_staff")); // 8 kg
            Assert.AreEqual(8f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(15f, _inventory.Capacity, 0.0001f);

            var picked = new ushort[4];
            int relicEvents = 0;
            _dungeon.RelicTaken += (relicId, clientId) => { if (clientId == host) relicEvents++; };
            for (int i = 0; i < 4; i++)
            {
                DungeonRelicEntry relic = FirstRelicOnFloor(1, picked);
                Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupRelic(relic.RelicId, host), "Pickup " + i);
                picked[i] = relic.RelicId;
                Assert.IsTrue(_dungeon.IsRelicTaken(relic.RelicId));
                Assert.IsTrue(_dungeon.TryGetRelic(relic.RelicId, out DungeonRelicEntry after));
                Assert.IsTrue(after.Taken);
            }
            Assert.AreEqual(4, relicEvents);
            Assert.AreEqual(4, _inventory.RelicCount);
            Assert.AreEqual(120, _inventory.RelicValue);
            Assert.AreEqual(14f, _inventory.Weight, 0.0001f, "8 kg staff + 4 x 1.5 kg relics.");

            DungeonRelicEntry last = FirstRelicOnFloor(1, picked);
            Assert.AreEqual(DungeonActionResult.TooHeavy, _dungeon.ServerPickupRelic(last.RelicId, host)); // 15.5 > 15
            Assert.AreEqual(4, _inventory.RelicCount);
            Assert.IsFalse(_dungeon.IsRelicTaken(last.RelicId));
            Assert.AreEqual(DungeonActionResult.RelicTaken, _dungeon.ServerPickupRelic(picked[0], host));
            Assert.AreEqual(4, _inventory.RelicCount);
        }

        [UnityTest]
        public IEnumerator Host_SellRelics_AddsSpecialMoney_OnFloor1Only()
        {
            yield return StartHost();
            ulong host = _manager.LocalClientId;
            yield return EnterNight();

            Assert.AreEqual(DungeonActionResult.NoRelics, _dungeon.ServerSellRelics(host));
            DungeonRelicEntry r1 = FirstRelicOnFloor(1);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupRelic(r1.RelicId, host));
            DungeonRelicEntry r2 = FirstRelicOnFloor(1, r1.RelicId);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupRelic(r2.RelicId, host));
            Assert.AreEqual(2, _inventory.RelicCount);
            Assert.AreEqual(60, _inventory.RelicValue);
            Assert.AreEqual(0, _economy.SpecialMoney);

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.AreEqual(DungeonActionResult.NotOnFloor, _dungeon.ServerSellRelics(host));
            Assert.AreEqual(0, _economy.SpecialMoney);
            Assert.AreEqual(2, _inventory.RelicCount);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(host));

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerSellRelics(host));
            Assert.AreEqual(60, _economy.SpecialMoney);
            Assert.AreEqual(40, _economy.Money, "Relic sales pay special money, not normal money.");
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(0, _inventory.RelicValue);
            Assert.AreEqual(DungeonActionResult.NoRelics, _dungeon.ServerSellRelics(host));
            Assert.AreEqual(60, _economy.SpecialMoney);

            DungeonRelicEntry r3 = FirstRelicOnFloor(1, r1.RelicId, r2.RelicId);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupRelic(r3.RelicId, host));
            _economy.ServerAdvanceDay(50);
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(DungeonActionResult.GameOver, _dungeon.ServerSellRelics(host));
            Assert.AreEqual(1, _inventory.RelicCount, "A failed sale keeps the relics.");
            Assert.AreEqual(60, _economy.SpecialMoney);
        }

        [UnityTest]
        public IEnumerator Host_Extract_RequiresFloor1_AndEndsNightWhenAllOut()
        {
            yield return StartHost();
            ulong host = _manager.LocalClientId;
            yield return EnterNight();
            int ended = 0;
            _dungeon.RunEnded += () => ended++;
            Assert.AreEqual(DungeonActionResult.NoParticipant, _dungeon.ServerExtract(444));

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.AreEqual(DungeonActionResult.NotOnFloor, _dungeon.ServerExtract(host));
            Assert.AreEqual(DayNightPhase.Night, _cycle.CurrentPhase);
            Assert.IsTrue(_dungeon.IsActive);
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(host));
            yield return null;
            yield return null;
            Assert.AreEqual(DayNightPhase.Night, _cycle.CurrentPhase, "Night stays active while someone is still inside.");
            Assert.AreEqual(0, ended);

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(host));
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase, "The last player leaving ends the night.");
            Assert.AreEqual(2, _cycle.DayNumber);
            Assert.IsFalse(_dungeon.IsActive);
            Assert.AreEqual(1, ended, "RunEnded fires exactly once.");
            Assert.IsFalse(_economy.InDungeon);
            Assert.AreEqual(0, _dungeon.PlayerCount);
            Assert.AreEqual(0, _dungeon.RelicCount);
            Assert.AreEqual(DungeonPlayerStatus.None, _dungeon.LocalPlayerStatus);
            Assert.AreEqual(0, _dungeon.LocalFloor);
            AssertSameXZ(PlayerSlots.SpawnPosition(0), _agent.LastTeleportPosition);
            Assert.AreEqual(DungeonRules.HomeSpawnYaw(0), _agent.LastTeleportYaw, 0.01f);
            Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerExtract(host));
            Assert.AreEqual(1, ended);

            // The next night starts a fresh day-seeded run.
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _dungeon.IsActive, 5f);
            Assert.AreEqual(2, _dungeon.RunDay);
            Assert.AreEqual(DungeonRules.SeedForDay(2), _dungeon.RunSeed);
            Assert.IsTrue(_economy.InDungeon);
            Assert.AreEqual(1, ended, "Starting a new run does not fire RunEnded.");
        }

        [UnityTest]
        public IEnumerator Host_MarkDead_SoloPlayer_BecomesBody_AndWipes()
        {
            yield return StartHost();
            ulong host = _manager.LocalClientId;
            yield return EnterNight();
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.AreEqual(3, _dungeon.LocalFloor);
            int ended = 0;
            _dungeon.RunEnded += () => ended++;

            Assert.AreEqual(DungeonActionResult.NoParticipant, _dungeon.ServerMarkDead(987));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
            Assert.IsTrue(_economy.IsGameOver, "Solo death is an automatic wipe.");
            Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
            Assert.AreEqual(DayNightPhase.Night, _cycle.CurrentPhase, "Without a lobby the night does not advance.");
            Assert.IsFalse(_dungeon.IsActive);
            Assert.IsFalse(_economy.InDungeon);
            Assert.AreEqual(1, ended);
            Assert.AreEqual(0, _dungeon.PlayerCount);
            AssertSameXZ(PlayerSlots.SpawnPosition(0), _agent.LastTeleportPosition, 0.01f);
            Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerMarkDead(host));
        }

        [UnityTest]
        public IEnumerator Host_ExternalEndNight_CleansUpRun()
        {
            yield return StartHost();
            ulong host = _manager.LocalClientId;
            yield return EnterNight();
            int ended = 0;
            _dungeon.RunEnded += () => ended++;
            DungeonRelicEntry relic = FirstRelicOnFloor(1);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupRelic(relic.RelicId, host));

            Assert.IsTrue(_cycle.ServerEndNight());
            Assert.AreEqual(2, _cycle.DayNumber);
            _cycle.ServerConfigureDayDuration(10f);
            Assert.IsFalse(_dungeon.IsActive);
            Assert.AreEqual(1, ended);
            Assert.IsFalse(_economy.InDungeon);
            Assert.AreEqual(0, _dungeon.PlayerCount);
            Assert.AreEqual(0, _dungeon.RelicCount);
            AssertSameXZ(PlayerSlots.SpawnPosition(0), _agent.LastTeleportPosition, 0.01f);
            Assert.AreEqual(DungeonPlayerStatus.None, _dungeon.LocalPlayerStatus);
        }

        [UnityTest]
        public IEnumerator Host_GameOver_SkipsStartingRun()
        {
            yield return StartHost();
            _economy.ServerAdvanceDay(50);
            Assert.IsTrue(_economy.IsGameOver);
            int started = 0;
            _dungeon.RunStarted += (day, seed) => started++;
            _cycle.ServerConfigureDayDuration(0.3f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 4f);
            yield return null;
            yield return null;
            Assert.IsFalse(_dungeon.IsActive);
            Assert.AreEqual(0, started, "A game-over run does not enter the dungeon.");
            Assert.IsFalse(_economy.InDungeon);
            Assert.AreEqual(DungeonPlayerStatus.None, _dungeon.LocalPlayerStatus);
            Assert.AreEqual(0, _agent.TeleportCount);
        }

        [UnityTest]
        public IEnumerator Host_GameOverRestartDuringNight_StartsRecoveryRun()
        {
            yield return StartHost();
            _economy.ServerAdvanceDay(50);
            Assert.IsTrue(_economy.IsGameOver);
            _cycle.ServerConfigureDayDuration(0.3f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 4f);
            yield return null;
            yield return null;
            Assert.IsFalse(_dungeon.IsActive, "No dungeon starts while the run is game over.");

            Assert.IsTrue(_economy.ServerRestartRun());
            yield return WaitUntil(() => _dungeon.IsActive, 3f);
            Assert.IsTrue(_economy.InDungeon, "The recovery run opens the special-money wallet again.");
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);
            Assert.AreEqual(1, _dungeon.LocalFloor);

            ulong host = _manager.LocalClientId;
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(host));
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase, "The recovery run can end the night normally.");
            Assert.AreEqual(2, _cycle.DayNumber);
            _cycle.ServerConfigureDayDuration(10f);
            Assert.IsFalse(_economy.IsGameOver);
        }

        [UnityTest]
        public IEnumerator Host_Teleport_SyncsFirstPersonLookYaw()
        {
            yield return StartHost();
            FirstPersonController fpc = _player.GetComponent<FirstPersonController>();
            Assert.IsNotNull(fpc);
            Assert.AreEqual(0f, ReadFpcYaw(fpc), 0.5f, "Fresh host player faces the prefab's identity rotation.");
            yield return EnterNight();
            Assert.AreEqual(DungeonRules.SpawnYaw, ReadFpcYaw(fpc), 0.5f, "Dungeon arrival syncs the cached look yaw.");

            ulong host = _manager.LocalClientId;
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(host));
            _cycle.ServerConfigureDayDuration(10f);
            Assert.AreEqual(DungeonRules.HomeSpawnYaw(0), _player.transform.eulerAngles.y, 0.5f);
            Assert.AreEqual(DungeonRules.HomeSpawnYaw(0), ReadFpcYaw(fpc), 0.5f, "Extracting home syncs the cached look yaw to the home rotation.");
        }

        [UnityTest]
        public IEnumerator Host_SeedOverride_And_ShutdownDespawnsDungeon()
        {
            yield return StartHost(forcedSeed: 4242);
            yield return EnterNight();
            Assert.AreEqual(4242, _dungeon.RunSeed);
            Assert.AreEqual(1, _dungeon.RunDay);
            Assert.IsTrue(_dungeon.IsActive);

            _manager.Shutdown();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (_manager.IsListening && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            yield return null;
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DungeonManager>());
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DungeonAgent>());
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DayNightCycle>());
        }

        [UnityTest]
        public IEnumerator Agent_TeleportWithoutFloorBelow_HoldsController_UntilSupportAppears()
        {
            yield return StartHost();
            CharacterController controller = _player.GetComponent<CharacterController>();
            Assert.IsTrue(controller.enabled, "Host controller starts enabled.");

            // Far below the test floor: no collider below the destination (run view not built yet).
            Vector3 inVoid = new Vector3(0f, -100f, 0f);
            _agent.ApplyTeleport(inVoid, 0f);
            Assert.IsTrue(_agent.IsHoldingController, "Controller must stay held while no floor exists below the teleport.");
            Assert.IsFalse(controller.enabled, "CharacterController stays disabled during the hold so gravity cannot pull the player through.");
            yield return null;
            yield return null;
            Assert.IsTrue(_agent.IsHoldingController, "Still held while no support exists.");
            Assert.AreEqual(inVoid.y, _player.transform.position.y, 1.0f, "Player does not fall while the controller is held.");

            // The floor arrives late (what DungeonRunView does after the teleport on a remote client).
            GameObject lateFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lateFloor.name = "LateFloor";
            lateFloor.transform.position = new Vector3(0f, -100.75f, 0f);
            lateFloor.transform.localScale = new Vector3(10f, 0.5f, 10f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.IsFalse(_agent.IsHoldingController, "Hold releases once support exists below.");
            Assert.IsTrue(controller.enabled, "Controller is re-enabled after the floor exists.");
            UnityEngine.Object.Destroy(lateFloor);
        }

        [UnityTest]
        public IEnumerator Agent_HoldTimeout_ReleasesController_WhenNoFloorEverAppears()
        {
            yield return StartHost();
            CharacterController controller = _player.GetComponent<CharacterController>();
            _agent.ApplyTeleport(new Vector3(0f, -300f, 0f), 0f);
            Assert.IsTrue(_agent.IsHoldingController);
            FieldInfo timerField = typeof(DungeonAgent).GetField("_holdTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(timerField, "DungeonAgent._holdTimer field expected.");
            timerField.SetValue(_agent, DungeonAgent.HoldMaxSeconds + 0.01f);
            yield return null;
            Assert.IsFalse(_agent.IsHoldingController, "Timeout releases the hold as a fail-safe.");
            Assert.IsTrue(controller.enabled);
        }

        [UnityTest]
        public IEnumerator Host_InDungeon_FarBelowFloors_FallsBackToFloorStartSpawn()
        {
            yield return StartHost();
            yield return EnterNight();
            Assert.IsTrue(_dungeon.IsActive);
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);
            int teleportsBefore = _agent.TeleportCount;

            // Simulate the player having fallen through the floor far below the dungeon.
            CharacterController controller = _player.GetComponent<CharacterController>();
            controller.enabled = false;
            _player.transform.position = new Vector3(300f, -40f, -3f);
            Physics.SyncTransforms();
            controller.enabled = true;
            float deadline = Time.realtimeSinceStartup + 3f;
            while (_agent.FallRecoveryCount == 0 && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;

            Assert.AreEqual(1, _agent.FallRecoveryCount, "Fall recovery triggers once when far below the floors.");
            Assert.GreaterOrEqual(_agent.TeleportCount, teleportsBefore + 1);
            Vector3 expected = DungeonRules.StartSpawnPosition(DungeonGenerator.GenerateFloor(_dungeon.RunSeed, _dungeon.LocalFloor));
            Assert.AreEqual(expected.x, _player.transform.position.x, 0.05f);
            Assert.AreEqual(expected.z, _player.transform.position.z, 0.05f);
            Assert.Greater(_player.transform.position.y, -1f, "Player is back at floor level.");
        }
    }
}

