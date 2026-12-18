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
    public class FarmManagerHostTests
    {
        private const ushort TestPort = 47821;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private NetworkManager _manager;
        private FarmManager _farm;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(
            int plotCount = FarmRules.DefaultPlotCount,
            bool supplySeeds = true,
            bool supplyFertilizer = true,
            int seedSupply = FarmRules.TemporaryDailySeedSupply,
            int fertilizerSupply = FarmRules.TemporaryDailyFertilizerSupply)
        {
            GameObject prefab = Resources.Load<GameObject>("Network/FarmManager");
            Assert.IsNotNull(prefab, "Missing Resources/Network/FarmManager.prefab");
            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(prefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());
            _farmGo = UnityEngine.Object.Instantiate(prefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(plotCount, supplySeeds, supplyFertilizer, seedSupply, fertilizerSupply);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            FarmManager leftover = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftover != null) UnityEngine.Object.Destroy(leftover.gameObject);
            yield return null;
        }

        [Test]
        public void Prefab_HasNetworkObjectAndFarmManager_WithDefaultPlotCount()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/FarmManager");
            Assert.IsNotNull(prefab, "Missing Resources/Network/FarmManager.prefab");
            NetworkObject networkObject = prefab.GetComponent<NetworkObject>();
            Assert.IsNotNull(networkObject);
            Assert.AreNotEqual(0u, networkObject.PrefabIdHash, "NetworkObject prefab hash must be non-zero.");
            FarmManager farm = prefab.GetComponent<FarmManager>();
            Assert.IsNotNull(farm);
            Assert.AreEqual(184, farm.PlotCount);
            Assert.AreEqual(0, farm.SeedStock, "Unspawned prefab component has no replicated stock yet.");
            Assert.AreEqual(0, farm.FertilizerStock);
            Assert.AreEqual(0, farm.RiceStock);
            Assert.IsTrue(farm.IsFarmOpen);
            Assert.IsNull(farm.BoundCycle);
            Assert.AreEqual(FarmActionResult.NotServer, farm.ServerInteract(0, 0), "Unspawned farm must reject interactions.");
            Assert.AreEqual(FarmActionResult.NotServer, farm.ServerApplyAction(0, FarmAction.Sow, 0));
            Assert.AreEqual(0, farm.ServerStartNewDay());
            Assert.IsFalse(farm.ServerAddSeeds(1));
            Assert.IsFalse(farm.ServerAddFertilizer(1));
            Assert.IsFalse(farm.ServerTakeRice(1));
        }

        [UnityTest]
        public IEnumerator Host_Spawn_InitializesEmptyPlots_AndTemporarySupplies()
        {
            StartHost();
            yield return null;
            Assert.AreEqual(184, _farm.PlotCount);
            for (int i = 0; i < 184; i++)
            {
                Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(i), "Plot " + i + " must start empty.");
            }

            Assert.AreEqual(10, _farm.SeedStock, "Owner feedback: new runs start with 10 seeds.");
            Assert.AreEqual(2, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock);
            Assert.IsTrue(_farm.IsFarmOpen);
            Assert.IsNull(_farm.BoundCycle);
        }

        [UnityTest]
        public IEnumerator Host_SowWaterGrowHarvest_FullCycle_AddsRice()
        {
            StartHost();
            yield return null;
            var changes = new List<FarmPlotChange>();
            var harvests = new List<FarmHarvest>();
            _farm.PlotChanged += changes.Add;
            _farm.Harvested += harvests.Add;
            ulong actor = _manager.LocalClientId;

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor));
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Seeded, false), _farm.GetPlot(0));
            Assert.AreEqual(9, _farm.SeedStock);

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor));
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Watered, false), _farm.GetPlot(0));
            Assert.AreEqual(FarmActionResult.WrongStage, _farm.ServerApplyAction(0, FarmAction.Harvest, actor), "Grown-only harvest must be rejected on a watered plot.");
            Assert.AreEqual(0, _farm.RiceStock);

            Assert.AreEqual(1, _farm.ServerStartNewDay(), "Only the watered plot ripens overnight.");
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, false), _farm.GetPlot(0));
            Assert.AreEqual(10, _farm.SeedStock, "Daily placeholder seeds top up to at least 10.");
            Assert.AreEqual(2, _farm.FertilizerStock);
            Assert.AreEqual(0, harvests.Count);

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor));
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(0));
            Assert.AreEqual(4, _farm.RiceStock);
            Assert.AreEqual(1, harvests.Count);
            Assert.AreEqual(0, harvests[0].PlotIndex);
            Assert.AreEqual(actor, harvests[0].ActorClientId);
            Assert.AreEqual(4, harvests[0].Amount);
            Assert.IsFalse(harvests[0].Fertilized);

            Assert.AreEqual(4, changes.Count, "Sow, Water, overnight growth, Harvest.");
            Assert.AreEqual(FarmAction.Sow, changes[0].Action);
            Assert.AreEqual(FarmAction.Water, changes[1].Action);
            Assert.AreEqual(FarmAction.None, changes[2].Action);
            Assert.AreEqual(FarmPlotChange.EnvironmentActor, changes[2].ActorClientId);
            Assert.AreEqual(FarmAction.Harvest, changes[3].Action);
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, false), changes[3].Previous);
            Assert.AreEqual(FarmPlotState.Empty, changes[3].Current);
        }

        [UnityTest]
        public IEnumerator Host_Fertilize_GrowsImmediately_AndYieldsSix()
        {
            StartHost();
            yield return null;
            var harvests = new List<FarmHarvest>();
            _farm.Harvested += harvests.Add;
            ulong actor = _manager.LocalClientId;

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(2, actor)); // sow
            Assert.AreEqual(9, _farm.SeedStock);
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(2, actor)); // water
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(2, actor)); // fertilize
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, true), _farm.GetPlot(2));
            Assert.AreEqual(1, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock, "Fertilizing grows the crop today without harvesting it.");
            Assert.AreEqual(FarmActionResult.WrongStage, _farm.ServerApplyAction(2, FarmAction.Fertilize, actor), "Fertilizing a grown plot again is rejected.");

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(2, actor)); // harvest
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(2));
            Assert.AreEqual(6, _farm.RiceStock, "Fertilized harvest yields 4 * 1.5 = 6.");
            Assert.AreEqual(1, _farm.FertilizerStock);
            Assert.AreEqual(1, harvests.Count);
            Assert.AreEqual(6, harvests[0].Amount);
            Assert.IsTrue(harvests[0].Fertilized);
            Assert.AreEqual(2, harvests[0].PlotIndex);
            Assert.AreEqual(actor, harvests[0].ActorClientId);
        }

        [UnityTest]
        public IEnumerator Host_NoSeeds_And_NoFertilizer_Rejected()
        {
            StartHost(plotCount: 2, supplySeeds: true, supplyFertilizer: true, seedSupply: 1, fertilizerSupply: 0);
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor));
            Assert.AreEqual(0, _farm.SeedStock);
            Assert.AreEqual(FarmActionResult.NoSeeds, _farm.ServerInteract(1, actor));
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(1));
            Assert.AreEqual(0, _farm.SeedStock, "Failed sow must not push the seed stock negative.");
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(FarmActionResult.NoFertilizer, _farm.ServerInteract(0, actor));
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Watered, false), _farm.GetPlot(0), "Failed fertilize leaves the plot watered.");
            Assert.AreEqual(0, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock);
        }

        [UnityTest]
        public IEnumerator Host_InvalidPlot_And_WrongStage_AreRejected()
        {
            StartHost();
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.InvalidPlot, _farm.ServerInteract(-1, actor));
            Assert.AreEqual(FarmActionResult.InvalidPlot, _farm.ServerInteract(FarmRules.DefaultPlotCount, actor));
            Assert.AreEqual(FarmActionResult.InvalidPlot, _farm.ServerApplyAction(FarmRules.MaxPlotCount + 20, FarmAction.Sow, actor));
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(-1));
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(99), "Square 99 exists on the 184-square board but is empty and locked.");
            Assert.AreEqual(FarmActionResult.PlotLocked, _farm.ServerApplyAction(99, FarmAction.Sow, actor), "In-range locked field square reports PlotLocked.");
            Assert.AreEqual(FarmActionResult.WrongStage, _farm.ServerApplyAction(0, FarmAction.None, actor));
            Assert.AreEqual(FarmActionResult.WrongStage, _farm.ServerApplyAction(0, FarmAction.Water, actor), "Water needs a seeded plot.");
            Assert.AreEqual(FarmActionResult.WrongStage, _farm.ServerApplyAction(0, FarmAction.Harvest, actor), "Harvest needs a grown plot.");
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerApplyAction(0, FarmAction.Sow, actor), "Explicit actions use the same validation as contextual interact.");
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(0).Stage);
            Assert.AreEqual(FarmActionResult.WrongStage, _farm.ServerApplyAction(0, FarmAction.Sow, actor), "Sowing a seeded plot is rejected.");
            Assert.AreEqual(9, _farm.SeedStock);
        }

        [UnityTest]
        public IEnumerator Host_RequestInteract_RpcPath_SowsOnHost()
        {
            StartHost();
            yield return null;
            _farm.RequestInteract(0);
            yield return WaitUntil(() => _farm.GetPlot(0).Stage == FarmPlotStage.Seeded, 2f);
            Assert.AreEqual(9, _farm.SeedStock);
            Assert.DoesNotThrow(() => _farm.RequestInteract(-1), "Invalid indices over the RPC must be ignored by the server.");
            yield return null;
            Assert.AreEqual(9, _farm.SeedStock);
        }

        [UnityTest]
        public IEnumerator Host_ConfigureServer_CustomPlotsAndNoAutoSupply()
        {
            StartHost(plotCount: 0, supplySeeds: false, supplyFertilizer: false);
            yield return null;
            Assert.AreEqual(1, _farm.PlotCount, "Plot count clamps to at least 1.");
            Assert.AreEqual(0, _farm.SeedStock);
            Assert.AreEqual(0, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock);
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.NoSeeds, _farm.ServerInteract(0, actor));
            Assert.AreEqual(0, _farm.ServerStartNewDay(), "Without auto supply a new day refills nothing.");
            Assert.AreEqual(0, _farm.SeedStock);
            Assert.IsTrue(_farm.ServerAddSeeds(1));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor));
            Assert.AreEqual(0, _farm.SeedStock);
        }

        [UnityTest]
        public IEnumerator Host_ConfigureServer_ClampsHighPlotCount()
        {
            StartHost(plotCount: 500, supplySeeds: false, supplyFertilizer: false);
            yield return null;
            Assert.AreEqual(FarmRules.MaxPlotCount, _farm.PlotCount);
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(FarmRules.MaxPlotCount - 1));
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(FarmRules.MaxPlotCount));
        }

        [UnityTest]
        public IEnumerator Host_ExtensionApis_AddSeedsAddFertilizerTakeRice()
        {
            StartHost();
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.IsTrue(_farm.ServerAddSeeds(3));
            Assert.AreEqual(13, _farm.SeedStock);
            Assert.IsTrue(_farm.ServerAddFertilizer(1));
            Assert.AreEqual(3, _farm.FertilizerStock);
            Assert.IsFalse(_farm.ServerAddSeeds(0));
            Assert.IsFalse(_farm.ServerAddSeeds(-2));
            Assert.IsFalse(_farm.ServerAddFertilizer(-1));
            Assert.AreEqual(13, _farm.SeedStock);
            Assert.AreEqual(3, _farm.FertilizerStock);

            Assert.IsFalse(_farm.ServerTakeRice(1), "Cannot take rice when the team stock is empty.");
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // fertilize
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // harvest
            Assert.AreEqual(6, _farm.RiceStock);
            Assert.AreEqual(2, _farm.FertilizerStock);
            Assert.IsFalse(_farm.ServerTakeRice(7), "Cannot take more rice than the team owns.");
            Assert.IsFalse(_farm.ServerTakeRice(0));
            Assert.AreEqual(6, _farm.RiceStock);
            Assert.IsTrue(_farm.ServerTakeRice(2));
            Assert.AreEqual(4, _farm.RiceStock);
            Assert.IsTrue(_farm.ServerTakeRice(4));
            Assert.AreEqual(0, _farm.RiceStock);
        }

        [UnityTest]
        public IEnumerator Host_Shutdown_DespawnsFarm()
        {
            StartHost();
            yield return null;
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<FarmManager>());
            _manager.Shutdown();
            yield return WaitUntil(() => !_manager.IsListening);
            yield return null;
            yield return null;
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<FarmManager>(), "Stopping the host must remove the farm object.");
        }
    }
}



