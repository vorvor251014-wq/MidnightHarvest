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
    public class FarmSeizeTests
    {
        private const ushort TestPort = 47901;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _plotGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private FarmManager _farm;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(40f, 0.5f, 40f);

            _plotGo = new GameObject("TestPlot");
            _plotGo.transform.position = Vector3.zero;
            BoxCollider plotCollider = _plotGo.AddComponent<BoxCollider>();
            plotCollider.center = new Vector3(0f, 0.8f, 0f);
            plotCollider.size = new Vector3(1.4f, 1.6f, 1.4f);
            FarmPlotView plotView = _plotGo.AddComponent<FarmPlotView>();
            plotView.Configure(0, null, null, null, null, null, null, null, null);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(farmPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farmGo.GetComponent<NetworkObject>().Spawn(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_plotGo != null) UnityEngine.Object.Destroy(_plotGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            NetworkPlayer leftoverPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            if (leftoverPlayer != null) UnityEngine.Object.Destroy(leftoverPlayer.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_PrefabSpawns_WithZeroFreeSupplies_AndNotSeized()
        {
            StartHost();
            yield return null;
            Assert.AreEqual(10, _farm.SeedStock, "Owner feedback: new runs start with 10 starter seeds; no daily supply from the prefab.");
            Assert.AreEqual(0, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock);
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);
        }

        [UnityTest]
        public IEnumerator Host_Seized_RejectsFarmActions_AndSkipsNewDay()
        {
            StartHost();
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.IsTrue(_farm.ServerAddSeeds(8));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(17, _farm.SeedStock);

            Assert.IsTrue(_farm.ServerSetSeized(true));
            Assert.IsTrue(_farm.IsSeized);
            Assert.IsFalse(_farm.IsFarmOpen, "A seized farm counts as closed.");
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerInteract(0, actor));
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerApplyAction(0, FarmAction.Fertilize, actor));
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Watered, false), _farm.GetPlot(0));
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(1));
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerInteract(1, actor));
            Assert.AreEqual(17, _farm.SeedStock);

            Assert.AreEqual(0, _farm.ServerStartNewDay(), "A seized farm never grows crops overnight.");
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Watered, false), _farm.GetPlot(0));

            Assert.IsTrue(_farm.ServerSetSeized(false));
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);
            Assert.AreEqual(1, _farm.ServerStartNewDay(), "Releasing the seize lets normal overnight growth resume.");
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, false), _farm.GetPlot(0));
        }

        [UnityTest]
        public IEnumerator Host_ResetFarm_RestoresCleanState()
        {
            StartHost();
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.IsTrue(_farm.ServerAddSeeds(8));
            Assert.IsTrue(_farm.ServerAddFertilizer(2));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // fertilize
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // harvest
            Assert.AreEqual(6, _farm.RiceStock);
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // plot 1: sow
            Assert.AreEqual(16, _farm.SeedStock);
            Assert.IsTrue(_farm.ServerSetSeized(true));

            var changes = new List<FarmPlotChange>();
            _farm.PlotChanged += changes.Add;

            Assert.IsTrue(_farm.ServerResetFarm());
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);
            Assert.AreEqual(10, _farm.SeedStock, "Reset restores the 10 starter seeds (no daily auto-supply).");
            Assert.AreEqual(0, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock);
            for (int i = 0; i < _farm.PlotCount; i++)
            {
                Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(i), "Plot " + i + " must be empty after reset.");
            }

            Assert.AreEqual(1, changes.Count, "Only the sown plot changed during reset.");
            Assert.AreEqual(1, changes[0].PlotIndex);
            Assert.AreEqual(FarmAction.None, changes[0].Action);
            Assert.AreEqual(FarmPlotChange.EnvironmentActor, changes[0].ActorClientId);
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Seeded, false), changes[0].Previous);
            Assert.AreEqual(FarmPlotState.Empty, changes[0].Current);

            Assert.IsTrue(_farm.ServerResetFarm(), "Reset is idempotent.");
            Assert.AreEqual(1, changes.Count, "A second reset fires no further change events.");
        }

        [UnityTest]
        public IEnumerator Host_LocalPlayerPrompt_ShowsSeizedMessage()
        {
            StartHost();
            yield return null;
            NetworkPlayer player = null;
            FarmInteractor interactor = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((player == null || interactor == null) && Time.realtimeSinceStartup < deadline)
            {
                player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (player != null) interactor = player.GetComponent<FarmInteractor>();
                if (player == null || interactor == null) yield return null;
            }
            Assert.IsNotNull(player, "Host player was not spawned.");
            Assert.IsNotNull(interactor);
            yield return WaitUntil(() => interactor.CursorAllowsInteraction, 3f);
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 3f), Quaternion.Euler(20f, 180f, 0f));
            Physics.SyncTransforms();
            yield return null;
            _farm.ServerAddSeeds(8);

            FarmPrompt prompt = interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.AreEqual(FarmAction.Sow, prompt.Action);
            Assert.AreEqual("Field 1 · Square 1: [E] Sow seed", prompt.Text);

            Assert.IsTrue(_farm.ServerSetSeized(true));
            prompt = interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(FarmActionResult.FarmClosed, prompt.Status);
            Assert.AreEqual(FarmRules.SeizedPromptText, prompt.Text);
            Assert.AreEqual("Farm seized - game over", prompt.Text);
            Assert.IsFalse(interactor.TryInteract());
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(0));

            Assert.IsTrue(_farm.ServerSetSeized(false));
            prompt = interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Field 1 · Square 1: [E] Sow seed", prompt.Text);
        }
    }
}


