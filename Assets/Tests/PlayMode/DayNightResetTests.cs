using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class DayNightResetTests
    {
        private const ushort TestPort = 47931;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private GameObject _hudGo;
        private GameObject _bellGo;
        private GameObject _atmosphereGo;
        private NetworkManager _manager;
        private DayNightCycle _cycle;
        private DayNightHud _hud;
        private DayNightBell _bell;
        private DayNightAtmosphere _atmosphere;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost()
        {
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(cyclePrefab, "Missing Resources/Network/DayNightCycle.prefab");
            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(cyclePrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
            _cycle = _cycleGo.GetComponent<DayNightCycle>();
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);

            _hudGo = new GameObject("DayNightHud");
            _hud = _hudGo.AddComponent<DayNightHud>();
            _bellGo = new GameObject("DayNightBell");
            _bell = _bellGo.AddComponent<DayNightBell>();
            _atmosphereGo = new GameObject("DayNightAtmosphere");
            _atmosphere = _atmosphereGo.AddComponent<DayNightAtmosphere>();
            _atmosphere.TransitionSeconds = 0.05f;
            _hud.Bind(_cycle);
            _bell.Bind(_cycle);
            _atmosphere.Bind(_cycle);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            if (_bellGo != null) UnityEngine.Object.Destroy(_bellGo);
            if (_atmosphereGo != null) UnityEngine.Object.Destroy(_atmosphereGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            foreach (DayNightCycle leftover in UnityEngine.Object.FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
        }

        [Test]
        public void Unspawned_Defaults_And_Rejects()
        {
            var go = new GameObject("UnspawnedCycle");
            DayNightCycle cycle = go.AddComponent<DayNightCycle>();
            Assert.AreEqual(0, cycle.ResetEpoch);
            Assert.IsFalse(cycle.IsPaused);
            Assert.IsFalse(cycle.ServerReset());
            Assert.IsFalse(cycle.ServerSetPaused(true));
            UnityEngine.Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator Host_ServerReset_RestoresDay1_FullDuration_Unpauses_And_BumpsEpoch()
        {
            StartHost();
            yield return null;
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.DayDurationSeconds, 0.01f);
            _cycle.ServerConfigureDayDuration(0.25f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(1, _bell.PlayCount);
            Assert.AreEqual(0f, _atmosphere.Blend, 0.0001f);
            Assert.IsTrue(_cycle.ServerEndNight()); // Day 2 Day, 0.25s duration kept
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _cycle.DayNumber == 2, 3f);
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(3, _bell.PlayCount); // Night(Day1), Day(Day2), Night(Day2)

            Assert.IsTrue(_cycle.ServerReset());
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.PhaseRemainingSeconds, 0.01f);
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.DayDurationSeconds, 0.01f, "Reset restores the prefab day duration.");
            Assert.IsFalse(_cycle.IsPaused);
            Assert.AreEqual(1, _cycle.ResetEpoch);
            Assert.AreEqual(3, _bell.PlayCount, "Reset must be silent: no dawn chime.");
            Assert.AreEqual(1f, _atmosphere.Blend, 0.0001f, "Atmosphere snaps back to Day on StateReset.");
            yield return null;
            Assert.AreEqual("Day 1", _hud.transform.Find("DayNightCanvas/DayNightPanel/DayText").GetComponent<UnityEngine.UI.Text>().text);

            float before = _cycle.PhaseRemainingSeconds;
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.Less(_cycle.PhaseRemainingSeconds, before, "Clock ticks again after reset.");
            Assert.IsTrue(_cycle.ServerReset());
            Assert.AreEqual(2, _cycle.ResetEpoch);
        }

        [UnityTest]
        public IEnumerator Host_ServerSetPaused_StopsCountdown_And_SnapsAtmosphereWithoutBell()
        {
            StartHost();
            yield return null;
            _cycle.ServerConfigureDayDuration(10f);
            yield return new WaitForSecondsRealtime(0.15f);
            float remaining = _cycle.PhaseRemainingSeconds;
            Assert.Less(remaining, 10f);

            Assert.IsTrue(_cycle.ServerSetPaused(true));
            Assert.IsTrue(_cycle.IsPaused);
            float pausedAt = _cycle.PhaseRemainingSeconds;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(pausedAt, _cycle.PhaseRemainingSeconds, 0.0001f, "Paused clock must not count down.");
            Assert.IsTrue(_cycle.ServerSetPaused(true), "Idempotent pause returns true.");

            Assert.IsTrue(_cycle.ServerSetPaused(false));
            Assert.IsFalse(_cycle.IsPaused);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.Less(_cycle.PhaseRemainingSeconds, pausedAt, "Unpaused clock resumes.");

            _cycle.ServerConfigureDayDuration(0.2f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(1, _bell.PlayCount);
            Assert.AreEqual(0f, _atmosphere.Blend, 0.0001f);
            Assert.IsTrue(_cycle.ServerReset());
            Assert.AreEqual(1, _bell.PlayCount, "Silent reset raises no PhaseChanged.");
            Assert.AreEqual(1f, _atmosphere.Blend, 0.0001f);
        }

        [Test]
        public void Replica_Sync_SilentAdoptOnEpochChange_PauseAndNormalTransitions()
        {
            var replica = new DayNightReplica();
            Assert.IsNull(replica.Sync(0, 1, DayNightPhase.Day, 10f, 5f, false), "First sync adopts silently and never advances.");
            Assert.AreEqual(1, replica.DayNumber);
            Assert.AreEqual(10f, replica.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(0, replica.Epoch);
            Assert.IsFalse(replica.LastSyncWasReset, "First sync is an initial adopt, not a reset.");

            Assert.IsNull(replica.Sync(0, 1, DayNightPhase.Day, 10f, 2f, false));
            Assert.AreEqual(8f, replica.PhaseRemainingSeconds, 0.0001f);

            Assert.IsNull(replica.Sync(0, 1, DayNightPhase.Day, 8f, 2f, true), "Paused snapshot never fires an event.");
            Assert.AreEqual(8f, replica.PhaseRemainingSeconds, 0.0001f, "Paused replica must not advance.");

            DayNightChange? toNight = replica.Sync(0, 1, DayNightPhase.Night, DayNightClock.Untimed, 0.1f, false);
            Assert.IsTrue(toNight.HasValue);
            Assert.AreEqual(DayNightPhase.Night, toNight.Value.NewPhase);
            Assert.AreEqual(1, replica.DayNumber);

            // Server reset was at Day 1 with a new epoch: silent adopt, even though phase changed Night -> Day.
            Assert.IsNull(replica.Sync(1, 1, DayNightPhase.Day, 210f, 3f, false));
            Assert.IsTrue(replica.LastSyncWasReset, "Epoch change tells the client-side presenters to resync (StateReset).");
            Assert.AreEqual(1, replica.Epoch);
            Assert.AreEqual(1, replica.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, replica.Phase);
            Assert.AreEqual(210f, replica.PhaseRemainingSeconds, 0.0001f, "Epoch-change sync adopts the snapshot without advancing.");

            Assert.IsNull(replica.Sync(1, 1, DayNightPhase.Day, 205f, 1f, false));
            Assert.IsFalse(replica.LastSyncWasReset, "Only the epoch change counts as a reset.");
            Assert.AreEqual(204f, replica.PhaseRemainingSeconds, 0.0001f);

            DayNightChange? toNightAgain = replica.Sync(1, 1, DayNightPhase.Night, DayNightClock.Untimed, 0.1f, false);
            Assert.IsTrue(toNightAgain.HasValue);
            Assert.AreEqual(DayNightPhase.Night, toNightAgain.Value.NewPhase);
            DayNightChange? toDay = replica.Sync(1, 2, DayNightPhase.Day, 210f, 0f, false);
            Assert.IsTrue(toDay.HasValue);
            Assert.AreEqual(2, toDay.Value.DayNumber);
        }

        [UnityTest]
        public IEnumerator Host_NullClock_IsLazilyRecreated_WithoutException()
        {
            StartHost();
            yield return null;
            yield return null;

            System.Reflection.FieldInfo clockField = typeof(DayNightCycle).GetField("_clock", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(clockField);
            Assert.IsNotNull(clockField.GetValue(_cycle), "A spawned host cycle has a clock after OnNetworkSpawn.");

            clockField.SetValue(_cycle, null);
            yield return null;
            yield return null;
            yield return null;

            Assert.IsNotNull(clockField.GetValue(_cycle), "UpdateServer must lazily recreate a missing clock instead of throwing NRE.");
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
        }
    }
}
