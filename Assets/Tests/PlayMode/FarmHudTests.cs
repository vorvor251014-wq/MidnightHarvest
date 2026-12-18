using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class FarmHudTests
    {
        private const ushort TestPort = 47842;
        private GameObject _hudGo;
        private FarmHud _hud;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private NetworkManager _manager;
        private FarmManager _farm;

        private void StartFarm()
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
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_hud != null) _hud.Unbind();
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hud_BuildsUi_HiddenUntilBound()
        {
            _hudGo = new GameObject("FarmHud");
            _hud = _hudGo.AddComponent<FarmHud>();
            yield return null;

            Assert.AreEqual("Seeds: 5", FarmHud.FormatSeeds(5));
            Assert.AreEqual("Fertilizer: 2", FarmHud.FormatFertilizer(2));
            Assert.AreEqual("Rice: 0", FarmHud.FormatRice(0));

            Transform canvasTransform = _hudGo.transform.Find("FarmCanvas");
            Assert.IsNotNull(canvasTransform, "FarmCanvas must be a child of FarmHud.");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.IsFalse(canvas.enabled, "Farm HUD must be hidden until bound to an active farm.");

            const string stock = "FarmCanvas/FarmStockPanel/";
            Assert.IsNotNull(_hudGo.transform.Find(stock + "SeedsText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(stock + "FertilizerText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(stock + "RiceText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find("FarmCanvas/FarmPromptPanel/PromptText").GetComponent<Text>());
            Assert.AreEqual("", _hud.PromptText);
            Assert.IsNull(_hud.BoundFarm);
        }

        [UnityTest]
        public IEnumerator Hud_BoundToFarm_ShowsAndUpdatesStocks_PromptText_AndHidesOnUnbind()
        {
            _hudGo = new GameObject("FarmHud");
            _hud = _hudGo.AddComponent<FarmHud>();
            StartFarm();
            yield return null;

            _hud.Bind(_farm);
            yield return null;
            Canvas canvas = _hudGo.transform.Find("FarmCanvas").GetComponent<Canvas>();
            Text seedsText = _hudGo.transform.Find("FarmCanvas/FarmStockPanel/SeedsText").GetComponent<Text>();
            Text fertilizerText = _hudGo.transform.Find("FarmCanvas/FarmStockPanel/FertilizerText").GetComponent<Text>();
            Text riceText = _hudGo.transform.Find("FarmCanvas/FarmStockPanel/RiceText").GetComponent<Text>();
            Text promptText = _hudGo.transform.Find("FarmCanvas/FarmPromptPanel/PromptText").GetComponent<Text>();
            Assert.IsTrue(canvas.enabled);
            Assert.AreSame(_farm, _hud.BoundFarm);
            Assert.AreEqual("Seeds: 10", seedsText.text, "Owner feedback: new runs start with 10 rice seeds.");
            Assert.AreEqual("Fertilizer: 2", fertilizerText.text);
            Assert.AreEqual("Rice: 0", riceText.text);

            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            yield return null;
            Assert.AreEqual("Seeds: 9", seedsText.text);

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // fertilize
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // harvest
            yield return null;
            Assert.AreEqual("Fertilizer: 1", fertilizerText.text);
            Assert.AreEqual("Rice: 6", riceText.text);

            _hud.SetPrompt("Field 1 · Square 1: [E] Water");
            Assert.AreEqual("Field 1 · Square 1: [E] Water", promptText.text);
            Assert.AreEqual("Field 1 · Square 1: [E] Water", _hud.PromptText);
            _hud.SetPrompt(null);
            Assert.AreEqual("", promptText.text);

            _hud.SetPrompt("Farm closed at night");
            _hud.Unbind();
            yield return null;
            Assert.IsFalse(canvas.enabled, "HUD must hide after unbind.");
            Assert.IsNull(_hud.BoundFarm);
            Assert.AreEqual("", _hud.PromptText);
            Assert.AreEqual("", promptText.text);
        }
    }
}

