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
    /// <summary>
    /// Plan 6 audio hook tests: AudioDirector bound to DungeonManager and AudioNet (host-side run):
    /// Dungeon snapshot + ambience swap, depth layer by floor, targeted 2D stairs/exit/relic one-shots,
    /// adopt-first-quiet for late join.
    /// </summary>
    public class DungeonAudioTests
    {
        private const ushort TestPort = 47941;

        private GameObject _managerGo;
        private GameObject _cycleGo;
        private GameObject _dungeonGo;
        private GameObject _netGo;
        private GameObject _audioGo;
        private GameObject _directorGo;
        private NetworkManager _manager;
        private DayNightCycle _cycle;
        private DungeonManager _dungeon;
        private AudioNet _net;
        private AudioManager _audio;
        private AudioDirector _director;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private IEnumerator StartHost()
        {
            AudioSettingsStore.ResetAll();
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            GameObject dungeonPrefab = Resources.Load<GameObject>("Network/DungeonManager");
            GameObject audioNetPrefab = Resources.Load<GameObject>("Network/AudioNet");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(cyclePrefab, "Missing Resources/Network/DayNightCycle.prefab");
            Assert.IsNotNull(dungeonPrefab, "Missing Resources/Network/DungeonManager.prefab");
            Assert.IsNotNull(audioNetPrefab, "Missing Resources/Network/AudioNet.prefab");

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
            _manager.AddNetworkPrefab(dungeonPrefab);
            _manager.AddNetworkPrefab(audioNetPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
            _cycle = _cycleGo.GetComponent<DayNightCycle>();
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);

            _dungeonGo = UnityEngine.Object.Instantiate(dungeonPrefab);
            _dungeon = _dungeonGo.GetComponent<DungeonManager>();
            _dungeonGo.GetComponent<NetworkObject>().Spawn(true);

            _netGo = UnityEngine.Object.Instantiate(audioNetPrefab);
            _net = _netGo.GetComponent<AudioNet>();
            _netGo.GetComponent<NetworkObject>().Spawn(true);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _inventory == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _inventory = _player.GetComponent<PlayerInventory>();
                }

                if (_player == null || _inventory == null)
                {
                    yield return null;
                }
            }

            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_inventory, "PlayerInventory missing on NetworkPlayer prefab.");
            yield return WaitUntil(() => _inventory.IsSpawned && _dungeon.BoundCycle == _cycle && AudioNet.Instance == _net, 3f);
            yield return null;

            _audioGo = new GameObject("AudioManagerTest");
            _audioGo.AddComponent<AudioListener>();
            _audio = _audioGo.AddComponent<AudioManager>();
            _directorGo = new GameObject("AudioDirectorTest");
            _director = _directorGo.AddComponent<AudioDirector>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening)
            {
                _manager.Shutdown();
            }

            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_dungeonGo != null) UnityEngine.Object.Destroy(_dungeonGo);
            if (_netGo != null) UnityEngine.Object.Destroy(_netGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_audioGo != null) UnityEngine.Object.Destroy(_audioGo);
            if (_directorGo != null) UnityEngine.Object.Destroy(_directorGo);
            yield return null;
            yield return null;

            DayNightCycle leftoverCycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (leftoverCycle != null) UnityEngine.Object.Destroy(leftoverCycle.gameObject);
            DungeonManager leftoverDungeon = UnityEngine.Object.FindFirstObjectByType<DungeonManager>();
            if (leftoverDungeon != null) UnityEngine.Object.Destroy(leftoverDungeon.gameObject);
            NetworkPlayer leftoverPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            if (leftoverPlayer != null) UnityEngine.Object.Destroy(leftoverPlayer.gameObject);
            yield return null;
            AudioSettingsStore.ResetAll();
            ProceduralSynth.ClearCache();
        }

        [Test]
        public void DepthWeightForFloor_RisesLinearlyToFinale()
        {
            Assert.AreEqual(0f, DungeonAudioBinder.DepthWeightForFloor(0), 0.0001f);
            Assert.AreEqual(0f, DungeonAudioBinder.DepthWeightForFloor(1), 0.0001f);
            Assert.AreEqual(0.25f, DungeonAudioBinder.DepthWeightForFloor(2), 0.0001f);
            Assert.AreEqual(0.5f, DungeonAudioBinder.DepthWeightForFloor(3), 0.0001f);
            Assert.AreEqual(0.75f, DungeonAudioBinder.DepthWeightForFloor(4), 0.0001f);
            Assert.AreEqual(1f, DungeonAudioBinder.DepthWeightForFloor(5), 0.0001f);
            Assert.AreEqual(1f, DungeonAudioBinder.DepthWeightForFloor(6), 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_DungeonState_DrivesAmbienceSnapshotDepth_AndTargetedOneShots()
        {
            yield return StartHost();
            ulong local = _manager.LocalClientId;

            _director.Bind(_cycle);
            yield return null;
            Assert.AreEqual("Day", _director.ActiveSnapshotName);
            _director.Bind(_dungeon);
            yield return null;
            yield return null;

            Assert.IsTrue(_director.DungeonBinder.HasAdopted);
            Assert.IsFalse(_director.InDungeon);
            Assert.AreEqual("Day", _director.ActiveSnapshotName, "Biome adopt before any run must stay on the day state.");
            Assert.AreEqual(0, _director.SfxRequestCount, "Adopting the dungeon manager must be silent.");
            Assert.AreEqual(0, _director.DungeonSfxBroadcastCount);

            // Start the run: snapshot becomes "Dungeon" and no ambience loop is started (one-shots only).
            Assert.IsTrue(_dungeon.ServerStartRun(1, 4242));
            yield return WaitUntil(() => _director.InDungeon, 3f);
            yield return null;
            Assert.IsNull(_director.ActiveAmbienceClip, "No dungeon ambience bed is played (ambience loops disabled).");
            Assert.IsFalse(_director.IsAmbienceActive, "Ambience loops are disabled by design.");
            Assert.AreEqual("Dungeon", _director.ActiveSnapshotName);
            Assert.AreEqual(1, _director.DungeonFloor);
            Assert.AreEqual(0f, _director.DepthLayerWeight, 0.0001f);
            Assert.IsFalse(_director.IsDeepLayerActive, "Floor 1 has no depth layer.");
            Assert.AreEqual(0, _director.SfxRequestCount, "Starting a run must not fire personal one-shots.");
            Assert.AreEqual(0, _director.DungeonSfxBroadcastCount);
            Assert.AreEqual(0, _net.ReceivedCount);

            // Relic pickup: targeted 2D local SFX for the picking client only.
            DungeonRelicEntry relic = default(DungeonRelicEntry);
            bool foundRelic = false;
            for (int i = 0; i < _dungeon.RelicCount; i++)
            {
                DungeonRelicEntry candidate = _dungeon.GetRelic(i);
                if (candidate.Floor == 1 && !candidate.Taken)
                {
                    relic = candidate;
                    foundRelic = true;
                    break;
                }
            }

            Assert.IsTrue(foundRelic, "Floor 1 must have at least one relic for the pickup test.");
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupRelic(relic.RelicId, local));
            yield return WaitUntil(() => _net.ReceivedCount == 1, 2f);
            Assert.AreEqual(SfxId.DngRelicPickup, _net.LastReceived);
            Assert.AreEqual(1, _director.DungeonSfxBroadcastCount);
            Assert.AreEqual(SfxId.DngRelicPickup, _director.LastDungeonSfx);

            // Descend 1 -> 2: stairs-down SFX + depth weight 0.25.
            yield return new WaitForSecondsRealtime(0.12f);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(local));
            yield return WaitUntil(() => _net.ReceivedCount == 2, 2f);
            Assert.AreEqual(SfxId.DngStairsDescend, _net.LastReceived);
            yield return WaitUntil(() => _director.DungeonFloor == 2, 2f);
            Assert.AreEqual(0.25f, _director.DepthLayerWeight, 0.001f, "Depth weight stays tracked logically even without the loop.");
            Assert.IsFalse(_director.IsDeepLayerActive, "Depth layer loop is disabled (no background sound).");
            Assert.AreEqual(0f, _director.DeepLayerVolume, 0.0001f);

            // Descend to floor 5 (finale): weight reaches 1.0 and every descend broadcasts stairs-down.
            int expectedReceived = 2;
            for (int floor = 3; floor <= 5; floor++)
            {
                yield return new WaitForSecondsRealtime(0.12f);
                Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(local));
                expectedReceived++;
                yield return WaitUntil(() => _net.ReceivedCount == expectedReceived, 2f);
                Assert.AreEqual(SfxId.DngStairsDescend, _net.LastReceived);
                yield return WaitUntil(() => _director.DungeonFloor == floor, 2f);
            }

            Assert.AreEqual(1f, _director.DepthLayerWeight, 0.001f);
            Assert.AreEqual("Dungeon", _director.ActiveSnapshotName);

            // Ascend 5 -> 4: stairs-up SFX + weight back to 0.75.
            yield return new WaitForSecondsRealtime(0.12f);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(local));
            yield return WaitUntil(() => _net.ReceivedCount == expectedReceived + 1, 2f);
            Assert.AreEqual(SfxId.DngStairsAscend, _net.LastReceived);
            yield return WaitUntil(() => _director.DungeonFloor == 4, 2f);
            Assert.AreEqual(0.75f, _director.DepthLayerWeight, 0.001f);
            expectedReceived++;

            // Climb back to floor 1 and extract: exit whoosh + run ends -> back to Day ambience/snapshot.
            for (int floor = 3; floor >= 1; floor--)
            {
                yield return new WaitForSecondsRealtime(0.12f);
                Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(local));
                yield return WaitUntil(() => _net.ReceivedCount == expectedReceived + 1, 2f);
                Assert.AreEqual(SfxId.DngStairsAscend, _net.LastReceived);
                yield return WaitUntil(() => _director.DungeonFloor == floor, 2f);
                expectedReceived++;
            }

            yield return new WaitForSecondsRealtime(0.12f);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(local));
            yield return WaitUntil(() => _net.ReceivedCount == expectedReceived + 1, 2f);
            Assert.AreEqual(SfxId.DngExitWhoosh, _net.LastReceived);
            Assert.AreEqual(SfxId.DngExitWhoosh, _director.LastDungeonSfx);

            yield return WaitUntil(() => !_dungeon.IsActive, 3f);
            yield return WaitUntil(() => !_director.InDungeon, 3f);
            yield return null;
            Assert.AreEqual("Day", _director.ActiveSnapshotName, "Run end must return the snapshot to the phase state (Day).");
            Assert.IsNull(_director.ActiveAmbienceClip, "No day ambience bed is started after the run (loops disabled).");
            Assert.AreEqual(0f, _director.DepthLayerWeight, 0.0001f);
            Assert.IsFalse(_director.IsDeepLayerActive, "Depth layer never plays.");
        }

        [UnityTest]
        public IEnumerator BindDuringActiveRun_AdoptsDungeonStateSilently_NoBacklogOneShots()
        {
            yield return StartHost();

            _director.Bind(_cycle);
            yield return null;

            // Run is already active before the director binds to the dungeon manager (late join).
            Assert.IsTrue(_dungeon.ServerStartRun(1, 777));
            yield return null;
            yield return null;
            Assert.IsTrue(_dungeon.IsActive);

            _director.Bind(_dungeon);
            yield return null;
            yield return null;

            Assert.IsTrue(_director.InDungeon, "Late join must adopt the active dungeon state.");
            Assert.IsNull(_director.ActiveAmbienceClip, "No dungeon ambience bed is played (ambience loops disabled).");
            Assert.IsFalse(_director.IsAmbienceActive);
            Assert.AreEqual("Dungeon", _director.ActiveSnapshotName);
            Assert.AreEqual(0, _director.SfxRequestCount, "Adopt-first-quiet: no one-shot backlog on late join.");
            Assert.AreEqual(0, _director.DungeonSfxBroadcastCount);
            Assert.AreEqual(0, _net.ReceivedCount);
        }

        [UnityTest]
        public IEnumerator Host_MeleeAttack_PlaysSwingForMiss_AndSwingPlusHitForPunch()
        {
            yield return StartHost();
            ulong local = _manager.LocalClientId;

            _director.Bind(_cycle);
            _director.Bind(_dungeon);
            yield return null;
            yield return null;

            // Plan 7 hook: MonsterDirector lives on the DungeonManager prefab and is bound automatically.
            Assert.IsNotNull(_director.BoundMonsterDirector, "AudioDirector must bind MonsterDirector.AttackPerformed from the dungeon prefab.");

            Assert.IsTrue(_dungeon.ServerStartRun(1, 9090));
            yield return WaitUntil(() => _director.InDungeon, 3f);
            yield return null;

            // Real server-side melee attack with no monsters in range -> Miss -> swing whoosh only.
            yield return new WaitForSecondsRealtime(0.12f);
            AttackResult miss = _director.BoundMonsterDirector.ServerMeleeAttack(local, Vector3.forward);
            Assert.AreEqual(AttackResult.Miss, miss);
            yield return WaitUntil(() => _net.ReceivedCount == 1, 2f);
            Assert.AreEqual(SfxId.CombatSwing, _net.LastReceived);
            Assert.AreEqual(1, _director.CombatSfxBroadcastCount);
            Assert.AreEqual(SfxId.CombatSwing, _director.LastCombatSfx);
            Assert.AreEqual(0, _director.SfxRequestCount, "Combat feedback is delivered through AudioNet, not the local farm/time path.");

            // Hit outcome (handler path): swing + punch impact both broadcast to the attacking client.
            MethodInfo handler = typeof(AudioDirector).GetMethod("HandleMonsterAttackPerformed", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(handler, "HandleMonsterAttackPerformed handler expected.");
            handler.Invoke(_director, new object[] { local, true });
            yield return WaitUntil(() => _net.ReceivedCount == 3, 2f);
            Assert.AreEqual(SfxId.CombatHit, _net.LastReceived);
            Assert.AreEqual(3, _director.CombatSfxBroadcastCount);
            Assert.AreEqual(SfxId.CombatHit, _director.LastCombatSfx);
        }
    }
}
