using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class FarmPlotViewTests
    {
        private const ushort TestPort = 47851;
        private GameObject _viewGo;
        private FarmPlotView _view;
        private Renderer _soil;
        private Renderer _crop;
        private Material _drySoil;
        private Material _wetSoil;
        private Material _seedling;
        private Material _watered;
        private Material _ripe;
        private Material _fertilized;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private NetworkManager _manager;
        private FarmManager _farm;

        private static Material NewMaterial(string name)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            return new Material(shader) { name = name };
        }

        private void CreateView(int plotIndex = 0)
        {
            _drySoil = NewMaterial("DrySoil");
            _wetSoil = NewMaterial("WetSoil");
            _seedling = NewMaterial("Seedling");
            _watered = NewMaterial("Watered");
            _ripe = NewMaterial("Ripe");
            _fertilized = NewMaterial("Fertilized");
            _viewGo = new GameObject("PlotView");
            BoxCollider plotCollider = _viewGo.AddComponent<BoxCollider>();
            plotCollider.size = new Vector3(1.1f, 0.25f, 1.1f);
            var soilGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            soilGo.transform.SetParent(_viewGo.transform, false);
            _soil = soilGo.GetComponent<Renderer>();
            var cropGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cropGo.transform.SetParent(_viewGo.transform, false);
            _crop = cropGo.GetComponent<Renderer>();
            _view = _viewGo.AddComponent<FarmPlotView>();
            _view.Configure(plotIndex, _soil, _crop, _drySoil, _wetSoil, _seedling, _watered, _ripe, _fertilized);
        }

        private void StartFarm(int plotCount = FarmRules.DefaultPlotCount)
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
            _farm.ConfigureServer(plotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_viewGo != null) UnityEngine.Object.Destroy(_viewGo);
            if (_drySoil != null) UnityEngine.Object.Destroy(_drySoil);
            if (_wetSoil != null) UnityEngine.Object.Destroy(_wetSoil);
            if (_seedling != null) UnityEngine.Object.Destroy(_seedling);
            if (_watered != null) UnityEngine.Object.Destroy(_watered);
            if (_ripe != null) UnityEngine.Object.Destroy(_ripe);
            if (_fertilized != null) UnityEngine.Object.Destroy(_fertilized);
            yield return null;
            yield return null;
        }

        [Test]
        public void BareView_Awake_DefaultsToEmpty_WithoutRenderers()
        {
            _viewGo = new GameObject("BarePlot");
            Assert.DoesNotThrow(() => _view = _viewGo.AddComponent<FarmPlotView>());
            Assert.AreEqual(FarmPlotStage.Empty, _view.AppliedStage);
            Assert.IsFalse(_view.AppliedFertilized);
            Assert.IsFalse(_view.IsCropVisible);
            Assert.IsNull(_view.BoundFarm);
        }

        [Test]
        public void HeightFor_MapsStageToExpectedGreyboxHeights()
        {
            Assert.AreEqual(0.2f, FarmPlotView.SoilTopY, 0.0001f);
            Assert.AreEqual(0.35f, FarmPlotView.CropWidth, 0.0001f);
            Assert.AreEqual(0f, FarmPlotView.HeightFor(FarmPlotStage.Empty), 0.0001f);
            Assert.AreEqual(0.15f, FarmPlotView.HeightFor(FarmPlotStage.Seeded), 0.0001f);
            Assert.AreEqual(0.4f, FarmPlotView.HeightFor(FarmPlotStage.Watered), 0.0001f);
            Assert.AreEqual(0.75f, FarmPlotView.HeightFor(FarmPlotStage.Grown), 0.0001f);
        }

        [UnityTest]
        public IEnumerator Bind_EmptyPlot_HidesCrop_AndUsesDrySoil()
        {
            CreateView();
            StartFarm();
            yield return null;
            _view.Bind(_farm);
            yield return null;
            Assert.AreSame(_farm, _view.BoundFarm);
            Assert.AreEqual(FarmPlotStage.Empty, _view.AppliedStage);
            Assert.IsFalse(_view.IsCropVisible);
            Assert.AreSame(_drySoil, _soil.sharedMaterial);
        }

        [UnityTest]
        public IEnumerator View_FollowsFarmThroughAllStages_AndSwapsMaterialsAndHeight()
        {
            CreateView(0);
            StartFarm();
            yield return null;
            _view.Bind(_farm);
            ulong actor = _manager.LocalClientId;

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            yield return null;
            Assert.AreEqual(FarmPlotStage.Seeded, _view.AppliedStage);
            Assert.IsFalse(_view.AppliedFertilized);
            Assert.IsTrue(_view.IsCropVisible);
            Assert.AreSame(_drySoil, _soil.sharedMaterial);
            Assert.AreSame(_seedling, _crop.sharedMaterial);
            Assert.AreEqual(FarmPlotView.SeedlingHeight, _crop.transform.localScale.y, 0.0001f);
            Assert.AreEqual(FarmPlotView.CropWidth, _crop.transform.localScale.x, 0.0001f);
            Assert.AreEqual(FarmPlotView.SoilTopY + FarmPlotView.SeedlingHeight * 0.5f, _crop.transform.localPosition.y, 0.0001f);

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            yield return null;
            Assert.AreEqual(FarmPlotStage.Watered, _view.AppliedStage);
            Assert.AreSame(_wetSoil, _soil.sharedMaterial);
            Assert.AreSame(_watered, _crop.sharedMaterial);
            Assert.AreEqual(FarmPlotView.WateredHeight, _crop.transform.localScale.y, 0.0001f);

            Assert.AreEqual(1, _farm.ServerStartNewDay()); // overnight -> ripe (not fertilized)
            yield return null;
            Assert.AreEqual(FarmPlotStage.Grown, _view.AppliedStage);
            Assert.IsFalse(_view.AppliedFertilized);
            Assert.AreSame(_ripe, _crop.sharedMaterial);
            Assert.AreEqual(FarmPlotView.GrownHeight, _crop.transform.localScale.y, 0.0001f);
            Assert.AreSame(_wetSoil, _soil.sharedMaterial);

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // harvest -> empty
            yield return null;
            Assert.AreEqual(FarmPlotStage.Empty, _view.AppliedStage);
            Assert.IsFalse(_view.IsCropVisible);
            Assert.AreSame(_drySoil, _soil.sharedMaterial);

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow again
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // fertilize -> grown now
            yield return null;
            Assert.AreEqual(FarmPlotStage.Grown, _view.AppliedStage);
            Assert.IsTrue(_view.AppliedFertilized);
            Assert.AreSame(_fertilized, _crop.sharedMaterial);
            Assert.AreEqual(FarmPlotView.GrownHeight, _crop.transform.localScale.y, 0.0001f);
            Assert.AreSame(_wetSoil, _soil.sharedMaterial);
        }

        [UnityTest]
        public IEnumerator Unbind_ResetsToEmpty_AndStopsFollowingFarm()
        {
            CreateView(0);
            StartFarm();
            yield return null;
            _view.Bind(_farm);
            ulong actor = _manager.LocalClientId;
            _farm.ServerInteract(0, actor);
            _farm.ServerInteract(0, actor);
            _farm.ServerInteract(0, actor); // grown + fertilized
            yield return null;
            Assert.AreEqual(FarmPlotStage.Grown, _view.AppliedStage);

            _view.Unbind();
            Assert.IsNull(_view.BoundFarm);
            Assert.AreEqual(FarmPlotStage.Empty, _view.AppliedStage);
            Assert.IsFalse(_view.IsCropVisible);
            Assert.AreSame(_drySoil, _soil.sharedMaterial);

            _farm.ServerInteract(0, actor); // harvest on the farm while view is unbound
            yield return null;
            Assert.AreEqual(FarmPlotStage.Empty, _view.AppliedStage, "Unbound views must not follow the farm.");
            Assert.IsNull(_view.BoundFarm);
        }

        [UnityTest]
        public IEnumerator PlotIndexBeyondFarmCount_StaysEmpty()
        {
            CreateView(5);
            StartFarm(plotCount: 4);
            yield return null;
            _view.Bind(_farm);
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor));
            yield return null;
            Assert.AreEqual(FarmPlotStage.Empty, _view.AppliedStage);
            Assert.IsFalse(_view.IsCropVisible);
        }

        [UnityTest]
        public IEnumerator LockedPlot_ShowsLockOverlay_HidesCrop_AndUnlocksWithBoard()
        {
            // Build a plot view with the art LockOverlay child (as FarmBoardArtBuilder creates it).
            _drySoil = NewMaterial("DrySoil");
            _wetSoil = NewMaterial("WetSoil");
            _seedling = NewMaterial("Seedling");
            _watered = NewMaterial("Watered");
            _ripe = NewMaterial("Ripe");
            _fertilized = NewMaterial("Fertilized");
            _viewGo = new GameObject("PlotViewLocked");
            BoxCollider plotCollider = _viewGo.AddComponent<BoxCollider>();
            plotCollider.size = new Vector3(1.1f, 0.25f, 1.1f);
            var soilGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            soilGo.transform.SetParent(_viewGo.transform, false);
            _soil = soilGo.GetComponent<Renderer>();
            var cropGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cropGo.transform.SetParent(_viewGo.transform, false);
            _crop = cropGo.GetComponent<Renderer>();
            var lockGo = new GameObject(FarmPlotView.LockOverlayName);
            lockGo.transform.SetParent(_viewGo.transform, false);
            lockGo.SetActive(false);
            _view = _viewGo.AddComponent<FarmPlotView>();
            _view.Configure(24, _soil, _crop, _drySoil, _wetSoil, _seedling, _watered, _ripe, _fertilized);
            Assert.IsFalse(_view.IsLockOverlayVisible, "Overlay starts hidden before binding.");

            StartFarm();
            yield return null;
            _view.Bind(_farm);
            yield return null;
            Assert.IsTrue(_view.AppliedLocked, "Square index 24 (Field 2) starts locked; only Field 1 is free.");
            Assert.IsTrue(_view.IsLockOverlayVisible, "Locked plot shows its LockOverlay art.");
            Assert.IsFalse(_view.IsCropVisible, "Locked plot never shows a crop.");

            // Even a farm-side state change cannot show a crop on a locked plot.
            _farm.ServerApplyAction(24, FarmAction.Sow, _manager.LocalClientId);
            yield return null;
            Assert.IsFalse(_view.IsCropVisible);

            // Unlocking the board hides the overlay and the plot becomes farmable.
            Assert.IsTrue(_farm.ServerSetUnlockedFields(2), "Buying Field 2 unlocks its 16 squares.");
            yield return null;
            Assert.IsFalse(_view.AppliedLocked);
            Assert.IsFalse(_view.IsLockOverlayVisible, "Unlocked plot hides its LockOverlay art.");

            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(24, actor), "Unlocked field square accepts farming.");
            yield return null;
            Assert.AreEqual(FarmPlotStage.Seeded, _view.AppliedStage);
            Assert.IsTrue(_view.IsCropVisible);
            Assert.IsFalse(_view.IsLockOverlayVisible, "Crop and LockOverlay never show together.");
        }
    }
}

