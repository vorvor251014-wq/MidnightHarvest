using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class DayNightSceneTests
    {
        private const ushort TestPort = 47811;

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

        private static IEnumerator LoadCoopScene()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static bool TryFindSceneBootstrap(DayNightHud sceneHud, out DayNightBootstrap bootstrap, out NetworkManager manager)
        {
            bootstrap = null;
            manager = null;
            foreach (DayNightBootstrap candidate in UnityEngine.Object.FindObjectsByType<DayNightBootstrap>(FindObjectsSortMode.None))
            {
                if (candidate.Hud == sceneHud)
                {
                    bootstrap = candidate;
                    manager = candidate.GetComponent<NetworkManager>();
                    return true;
                }
            }

            return false;
        }

        private static IEnumerator StopHost(NetworkSession session, NetworkManager nm)
        {
            session.Leave();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (nm.IsListening && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasDayNightWiring_WithoutHost()
        {
            yield return LoadCoopScene();

            DayNightHud hud = UnityEngine.Object.FindFirstObjectByType<DayNightHud>();
            DayNightBell bell = UnityEngine.Object.FindFirstObjectByType<DayNightBell>();
            DayNightAtmosphere atmosphere = UnityEngine.Object.FindFirstObjectByType<DayNightAtmosphere>();
            Assert.IsNotNull(hud, "DayNightHud missing from Coop_Test.");
            Assert.IsNotNull(bell, "DayNightBell missing from Coop_Test.");
            Assert.IsNotNull(atmosphere, "DayNightAtmosphere missing from Coop_Test.");
            Assert.IsTrue(TryFindSceneBootstrap(hud, out DayNightBootstrap bootstrap, out NetworkManager sceneManager),
                "DayNightBootstrap wired to the scene's HUD missing from Coop_Test.");
            Assert.IsNotNull(sceneManager, "NetworkManager missing from Coop_Test scene.");
            Assert.IsNotNull(bootstrap.GetComponent<NetworkManager>(), "Bootstrap must sit on the NetworkManager object.");
            Assert.AreEqual(0, atmosphere.ConfiguredLightCount, "Ambient/fog presets only; sun/moon/stars are driven by the Outdoor_Lighting rig (OutdoorSkyController).");

            Canvas canvas = hud.transform.Find("DayNightCanvas").GetComponent<Canvas>();
            Assert.IsFalse(canvas.enabled, "HUD must stay hidden before a host starts.");
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DayNightCycle>(), "Cycle must only exist after hosting starts.");
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_SpawnsCycle_BindsPresenters_AndCleansUpOnLeave()
        {
            yield return LoadCoopScene();
            Color baselineAmbient = RenderSettings.ambientLight;
            float baselineFogDensity = RenderSettings.fogDensity;
            DayNightHud hud = UnityEngine.Object.FindFirstObjectByType<DayNightHud>();
            DayNightBell bell = UnityEngine.Object.FindFirstObjectByType<DayNightBell>();
            DayNightAtmosphere atmosphere = UnityEngine.Object.FindFirstObjectByType<DayNightAtmosphere>();
            Assert.IsNotNull(hud);
            Assert.IsNotNull(bell);
            Assert.IsNotNull(atmosphere);
            Assert.IsTrue(TryFindSceneBootstrap(hud, out DayNightBootstrap bootstrap, out NetworkManager nm),
                "DayNightBootstrap wired to the scene's HUD missing from Coop_Test.");
            Assert.IsNotNull(nm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(session);
            Assert.AreSame(bell, bootstrap.Bell);
            Assert.AreSame(atmosphere, bootstrap.Atmosphere);
            nm.SetSingleton();
            atmosphere.TransitionSeconds = 0.1f;
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => bootstrap.ActiveCycle != null && bootstrap.ActiveCycle.IsSpawned, 5f);
            yield return null;

            DayNightCycle cycle = bootstrap.ActiveCycle;
            Assert.AreEqual(1, cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, cycle.CurrentPhase);
            Canvas canvas = hud.transform.Find("DayNightCanvas").GetComponent<Canvas>();
            Text dayText = hud.transform.Find("DayNightCanvas/DayNightPanel/DayText").GetComponent<Text>();
            Text phaseText = hud.transform.Find("DayNightCanvas/DayNightPanel/PhaseText").GetComponent<Text>();
            Text timerText = hud.transform.Find("DayNightCanvas/DayNightPanel/TimerText").GetComponent<Text>();
            Assert.IsTrue(canvas.enabled);
            Assert.AreEqual("Day 1", dayText.text);
            Assert.AreEqual("DAY", phaseText.text);
            Assert.AreEqual("03:30", timerText.text);
            Assert.AreEqual(1f, atmosphere.Blend, 0.0001f);
            Assert.AreEqual(DayNightAtmosphere.StateFor(DayNightPhase.Day).Ambient.r, RenderSettings.ambientLight.r, 0.01f);
            Assert.AreEqual(0, bell.PlayCount, "Binding on join must not ring the bell.");

            cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return WaitSeconds(0.35f);
            Assert.AreEqual("Day 1", dayText.text);
            Assert.AreEqual("NIGHT", phaseText.text);
            Assert.AreEqual("--:--", timerText.text);
            Assert.AreEqual(1, bell.PlayCount);
            Assert.AreEqual(BellTone.NightBellDurationSeconds, bell.LastClip.length, 0.01f);
            Assert.AreEqual(0f, atmosphere.Blend, 0.0001f);
            Assert.AreEqual(DayNightAtmosphere.StateFor(DayNightPhase.Night).Ambient.r, RenderSettings.ambientLight.r, 0.01f);

            cycle.ServerConfigureDayDuration(10f);
            Assert.IsTrue(cycle.ServerEndNight());
            yield return null;
            Assert.AreEqual("Day 2", dayText.text);
            Assert.AreEqual("DAY", phaseText.text);
            Assert.AreEqual(2, bell.PlayCount);
            Assert.AreEqual(BellTone.DawnChimeDurationSeconds, bell.LastClip.length, 0.01f);
            yield return WaitSeconds(0.35f);
            Assert.AreEqual(1f, atmosphere.Blend, 0.0001f);
            Assert.AreEqual(DayNightAtmosphere.StateFor(DayNightPhase.Day).Ambient.r, RenderSettings.ambientLight.r, 0.01f);

            yield return StopHost(session, nm);
            Assert.IsFalse(canvas.enabled, "HUD must hide after the host leaves.");
            Assert.IsNull(bootstrap.ActiveCycle);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DayNightCycle>());
            yield return null;
            Assert.AreEqual(baselineAmbient.r, RenderSettings.ambientLight.r, 0.01f, "Atmosphere must restore the original scene lighting after leaving.");
            Assert.AreEqual(baselineFogDensity, RenderSettings.fogDensity, 0.0001f);
        }
    }
}
