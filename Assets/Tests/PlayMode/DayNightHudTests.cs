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
    public class DayNightHudTests
    {
        private const ushort TestPort = 47802;
        private GameObject _hudGo;
        private DayNightHud _hud;
        private GameObject _managerGo;
        private NetworkManager _manager;
        private GameObject _cycleGo;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_hud != null) _hud.Unbind();
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hud_BuildsUi_HiddenUntilBound()
        {
            _hudGo = new GameObject("DayNightHud");
            _hud = _hudGo.AddComponent<DayNightHud>();
            yield return null;

            Transform canvasTransform = _hudGo.transform.Find("DayNightCanvas");
            Assert.IsNotNull(canvasTransform, "DayNightCanvas must be a child of DayNightHud.");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.IsFalse(canvas.enabled, "HUD must be hidden until bound to an active cycle.");
            Transform panel = canvasTransform.Find("DayNightPanel");
            Assert.IsNotNull(panel);
            Assert.IsNotNull(panel.Find("DayText").GetComponent<Text>());
            Assert.IsNotNull(panel.Find("PhaseText").GetComponent<Text>());
            Assert.IsNotNull(panel.Find("TimerText").GetComponent<Text>());
            Assert.AreEqual("", panel.Find("DayText").GetComponent<Text>().text);
            Assert.IsNull(_hud.BoundCycle);
        }

        [UnityTest]
        public IEnumerator Hud_BoundToHostCycle_ShowsDayThenNightThenNextDay()
        {
            _hudGo = new GameObject("DayNightHud");
            _hud = _hudGo.AddComponent<DayNightHud>();
            yield return null;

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
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            Assert.IsTrue(_manager.StartHost());
            _cycleGo = UnityEngine.Object.Instantiate(prefab);
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);
            DayNightCycle cycle = _cycleGo.GetComponent<DayNightCycle>();
            _hud.Bind(cycle);
            yield return null;

            Canvas canvas = _hudGo.transform.Find("DayNightCanvas").GetComponent<Canvas>();
            Text dayText = _hudGo.transform.Find("DayNightCanvas/DayNightPanel/DayText").GetComponent<Text>();
            Text phaseText = _hudGo.transform.Find("DayNightCanvas/DayNightPanel/PhaseText").GetComponent<Text>();
            Text timerText = _hudGo.transform.Find("DayNightCanvas/DayNightPanel/TimerText").GetComponent<Text>();

            Assert.IsTrue(canvas.enabled);
            Assert.AreSame(cycle, _hud.BoundCycle);
            Assert.AreEqual("Day 1", dayText.text);
            Assert.AreEqual("DAY", phaseText.text);
            Assert.AreEqual("03:30", timerText.text);

            cycle.ServerConfigureDayDuration(0.5f);
            yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return null;
            Assert.AreEqual("Day 1", dayText.text);
            Assert.AreEqual("NIGHT", phaseText.text);
            Assert.AreEqual("--:--", timerText.text);

            cycle.ServerConfigureDayDuration(5f);
            Assert.IsTrue(cycle.ServerEndNight());
            yield return null;
            Assert.AreEqual("Day 2", dayText.text);
            Assert.AreEqual("DAY", phaseText.text);
            Assert.AreEqual("00:05", timerText.text);

            _hud.Unbind();
            yield return null;
            Assert.IsFalse(canvas.enabled);
            Assert.IsNull(_hud.BoundCycle);
        }
    }
}
