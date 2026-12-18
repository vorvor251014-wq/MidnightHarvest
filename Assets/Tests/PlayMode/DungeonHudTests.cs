using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class DungeonHudTests
    {
        private const ushort TestPort = 47919;
        private GameObject _hudGo;
        private DungeonHud _hud;
        private GameObject _managerGo;
        private GameObject _economyGo;
        private GameObject _dungeonGo;
        private NetworkManager _manager;
        private EconomyManager _economy;
        private DungeonManager _dungeon;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private IEnumerator StartDungeon()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject dungeonPrefab = Resources.Load<GameObject>("Network/DungeonManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");
            Assert.IsNotNull(dungeonPrefab, "Missing Resources/Network/DungeonManager.prefab");

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(dungeonPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _dungeonGo = UnityEngine.Object.Instantiate(dungeonPrefab);
            _dungeon = _dungeonGo.GetComponent<DungeonManager>();
            _dungeonGo.GetComponent<NetworkObject>().Spawn(true);

            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>() != null && _dungeon.IsSpawned, 5f);
            yield return WaitUntil(() => _dungeon.BoundEconomy == _economy, 3f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_hud != null) _hud.Unbind();
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_dungeonGo != null) UnityEngine.Object.Destroy(_dungeonGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hud_BuildsUi_HiddenUntilBound()
        {
            _hudGo = new GameObject("DungeonHud");
            _hud = _hudGo.AddComponent<DungeonHud>();
            yield return null;

            Assert.AreEqual("Floor: 2/5", DungeonHud.FormatFloor(DungeonPlayerStatus.InDungeon, 2));
            Assert.AreEqual("Floor: -", DungeonHud.FormatFloor(DungeonPlayerStatus.None, 0));
            Assert.AreEqual("In dungeon", DungeonHud.FormatStatus(DungeonPlayerStatus.InDungeon));
            Assert.AreEqual("Extracted", DungeonHud.FormatStatus(DungeonPlayerStatus.Extracted));
            Assert.AreEqual("Dead", DungeonHud.FormatStatus(DungeonPlayerStatus.Dead));
            Assert.AreEqual("Not in dungeon", DungeonHud.FormatStatus(DungeonPlayerStatus.None));

            Transform canvasTransform = _hudGo.transform.Find("DungeonCanvas");
            Assert.IsNotNull(canvasTransform, "DungeonCanvas must be a child of DungeonHud.");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.IsFalse(canvas.enabled, "Dungeon HUD must be hidden until bound.");

            const string panel = "DungeonCanvas/DungeonPanel/";
            Assert.IsNotNull(_hudGo.transform.Find(panel + "FloorText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + "StatusText").GetComponent<Text>());
            Transform promptPanel = _hudGo.transform.Find("DungeonCanvas/DungeonPromptPanel");
            Assert.IsNotNull(promptPanel);
            Assert.IsNotNull(promptPanel.Find("PromptText").GetComponent<Text>());
            Assert.IsFalse(promptPanel.gameObject.activeSelf, "Prompt panel starts hidden.");
            Assert.AreEqual("", _hud.PromptText);
            Assert.IsFalse(_hud.IsPromptVisible);
            Assert.IsNull(_hud.BoundManager);
        }

        [UnityTest]
        public IEnumerator Hud_BoundToDungeon_ShowsAndUpdatesLines_Prompt_AndHidesOnUnbind()
        {
            _hudGo = new GameObject("DungeonHud");
            _hud = _hudGo.AddComponent<DungeonHud>();
            yield return StartDungeon();

            _hud.Bind(_dungeon);
            yield return null;
            Canvas canvas = _hudGo.transform.Find("DungeonCanvas").GetComponent<Canvas>();
            Text floorText = _hudGo.transform.Find("DungeonCanvas/DungeonPanel/FloorText").GetComponent<Text>();
            Text statusText = _hudGo.transform.Find("DungeonCanvas/DungeonPanel/StatusText").GetComponent<Text>();
            Text promptText = _hudGo.transform.Find("DungeonCanvas/DungeonPromptPanel/PromptText").GetComponent<Text>();
            Assert.IsTrue(canvas.enabled);
            Assert.AreSame(_dungeon, _hud.BoundManager);
            Assert.AreEqual("Floor: -", floorText.text);
            Assert.AreEqual("Not in dungeon", statusText.text);

            Assert.IsTrue(_dungeon.ServerStartRun(1, 777));
            yield return null;
            yield return null;
            Assert.AreEqual("Floor: 1/5", floorText.text);
            Assert.AreEqual("In dungeon", statusText.text);

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(_manager.LocalClientId));
            yield return null;
            Assert.AreEqual("Floor: 2/5", floorText.text);

            _hud.SetPrompt("Take relic (+15 special, 1.5 kg): [E]");
            Assert.AreEqual("Take relic (+15 special, 1.5 kg): [E]", _hud.PromptText);
            Assert.AreEqual("Take relic (+15 special, 1.5 kg): [E]", promptText.text);
            Assert.IsTrue(_hud.IsPromptVisible);
            _hud.SetPrompt("");
            Assert.IsFalse(_hud.IsPromptVisible);

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(_manager.LocalClientId));
            yield return null;
            Assert.IsFalse(_dungeon.IsActive);
            Assert.AreEqual("Floor: -", floorText.text);
            Assert.AreEqual("Not in dungeon", statusText.text);

            _hud.SetPrompt("stale");
            _hud.Unbind();
            Assert.IsNull(_hud.BoundManager);
            Assert.IsFalse(canvas.enabled, "Unbind hides the canvas synchronously.");
            Assert.AreEqual("", _hud.PromptText);
            Assert.IsFalse(_hud.IsPromptVisible);
        }
    }
}
