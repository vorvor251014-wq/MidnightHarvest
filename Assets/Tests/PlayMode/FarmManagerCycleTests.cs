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
    public class FarmManagerCycleTests
    {
        private const ushort TestPort = 47822;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _cycleGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private DayNightCycle _cycle;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost()
        {
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(cyclePrefab, "Missing Resources/Network/DayNightCycle.prefab");
            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(cyclePrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());
        }

        private void SpawnFarm()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/FarmManager");
            _farmGo = UnityEngine.Object.Instantiate(prefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);
        }

        private IEnumerator SpawnCycle()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/DayNightCycle");
            _cycleGo = UnityEngine.Object.Instantiate(prefab);
            _cycle = _cycleGo.GetComponent<DayNightCycle>();
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            DayNightCycle leftoverCycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (leftoverCycle != null) UnityEngine.Object.Destroy(leftoverCycle.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_LateBind_DoesNotGrowOrRefill_AndOvernightGrowsOnNightToDay()
        {
            StartHost();
            SpawnFarm();
            yield return null;
            Assert.IsNull(_farm.BoundCycle, "No cycle exists yet, so the farm has nothing to bind.");
            Assert.IsTrue(_farm.IsFarmOpen);
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(9, _farm.SeedStock);

            yield return SpawnCycle();
            yield return WaitUntil(() => _farm.BoundCycle == _cycle, 3f);
            Assert.AreSame(_cycle, _farm.BoundCycle, "FarmManager must find the spawned DayNightCycle on its own.");
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage, "Binding to the cycle must not grow plots.");
            Assert.AreEqual(9, _farm.SeedStock, "Binding to the cycle must not refill seeds.");
            Assert.AreEqual(2, _farm.FertilizerStock);

            _farm.BindCycle(_cycle); // idempotent
            _cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return null;
            Assert.IsFalse(_farm.IsFarmOpen);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage, "Night itself must not ripen crops.");

            _cycle.ServerConfigureDayDuration(10f);
            Assert.IsTrue(_cycle.ServerEndNight());
            yield return null;
            Assert.IsTrue(_farm.IsFarmOpen);
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, false), _farm.GetPlot(0));
            Assert.AreEqual(10, _farm.SeedStock, "NightToDay tops up the daily placeholder supplies.");
            Assert.AreEqual(2, _farm.FertilizerStock);
        }

        [UnityTest]
        public IEnumerator Host_NightClosesFarm_RejectsAllActions_AndReopensNextDay()
        {
            StartHost();
            yield return SpawnCycle();
            SpawnFarm();
            yield return null;
            yield return WaitUntil(() => _farm.BoundCycle == _cycle, 3f);
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow -> Seeded, seeds 9
            _cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return null;

            Assert.IsFalse(_farm.IsFarmOpen);
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerInteract(0, actor));
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerApplyAction(0, FarmAction.Water, actor));
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerApplyAction(0, FarmAction.Sow, actor));
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Seeded, false), _farm.GetPlot(0), "Closed-farm actions must not change plots.");
            Assert.AreEqual(9, _farm.SeedStock);
            Assert.AreEqual(0, _farm.RiceStock);

            _cycle.ServerConfigureDayDuration(10f);
            Assert.IsTrue(_cycle.ServerEndNight());
            yield return null;
            Assert.IsTrue(_farm.IsFarmOpen);
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor));
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Watered, false), _farm.GetPlot(0));
        }

        [UnityTest]
        public IEnumerator Host_NightToDay_GrowsOnlyWateredPlots_AndTopsUpSupplies()
        {
            StartHost();
            yield return SpawnCycle();
            SpawnFarm();
            yield return null;
            yield return WaitUntil(() => _farm.BoundCycle == _cycle, 3f);
            ulong actor = _manager.LocalClientId;

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // plot 0: sow + water -> ripens overnight
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // plot 1: sown only -> stays seeded
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(2, actor)); // plot 2: fertilized today -> stays fertilized
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(2, actor));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(2, actor));
            Assert.AreEqual(7, _farm.SeedStock);
            Assert.AreEqual(1, _farm.FertilizerStock);

            var changes = new List<FarmPlotChange>();
            _farm.PlotChanged += changes.Add;

            _cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            _cycle.ServerConfigureDayDuration(10f);
            Assert.IsTrue(_cycle.ServerEndNight());
            yield return null;

            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, false), _farm.GetPlot(0));
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Seeded, false), _farm.GetPlot(1));
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, true), _farm.GetPlot(2));
            for (int i = 3; i < 16; i++) Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(i), "Untouched plot " + i + " stays empty.");
            Assert.AreEqual(10, _farm.SeedStock, "Daily placeholder seed supply tops up at the start of the new day.");
            Assert.AreEqual(2, _farm.FertilizerStock);
            Assert.AreEqual(1, changes.Count, "Only the watered plot changes overnight.");
            Assert.AreEqual(0, changes[0].PlotIndex);
            Assert.AreEqual(FarmAction.None, changes[0].Action);
            Assert.AreEqual(FarmPlotChange.EnvironmentActor, changes[0].ActorClientId);
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, false), changes[0].Current);
        }
    }
}

