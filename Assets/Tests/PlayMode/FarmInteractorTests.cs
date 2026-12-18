using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class FarmInteractorTests : InputTestFixture
    {
        private const ushort TestPort = 47841;
        private Keyboard _keyboard;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _cycleGo;
        private GameObject _plotGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private DayNightCycle _cycle;
        private NetworkPlayer _player;
        private FarmInteractor _interactor;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(bool withCycle = false)
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(cyclePrefab, "Missing Resources/Network/DayNightCycle.prefab");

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
            if (withCycle) _manager.AddNetworkPrefab(cyclePrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            if (withCycle)
            {
                _cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
                _cycle = _cycleGo.GetComponent<DayNightCycle>();
                _cycleGo.GetComponent<NetworkObject>().Spawn(true);
            }
        }

        private IEnumerator WaitForPlayer()
        {
            _player = null;
            _interactor = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _interactor == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null) _interactor = _player.GetComponent<FarmInteractor>();
                if (_player == null || _interactor == null) yield return null;
            }

            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_interactor, "FarmInteractor missing on NetworkPlayer prefab.");
            Assert.IsTrue(_interactor.IsOwner);
            yield return WaitUntil(() => _interactor.CursorAllowsInteraction, 3f);
            if (_cycle != null) yield return WaitUntil(() => _farm.BoundCycle == _cycle, 3f);
            yield return null;
        }

        private void PlacePlayer(Vector3 position, float yaw, float pitch)
        {
            _player.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
            Physics.SyncTransforms();
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_plotGo != null) UnityEngine.Object.Destroy(_plotGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            DayNightCycle leftoverCycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (leftoverCycle != null) UnityEngine.Object.Destroy(leftoverCycle.gameObject);
            NetworkPlayer leftoverPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            if (leftoverPlayer != null) UnityEngine.Object.Destroy(leftoverPlayer.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EvaluatePrompt_NoTarget_ReturnsNone()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // facing +Z, away from the plot at the origin
            yield return null;
            FarmPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual("", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(0));
        }

        [UnityTest]
        public IEnumerator Interact_FullCropCycle_ThroughCameraRaycast()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f); // look down at the plot
            yield return null;

            FarmPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget, "Camera raycast must hit the plot collider.");
            Assert.AreEqual(0, prompt.PlotIndex);
            Assert.AreEqual(FarmAction.Sow, prompt.Action);
            Assert.AreEqual(FarmActionResult.Ok, prompt.Status);
            Assert.AreEqual("Field 1 · Square 1: [E] Sow seed", prompt.Text);

            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(0).Stage);
            Assert.AreEqual(9, _farm.SeedStock);

            prompt = _interactor.EvaluatePrompt();
            Assert.AreEqual(FarmAction.Water, prompt.Action);
            Assert.AreEqual("Field 1 · Square 1: [E] Water", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);

            prompt = _interactor.EvaluatePrompt();
            Assert.AreEqual(FarmAction.Fertilize, prompt.Action);
            Assert.AreEqual("Field 1 · Square 1: [E] Fertilize (+50% yield, grows now)", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, true), _farm.GetPlot(0));
            Assert.AreEqual(1, _farm.FertilizerStock);

            prompt = _interactor.EvaluatePrompt();
            Assert.AreEqual(FarmAction.Harvest, prompt.Action);
            Assert.AreEqual("Field 1 · Square 1: [E] Harvest (fertilized)", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(0));
            Assert.AreEqual(6, _farm.RiceStock);
        }

        [UnityTest]
        public IEnumerator Interact_OutOfRange_ReturnsNone_AndLargerRangeFindsPlot()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 9f), 180f, 5f);
            yield return null;
            FarmPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget, "The plot is ~8 m away, beyond the default 4 m range.");
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(0));

            _interactor.InteractRange = 10f;
            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.AreEqual(0, prompt.PlotIndex);
            Assert.AreEqual(FarmAction.Sow, prompt.Action);
            _interactor.InteractRange = 1f;
            Assert.AreEqual(1f, _interactor.InteractRange, 0.0001f);
            _interactor.InteractRange = 0f;
            Assert.AreEqual(0.1f, _interactor.InteractRange, 0.0001f, "InteractRange clamps to a positive minimum.");
        }

        [UnityTest]
        public IEnumerator RefreshPrompt_WritesPromptToHud_AndClearsWhenLookingAway()
        {
            var hudGo = new GameObject("FarmHud");
            FarmHud hud = hudGo.AddComponent<FarmHud>();
            foreach (FarmHud other in UnityEngine.Object.FindObjectsByType<FarmHud>(FindObjectsSortMode.None))
            {
                if (other != hud) other.gameObject.SetActive(false);
            }

            StartHost();
            yield return WaitForPlayer();
            hud.Bind(_farm);
            yield return null;

            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;
            FarmPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Field 1 · Square 1: [E] Sow seed", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("Field 1 · Square 1: [E] Sow seed", hud.PromptText);

            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // turn away
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.AreEqual("", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("", hud.PromptText);
            UnityEngine.Object.Destroy(hudGo);
        }

        [UnityTest]
        public IEnumerator PressE_LookingAtPlot_SowsThroughInput()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable && _interactor.CurrentPrompt.PlotIndex == 0, 3f);

            Press(_keyboard.eKey);
            yield return WaitUntil(() => _farm.GetPlot(0).Stage == FarmPlotStage.Seeded, 3f);
            Release(_keyboard.eKey);
            yield return null;
            Assert.AreEqual(9, _farm.SeedStock);
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(0).Stage);
        }

        [UnityTest]
        public IEnumerator EvaluatePrompt_OtherSolidBetweenCameraAndPlot_BlocksTarget()
        {
            StartHost();
            yield return WaitForPlayer();
            GameObject blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.name = "TestBlocker";
            blocker.transform.position = new Vector3(0f, 1.5f, 1.8f);
            blocker.transform.localScale = new Vector3(1.5f, 3f, 0.2f);
            Physics.SyncTransforms();
            yield return null;
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;
            FarmPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget, "A solid between the camera and the plot must block the prompt.");
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(0));

            UnityEngine.Object.Destroy(blocker);
            yield return null;
            Physics.SyncTransforms();
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.AreEqual(FarmAction.Sow, prompt.Action);
            Assert.AreEqual("Field 1 · Square 1: [E] Sow seed", prompt.Text);
        }

        [UnityTest]
        public IEnumerator NightClosesPrompt_AndInteractReturnsFalse()
        {
            StartHost(withCycle: true);
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(0).Stage);
            Assert.AreEqual(9, _farm.SeedStock);

            _cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && !_farm.IsFarmOpen, 3f);
            yield return null;
            FarmPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(FarmActionResult.FarmClosed, prompt.Status);
            Assert.AreEqual("Farm closed at night", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(0).Stage);
            Assert.AreEqual(9, _farm.SeedStock);

            _cycle.ServerConfigureDayDuration(10f);
            Assert.IsTrue(_cycle.ServerEndNight());
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual(FarmAction.Water, prompt.Action);
            Assert.AreEqual("Field 1 · Square 1: [E] Water", prompt.Text);
        }
    }
}


