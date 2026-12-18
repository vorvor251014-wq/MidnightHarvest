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
    public class DayNightCycleHostTests
    {
        private const ushort TestPort = 47801;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private NetworkManager _manager;
        private DayNightCycle _cycle;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        private void StartHost(ushort port = TestPort)
        {
            GameObject prefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(prefab, "Missing Resources/Network/DayNightCycle.prefab");
            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.SetSingleton();
            _manager.AddNetworkPrefab(prefab);
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            Assert.IsTrue(_manager.StartHost());
            _cycleGo = UnityEngine.Object.Instantiate(prefab);
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);
            _cycle = _cycleGo.GetComponent<DayNightCycle>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            DayNightCycle leftover = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (leftover != null) UnityEngine.Object.Destroy(leftover.gameObject);
            yield return null;
        }

        [Test]
        public void Prefab_HasNetworkObjectAndCycle_WithDefaultDayDuration()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(prefab, "Missing Resources/Network/DayNightCycle.prefab");
            Assert.IsNotNull(prefab.GetComponent<NetworkObject>());
            DayNightCycle cycle = prefab.GetComponent<DayNightCycle>();
            Assert.IsNotNull(cycle);
            Assert.AreEqual(210f, cycle.DayDurationSeconds, 0.001f);
            Assert.AreEqual(1, cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, cycle.CurrentPhase);
            Assert.IsFalse(cycle.ServerEndNight(), "Unspawned cycle must reject ServerEndNight.");
            Assert.IsFalse(cycle.ServerConfigureDayDuration(5f));
        }

        [UnityTest]
        public IEnumerator Host_SpawnsCycle_StartsDayOne_AndTicksDown()
        {
            StartHost();
            yield return null;
            Assert.IsTrue(_cycle.IsSpawned);
            Assert.IsTrue(_cycle.IsServer);
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(210f, _cycle.DayDurationSeconds, 0.001f);
            float first = _cycle.PhaseRemainingSeconds;
            Assert.LessOrEqual(first, 210f);
            Assert.Greater(first, 200f);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.Less(_cycle.PhaseRemainingSeconds, first - 0.2f, "Day countdown must advance on the server.");
            Assert.Greater(_cycle.PhaseRemainingSeconds, 200f);
        }

        [UnityTest]
        public IEnumerator Host_DayExpires_EntersNightOnce_ThenServerEndNightStartsNextDay()
        {
            StartHost();
            yield return null;
            var changes = new List<DayNightChange>();
            _cycle.PhaseChanged += changes.Add;

            _cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(DayNightClock.Untimed, _cycle.PhaseRemainingSeconds, 0.01f);
            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual(DayNightPhase.Day, changes[0].PreviousPhase);
            Assert.AreEqual(DayNightPhase.Night, changes[0].NewPhase);
            Assert.AreEqual(1, changes[0].DayNumber);

            yield return WaitSeconds(0.3f);
            Assert.AreEqual(DayNightPhase.Night, _cycle.CurrentPhase, "Night must not time out on its own.");
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(1, changes.Count);

            Assert.IsTrue(_cycle.ServerEndNight());
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(2, _cycle.DayNumber);
            Assert.AreEqual(0.4f, _cycle.PhaseRemainingSeconds, 0.05f);
            Assert.AreEqual(2, changes.Count);
            Assert.AreEqual(DayNightPhase.Night, changes[1].PreviousPhase);
            Assert.AreEqual(DayNightPhase.Day, changes[1].NewPhase);
            Assert.AreEqual(2, changes[1].DayNumber);
        }

        [UnityTest]
        public IEnumerator ServerEndNight_DuringDay_IsRejected_NoSkip()
        {
            StartHost();
            yield return null;
            int events = 0;
            _cycle.PhaseChanged += _ => events++;
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.IsFalse(_cycle.ServerEndNight(), "Night cannot be started or skipped into from Day.");
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(0, events);
        }

        [UnityTest]
        public IEnumerator ServerConfigureDayDuration_Clamps_AndRestartsTodaysCountdown()
        {
            StartHost();
            yield return null;
            yield return WaitSeconds(0.2f);
            Assert.Less(_cycle.PhaseRemainingSeconds, 210f);

            Assert.IsTrue(_cycle.ServerConfigureDayDuration(0f));
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, _cycle.DayDurationSeconds, 0.0001f);
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, _cycle.PhaseRemainingSeconds, 0.0001f);

            Assert.IsTrue(_cycle.ServerConfigureDayDuration(999999f));
            Assert.AreEqual(DayNightClock.MaxDayDurationSeconds, _cycle.DayDurationSeconds, 0.0001f);
            Assert.AreEqual(DayNightClock.MaxDayDurationSeconds, _cycle.PhaseRemainingSeconds, 0.0001f);

            Assert.IsTrue(_cycle.ServerConfigureDayDuration(float.NaN));
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.DayDurationSeconds, 0.0001f);

            Assert.IsTrue(_cycle.ServerConfigureDayDuration(5f));
            Assert.AreEqual(5f, _cycle.DayDurationSeconds, 0.0001f);
            Assert.AreEqual(5f, _cycle.PhaseRemainingSeconds, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_Shutdown_DespawnsCycle()
        {
            StartHost();
            yield return null;
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<DayNightCycle>());
            _manager.Shutdown();
            yield return WaitUntil(() => !_manager.IsListening);
            yield return null;
            yield return null;
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DayNightCycle>(), "Stopping the host must remove the cycle object.");
        }
    }
}
