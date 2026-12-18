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
    public class AudioDirectorTests
    {
        private const ushort TestPort = 47871;

        private GameObject _directorGo;
        private AudioDirector _director;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private GameObject _nmGo;
        private NetworkManager _nm;
        private GameObject _farmGo;
        private GameObject _plotViewGo;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void CreateDirector()
        {
            AudioSettingsStore.ResetAll();
            _managerGo = new GameObject("AudioManagerTest");
            _managerGo.AddComponent<AudioListener>();
            _managerGo.AddComponent<AudioManager>();
            _directorGo = new GameObject("AudioDirectorTest");
            _director = _directorGo.AddComponent<AudioDirector>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_nm != null && _nm.IsListening)
            {
                _nm.Shutdown();
            }

            if (_farmGo != null)
            {
                UnityEngine.Object.Destroy(_farmGo);
            }

            if (_nmGo != null)
            {
                UnityEngine.Object.Destroy(_nmGo);
            }

            if (_cycleGo != null)
            {
                UnityEngine.Object.Destroy(_cycleGo);
            }

            if (_directorGo != null)
            {
                UnityEngine.Object.Destroy(_directorGo);
            }

            if (_managerGo != null)
            {
                UnityEngine.Object.Destroy(_managerGo);
            }

            if (_plotViewGo != null)
            {
                UnityEngine.Object.Destroy(_plotViewGo);
            }

            yield return null;
            yield return null;

            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null)
            {
                UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            }

            yield return null;
            AudioSettingsStore.ResetAll();
            ProceduralSynth.ClearCache();
        }

        private DayNightCycle CreateUnspawnedCycle()
        {
            _cycleGo = new GameObject("CycleTest");
            return _cycleGo.AddComponent<DayNightCycle>();
        }

        [UnityTest]
        public IEnumerator Bind_AdoptsCurrentPhaseSilently_WithoutAnyAmbienceLoop()
        {
            CreateDirector();
            DayNightCycle cycle = CreateUnspawnedCycle();
            _director.Bind(cycle);
            yield return null;

            Assert.AreSame(cycle, _director.BoundCycle);
            Assert.AreEqual(DayNightPhase.Day, _director.AmbiencePhase);
            Assert.IsFalse(AudioDirector.AmbienceLoopsEnabled, "Ambience bed loops are disabled by design (no background sound).");
            Assert.IsFalse(_director.IsAmbienceActive, "No ambience loop may start on bind.");
            Assert.IsNull(_director.ActiveAmbienceClip);
            Assert.AreEqual(0f, _director.ActiveAmbienceVolume, 0.0001f);
            Assert.AreEqual(0, _director.GetComponentsInChildren<AudioSource>(true).Length, "AudioDirector must not create ambience AudioSources.");
            Assert.AreEqual("Day", _director.ActiveSnapshotName);
            Assert.AreEqual(0, _director.SfxRequestCount, "Bind must not fire any one-shot (adopt-first-quiet).");
            Assert.IsTrue(_director.TimeTracker.FiredWarning60, "Binding late must adopt passed thresholds silently.");
            Assert.IsTrue(_director.TimeTracker.FiredWarning30, "Binding late must adopt passed thresholds silently.");
        }

        [UnityTest]
        public IEnumerator ApplyPhaseChange_PlaysTimeSignals_WithoutAmbienceLoop()
        {
            CreateDirector();
            DayNightCycle cycle = CreateUnspawnedCycle();
            _director.Bind(cycle);
            yield return null;

            _director.ApplyPhaseChange(new DayNightChange(DayNightPhase.Day, DayNightPhase.Night, 1), 0.1f);
            Assert.AreEqual(DayNightPhase.Night, _director.AmbiencePhase);
            Assert.IsFalse(_director.IsAmbienceActive, "Phase change must not start an ambience loop.");
            Assert.IsNull(_director.ActiveAmbienceClip);
            Assert.AreEqual("Night", _director.ActiveSnapshotName);
            Assert.AreEqual(1, _director.SfxRequestCount, "Day -> Night must request the TIME_DayToNight_Swell signal.");
            Assert.AreEqual(SfxId.TimeDayToNightSwell, _director.LastRequestedSfx);

            yield return new WaitForSeconds(0.15f);
            Assert.IsNull(_director.ActiveAmbienceClip, "Still no ambience clip after the transition time.");
            Assert.AreEqual(0f, _director.ActiveAmbienceVolume, 0.0001f);

            _director.ApplyPhaseChange(new DayNightChange(DayNightPhase.Night, DayNightPhase.Day, 2), 0.1f);
            Assert.AreEqual(DayNightPhase.Day, _director.AmbiencePhase);
            Assert.AreEqual("Day", _director.ActiveSnapshotName);
            Assert.AreEqual(2, _director.SfxRequestCount, "Night -> Day must request the TIME_NewDay_Sting signal.");
            Assert.AreEqual(SfxId.TimeNewDaySting, _director.LastRequestedSfx);
        }

        [UnityTest]
        public IEnumerator UnbindCycle_IsIdempotent_AndLeavesNoAmbience()
        {
            CreateDirector();
            DayNightCycle cycle = CreateUnspawnedCycle();
            _director.Bind(cycle);
            yield return null;
            Assert.IsFalse(_director.IsAmbienceActive);

            _director.UnbindCycle();
            Assert.IsNull(_director.BoundCycle);
            Assert.IsFalse(_director.IsAmbienceActive, "Unbinding the cycle leaves no ambience loop running.");

            Assert.DoesNotThrow(() => _director.UnbindCycle());
            Assert.DoesNotThrow(() => _director.UnbindFarm());
            Assert.DoesNotThrow(() => _director.Bind((DayNightCycle)null));
        }

        [Test]
        public void Resolve_MapsStageTransitions_ToSounds()
        {
            FarmPlotState empty = new FarmPlotState(FarmPlotStage.Empty, false);
            FarmPlotState seeded = new FarmPlotState(FarmPlotStage.Seeded, false);
            FarmPlotState watered = new FarmPlotState(FarmPlotStage.Watered, false);
            FarmPlotState fertilized = new FarmPlotState(FarmPlotStage.Grown, true);
            FarmPlotState grown = new FarmPlotState(FarmPlotStage.Grown, false);

            Assert.AreEqual(SfxId.FarmSow, FarmAudioBinder.Resolve(empty, seeded));
            Assert.AreEqual(SfxId.FarmWater, FarmAudioBinder.Resolve(seeded, watered));
            Assert.AreEqual(SfxId.FarmFertilize, FarmAudioBinder.Resolve(watered, fertilized));
            Assert.AreEqual(SfxId.FarmGrowDawn, FarmAudioBinder.Resolve(watered, grown),
                "Overnight growth (Fertilized == false) maps to FARM_Grow_Dawn in Phase B.");
            Assert.AreEqual(SfxId.FarmHarvest, FarmAudioBinder.Resolve(grown, empty));
            Assert.AreEqual(SfxId.FarmHarvest, FarmAudioBinder.Resolve(fertilized, empty));
            Assert.AreEqual(SfxId.None, FarmAudioBinder.Resolve(empty, empty));
            Assert.AreEqual(SfxId.None, FarmAudioBinder.Resolve(seeded, fertilized), "Only Watered -> Grown maps to a sound.");
            Assert.AreEqual(SfxId.None, FarmAudioBinder.Resolve(empty, grown));
        }

        [UnityTest]
        public IEnumerator FarmAudioBinder_Host_AdoptsSilently_ThenPlaysSowWaterFertilizeHarvestGrowDawn()
        {
            CreateDirector();
            GameObject prefab = Resources.Load<GameObject>("Network/FarmManager");
            Assert.IsNotNull(prefab, "Missing Resources/Network/FarmManager.prefab");

            _nmGo = new GameObject("NetworkManager");
            _nmGo.SetActive(false);
            _nm = _nmGo.AddComponent<NetworkManager>();
            UnityTransport transport = _nmGo.AddComponent<UnityTransport>();
            _nm.NetworkConfig = new NetworkConfig();
            _nm.NetworkConfig.NetworkTransport = transport;
            _nmGo.SetActive(true);
            _nm.AddNetworkPrefab(prefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _nm.SetSingleton();
            Assert.IsTrue(_nm.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(prefab);
            FarmManager farm = _farmGo.GetComponent<FarmManager>();
            farm.ConfigureServer(4, true, true, 8, 2);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);
            yield return null;

            // A FarmPlotView for plot 1 gives the positional FARM_Grow_Dawn its world position.
            _plotViewGo = new GameObject("Plot1ViewTest");
            _plotViewGo.transform.position = new Vector3(5f, 0f, 2f);
            FarmPlotView plotView = _plotViewGo.AddComponent<FarmPlotView>();
            plotView.Configure(1, null, null, null, null, null, null, null, null);

            _director.Bind(farm);
            yield return null;
            yield return null;
            Assert.AreEqual(0, _director.SfxRequestCount, "Adopting the initial all-empty farm must be silent.");
            Assert.IsTrue(_director.FarmBinder.HasAdopted);

            Assert.AreEqual(FarmActionResult.Ok, farm.ServerApplyAction(0, FarmAction.Sow, 0));
            yield return WaitUntil(() => _director.SfxRequestCount == 1);
            Assert.AreEqual(SfxId.FarmSow, _director.LastRequestedSfx);
            Assert.IsFalse(_director.LastRequestWas3D, "Farm action one-shots stay 2D; only grow-at-dawn is positional.");

            Assert.AreEqual(FarmActionResult.Ok, farm.ServerApplyAction(0, FarmAction.Water, 0));
            yield return WaitUntil(() => _director.SfxRequestCount == 2);
            Assert.AreEqual(SfxId.FarmWater, _director.LastRequestedSfx);

            Assert.AreEqual(FarmActionResult.Ok, farm.ServerApplyAction(0, FarmAction.Fertilize, 0));
            yield return WaitUntil(() => _director.SfxRequestCount == 3);
            Assert.AreEqual(SfxId.FarmFertilize, _director.LastRequestedSfx);

            Assert.AreEqual(FarmActionResult.Ok, farm.ServerApplyAction(0, FarmAction.Harvest, 0));
            yield return WaitUntil(() => _director.SfxRequestCount == 4);
            Assert.AreEqual(SfxId.FarmHarvest, _director.LastRequestedSfx);

            // Plot 1: sow + water, then overnight growth (ServerStartNewDay) -> FarmGrowDawn.
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerApplyAction(1, FarmAction.Sow, 0));
            yield return WaitUntil(() => _director.SfxRequestCount == 5);
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerApplyAction(1, FarmAction.Water, 0));
            yield return WaitUntil(() => _director.SfxRequestCount == 6);
            Assert.AreEqual(SfxId.FarmWater, _director.LastRequestedSfx);

            Assert.GreaterOrEqual(farm.ServerStartNewDay(), 1);
            yield return WaitUntil(() => _director.SfxRequestCount == 7);
            Assert.AreEqual(SfxId.FarmGrowDawn, _director.LastRequestedSfx, "Overnight growth must play FARM_Grow_Dawn.");
            Assert.IsTrue(_director.LastRequestWas3D, "FARM_Grow_Dawn must be positional (3D) at the plot's FarmPlotView.");

            AudioManager audio = UnityEngine.Object.FindFirstObjectByType<AudioManager>();
            Assert.IsNotNull(audio);
            Assert.AreEqual(SfxId.FarmGrowDawn, audio.LastPlayedSfx);
            Assert.IsTrue(audio.LastPlayUsed3D, "The grow-at-dawn sound must go through the 3D audio pool.");
            bool found3DAtPlot = false;
            foreach (AudioSource source in audio.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.spatialBlend >= 0.99f && (source.transform.position - _plotViewGo.transform.position).sqrMagnitude < 0.0001f)
                {
                    found3DAtPlot = true;
                    break;
                }
            }

            Assert.IsTrue(found3DAtPlot, "A 3D pooled source must sit at the plot view position.");
        }

        // ---------- Phase B: TimeWarningTracker (pure state machine) ----------

        private static List<SfxId> Collect(TimeWarningTracker tracker, int day, DayNightPhase phase, float remaining, bool tickEnabled = true)
        {
            var played = new List<SfxId>();
            tracker.Update(day, phase, remaining, tickEnabled, id => played.Add(id));
            return played;
        }

        [Test]
        public void TimeWarningTracker_Fires60_30_Once_ThenTicksEverySecondInLast10()
        {
            var tracker = new TimeWarningTracker();
            tracker.Adopt(1, DayNightPhase.Day, 200f);

            Assert.IsEmpty(Collect(tracker, 1, DayNightPhase.Day, 60.2f));
            Assert.AreEqual(new[] { SfxId.TimeWarning60 }, Collect(tracker, 1, DayNightPhase.Day, 59.9f).ToArray());
            Assert.IsEmpty(Collect(tracker, 1, DayNightPhase.Day, 59.5f), "60 s warning must only fire once.");
            Assert.IsEmpty(Collect(tracker, 1, DayNightPhase.Day, 30.1f));
            Assert.AreEqual(new[] { SfxId.TimeWarning30 }, Collect(tracker, 1, DayNightPhase.Day, 29.9f).ToArray());
            Assert.IsEmpty(Collect(tracker, 1, DayNightPhase.Day, 29.4f), "30 s warning must only fire once.");
            Assert.IsEmpty(Collect(tracker, 1, DayNightPhase.Day, 15f));

            int ticks = 0;
            float[] countdownSeconds = { 10f, 9.99f, 9f, 8.5f, 8f, 7f, 6f, 5f, 4f, 3f, 2f, 1.2f, 0.5f, 0f };
            foreach (float remaining in countdownSeconds)
            {
                List<SfxId> played = Collect(tracker, 1, DayNightPhase.Day, remaining);
                foreach (SfxId id in played)
                {
                    Assert.AreEqual(SfxId.TimeCountdownTick, id);
                    ticks++;
                }
            }

            Assert.AreEqual(10, ticks, "One tick per second for the 10..1 second boundaries, nothing at 0.");
            Assert.AreEqual(1, tracker.LastTickSecond);
        }

        [Test]
        public void TimeWarningTracker_AdoptMidDay_IsSilent_AndOnlyFiresRemainingThresholds()
        {
            var tracker = new TimeWarningTracker();
            tracker.Adopt(1, DayNightPhase.Day, 45f);
            Assert.IsTrue(tracker.FiredWarning60, "Already past 60 s -> adopted as fired.");
            Assert.IsFalse(tracker.FiredWarning30, "30 s threshold is still ahead -> armed.");

            Assert.IsEmpty(Collect(tracker, 1, DayNightPhase.Day, 44f), "No backlog sound on the first frames after adopt.");
            Assert.AreEqual(new[] { SfxId.TimeWarning30 }, Collect(tracker, 1, DayNightPhase.Day, 29.5f).ToArray());
        }

        [Test]
        public void TimeWarningTracker_AdoptDuringCountdown_DoesNotRepeatTheCurrentSecondTick()
        {
            var tracker = new TimeWarningTracker();
            tracker.Adopt(1, DayNightPhase.Day, 5.4f);
            Assert.AreEqual(6, tracker.LastTickSecond);

            Assert.IsEmpty(Collect(tracker, 1, DayNightPhase.Day, 5.3f), "Same ceil() second after adopt must stay silent.");
            Assert.AreEqual(new[] { SfxId.TimeCountdownTick }, Collect(tracker, 1, DayNightPhase.Day, 4.9f).ToArray());
        }

        [Test]
        public void TimeWarningTracker_NewDay_ReArmsAllWarnings()
        {
            var tracker = new TimeWarningTracker();
            tracker.Adopt(1, DayNightPhase.Day, 200f);
            Collect(tracker, 1, DayNightPhase.Day, 59.5f);
            Collect(tracker, 1, DayNightPhase.Day, 29.5f);
            Assert.IsTrue(tracker.FiredWarning60);
            Assert.IsTrue(tracker.FiredWarning30);

            tracker.Adopt(2, DayNightPhase.Day, 200f);
            Assert.IsFalse(tracker.FiredWarning60);
            Assert.IsFalse(tracker.FiredWarning30);
            Assert.AreEqual(-1, tracker.LastTickSecond);
            Assert.AreEqual(new[] { SfxId.TimeWarning60 }, Collect(tracker, 2, DayNightPhase.Day, 59.5f).ToArray());
            Assert.AreEqual(new[] { SfxId.TimeWarning30 }, Collect(tracker, 2, DayNightPhase.Day, 29.5f).ToArray());
        }

        [Test]
        public void TimeWarningTracker_TickDisabled_SuppressesTicksOnly()
        {
            var tracker = new TimeWarningTracker();
            tracker.Adopt(1, DayNightPhase.Day, 200f);
            Assert.AreEqual(new[] { SfxId.TimeWarning60 }, Collect(tracker, 1, DayNightPhase.Day, 59.5f, false).ToArray());
            Assert.AreEqual(new[] { SfxId.TimeWarning30 }, Collect(tracker, 1, DayNightPhase.Day, 29.5f, false).ToArray());

            Assert.IsEmpty(Collect(tracker, 1, DayNightPhase.Day, 9.9f, false), "Ticks must be silent when disabled.");
            Assert.IsEmpty(Collect(tracker, 1, DayNightPhase.Day, 8.9f, false));
            Assert.AreEqual(new[] { SfxId.TimeCountdownTick }, Collect(tracker, 1, DayNightPhase.Day, 7.9f, true).ToArray(),
                "Re-enabling ticks resumes on the next second boundary.");
        }

        [Test]
        public void TimeWarningTracker_Night_IsSilent()
        {
            var tracker = new TimeWarningTracker();
            tracker.Adopt(1, DayNightPhase.Night, -1f);
            Assert.IsEmpty(Collect(tracker, 1, DayNightPhase.Night, -1f));
            Assert.IsEmpty(Collect(tracker, 1, DayNightPhase.Night, 5f));
            Assert.IsTrue(tracker.FiredWarning60);
            Assert.IsTrue(tracker.FiredWarning30);
        }
    }
}
