using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class AudioManagerTests
    {
        private const string MixerResourcePath = "Audio/AudioMixer";
        private GameObject _go;
        private AudioManager _manager;

        private void CreateManager()
        {
            _go = new GameObject("AudioManagerTest");
            _go.AddComponent<AudioListener>();
            _manager = _go.AddComponent<AudioManager>();
        }

        private static AudioMixer LoadMixer()
        {
            AudioMixer mixer = Resources.Load<AudioMixer>(MixerResourcePath);
            Assert.IsNotNull(mixer, "Missing Resources/Audio/AudioMixer.mixer");
            return mixer;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_go != null)
            {
                UnityEngine.Object.Destroy(_go);
            }

            yield return null;
            AudioSettingsStore.ResetAll();
            ProceduralSynth.ClearCache();
        }

        [UnityTest]
        public IEnumerator DefaultVolumes_MatchApprovedMix_WhenNoSavedSettings()
        {
            AudioSettingsStore.ResetAll();
            CreateManager();
            yield return null;
            Assert.AreEqual(0.8f, _manager.MasterVolume, 0.0001f);
            Assert.AreEqual(0.6f, _manager.MusicVolume, 0.0001f);
            Assert.AreEqual(0.5f, _manager.AmbienceVolume, 0.0001f);
            Assert.AreEqual(0.8f, _manager.SfxVolume, 0.0001f);
            Assert.AreEqual(0.7f, _manager.UiVolume, 0.0001f);
            Assert.AreSame(_manager, AudioManager.Instance);
            Assert.AreEqual(AudioManager.Pool2DSize, 16);
            Assert.AreEqual(AudioManager.Pool3DSize, 16);
            Assert.IsFalse(_manager.HasMixer, "A freshly created manager has no mixer until one is configured.");
        }

        [UnityTest]
        public IEnumerator Play2D_PlaysOnce_ThenCooldownBlocksImmediateRepeat()
        {
            AudioSettingsStore.ResetAll();
            CreateManager();
            yield return null;

            Assert.IsTrue(_manager.Play2D(SfxId.FarmSow));
            Assert.AreEqual(1, _manager.PlayCount);
            Assert.AreEqual(SfxId.FarmSow, _manager.LastPlayedSfx);
            Assert.IsFalse(_manager.LastPlayUsed3D);

            Assert.IsFalse(_manager.Play2D(SfxId.FarmSow), "Cooldown (0.06 s) must block an immediate repeat.");
            Assert.AreEqual(1, _manager.PlayCount);

            yield return new WaitForSecondsRealtime(0.1f);
            Assert.IsTrue(_manager.Play2D(SfxId.FarmSow), "After cooldown the sound must be allowed again.");
            Assert.AreEqual(2, _manager.PlayCount);
        }

        [UnityTest]
        public IEnumerator PlayAt_Uses3DPool_AtTheRequestedWorldPosition()
        {
            AudioSettingsStore.ResetAll();
            CreateManager();
            yield return null;

            Vector3 position = new Vector3(3f, 0f, -4f);
            Assert.IsTrue(_manager.PlayAt(SfxId.FarmHarvest, position));
            Assert.IsTrue(_manager.LastPlayUsed3D);

            bool found3D = false;
            foreach (AudioSource source in _go.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.spatialBlend >= 0.99f && (source.transform.position - position).sqrMagnitude < 0.0001f)
                {
                    found3D = true;
                    break;
                }
            }

            Assert.IsTrue(found3D, "PlayAt must move a 3D pooled source to the world position.");
        }

        [UnityTest]
        public IEnumerator UiSound_UsesUiGroupTimesMaster_WithoutMixer()
        {
            AudioSettingsStore.ResetAll();
            CreateManager();
            yield return null;
            _manager.MasterVolume = 0.8f;
            _manager.UiVolume = 0.7f;

            Assert.IsTrue(_manager.Play2D(SfxId.UiClick));
            float expected = SfxDefs.Get(SfxId.UiClick).LinearVolume * 0.8f * 0.7f;
            Assert.AreEqual(expected, _manager.LastPlayedVolume, 0.001f);
        }

        [UnityTest]
        public IEnumerator SfxFacade_IsSilentNoOp_WhenNoManagerExists()
        {
            if (AudioManager.Instance != null)
            {
                UnityEngine.Object.Destroy(AudioManager.Instance.gameObject);
            }

            yield return null;
            Assert.IsNull(AudioManager.Instance);
            Assert.IsFalse(Sfx.Play2D(SfxId.UiClick));
            Assert.IsFalse(Sfx.PlayAt(SfxId.FarmSow, Vector3.zero));
        }

        [UnityTest]
        public IEnumerator MaxConcurrent_BlocksOverlappingSameSound_UntilClipEnds()
        {
            AudioSettingsStore.ResetAll();
            CreateManager();
            yield return null;

            Assert.IsTrue(_manager.Play2D(SfxId.PlayerJump), "First jump plays.");
            yield return new WaitForSecondsRealtime(0.07f); // past cooldown (0.05 s); 0.16 s clip still running
            Assert.IsFalse(_manager.Play2D(SfxId.PlayerJump), "Overlapping jump must be blocked by MaxConcurrent = 1.");
            yield return new WaitForSecondsRealtime(0.30f);
            Assert.IsTrue(_manager.Play2D(SfxId.PlayerJump), "Once the clip ends the jump must play again.");
        }

        [UnityTest]
        public IEnumerator DelayedPlay2D_PlaysAtRequestedDelay_AndRespectsCooldown()
        {
            AudioSettingsStore.ResetAll();
            CreateManager();
            yield return null;

            Assert.IsTrue(_manager.Play2D(SfxId.TimeNewDaySting, 1f, 0.05f));
            Assert.AreEqual(1, _manager.PlayCount);
            Assert.IsFalse(_manager.Play2D(SfxId.TimeNewDaySting, 1f, 0.05f), "Cooldown must still apply to delayed plays.");
            Assert.AreEqual(1, _manager.PlayCount);
        }

        // ---------- Phase B: AudioMixer ----------

        [Test]
        public void LinearToDb_MapsVolumesWithMuteFloor()
        {
            Assert.AreEqual(0f, AudioManager.LinearToDb(1f), 0.001f);
            Assert.AreEqual(-6.0206f, AudioManager.LinearToDb(0.5f), 0.01f);
            Assert.AreEqual(-1.9382f, AudioManager.LinearToDb(0.8f), 0.01f);
            Assert.AreEqual(AudioManager.MinVolumeDb, AudioManager.LinearToDb(0f), 0.001f);
            Assert.AreEqual(AudioManager.MinVolumeDb, AudioManager.LinearToDb(-1f), 0.001f);
        }

        [UnityTest]
        public IEnumerator ConfigureMixer_ExposesFiveGroups_AndPushesSavedVolumes()
        {
            AudioSettingsStore.ResetAll();
            CreateManager();
            yield return null;

            AudioMixer mixer = LoadMixer();
            _manager.ConfigureMixer(mixer);
            yield return null;

            Assert.IsTrue(_manager.HasMixer);
            Assert.AreSame(mixer, _manager.Mixer);
            Assert.AreEqual("SFX", _manager.MixerGroupFor(SfxGroup.Sfx) != null ? _manager.MixerGroupFor(SfxGroup.Sfx).name : null);
            Assert.AreEqual("UI", _manager.MixerGroupFor(SfxGroup.Ui) != null ? _manager.MixerGroupFor(SfxGroup.Ui).name : null);
            Assert.AreEqual("Ambience", _manager.MixerGroupFor(SfxGroup.Ambience) != null ? _manager.MixerGroupFor(SfxGroup.Ambience).name : null);
            Assert.AreEqual("Music", _manager.MixerGroupFor(SfxGroup.Music) != null ? _manager.MixerGroupFor(SfxGroup.Music).name : null);

            AssertMixerValue(mixer, AudioManager.MasterParam, AudioManager.LinearToDb(0.8f));
            AssertMixerValue(mixer, AudioManager.MusicParam, AudioManager.LinearToDb(0.6f));
            AssertMixerValue(mixer, AudioManager.AmbienceParam, AudioManager.LinearToDb(0.5f));
            AssertMixerValue(mixer, AudioManager.SfxParam, AudioManager.LinearToDb(0.8f));
            AssertMixerValue(mixer, AudioManager.UiParam, AudioManager.LinearToDb(0.7f));
        }

        [UnityTest]
        public IEnumerator ConfigureMixer_VolumeSetter_UpdatesExposedParameter()
        {
            AudioSettingsStore.ResetAll();
            CreateManager();
            yield return null;
            AudioMixer mixer = LoadMixer();
            _manager.ConfigureMixer(mixer);
            yield return null;

            _manager.SfxVolume = 0.25f;
            yield return null;
            AssertMixerValue(mixer, AudioManager.SfxParam, AudioManager.LinearToDb(0.25f));

            _manager.MasterVolume = 0f;
            yield return null;
            AssertMixerValue(mixer, AudioManager.MasterParam, AudioManager.MinVolumeDb);
        }

        [UnityTest]
        public IEnumerator ConfigureMixer_RoutesSoundsToBusGroups_AndSkipsCodeMultipliers()
        {
            AudioSettingsStore.ResetAll();
            CreateManager();
            yield return null;
            AudioMixer mixer = LoadMixer();
            _manager.ConfigureMixer(mixer);
            yield return null;

            Assert.IsTrue(_manager.Play2D(SfxId.UiClick));
            Assert.AreEqual(SfxDefs.Get(SfxId.UiClick).LinearVolume, _manager.LastPlayedVolume, 0.001f,
                "With a mixer, Master x UI volumes come from the mixer, not from code multipliers.");

            bool routedUi = false;
            foreach (AudioSource source in _go.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.outputAudioMixerGroup != null && source.outputAudioMixerGroup.name == "UI" && source.clip != null)
                {
                    routedUi = true;
                    break;
                }
            }

            Assert.IsTrue(routedUi, "A 2D UI one-shot must be routed to the mixer UI group.");

            Vector3 position = new Vector3(2f, 0f, -1f);
            Assert.IsTrue(_manager.PlayAt(SfxId.FarmHarvest, position));
            bool routedSfx = false;
            foreach (AudioSource source in _go.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.outputAudioMixerGroup != null
                    && source.outputAudioMixerGroup.name == "SFX"
                    && (source.transform.position - position).sqrMagnitude < 0.0001f)
                {
                    routedSfx = true;
                    break;
                }
            }

            Assert.IsTrue(routedSfx, "A 3D world one-shot must be routed to the mixer SFX group.");
        }

        [UnityTest]
        public IEnumerator ConfigureMixer_DetachFallsBackToCodeVolumes()
        {
            AudioSettingsStore.ResetAll();
            CreateManager();
            yield return null;
            AudioMixer mixer = LoadMixer();
            _manager.ConfigureMixer(mixer);
            yield return null;

            _manager.ConfigureMixer(null);
            yield return null;
            Assert.IsFalse(_manager.HasMixer);
            Assert.IsNull(_manager.MixerGroupFor(SfxGroup.Ui));
            Assert.IsTrue(_manager.Play2D(SfxId.UiClick));
            float expected = SfxDefs.Get(SfxId.UiClick).LinearVolume * 0.8f * 0.7f;
            Assert.AreEqual(expected, _manager.LastPlayedVolume, 0.001f);
        }

        [UnityTest]
        public IEnumerator TransitionToSnapshot_KnowsDesignSnapshots_AndRejectsUnknown()
        {
            AudioSettingsStore.ResetAll();
            CreateManager();
            yield return null;
            AudioMixer mixer = LoadMixer();
            _manager.ConfigureMixer(mixer);
            yield return null;

            string[] names = { "Default", "Day", "Night", "Dungeon", "TaxTension", "Menu" };
            foreach (string name in names)
            {
                Assert.IsTrue(_manager.TransitionToSnapshot(name, 0f), "Snapshot '" + name + "' must exist in AudioMixer.mixer.");
            }

            Assert.IsFalse(_manager.TransitionToSnapshot("DoesNotExist", 0f));
            Assert.IsFalse(_manager.TransitionToSnapshot("", 0f));
        }

        private static void AssertMixerValue(AudioMixer mixer, string param, float expectedDb)
        {
            float value;
            Assert.IsTrue(mixer.GetFloat(param, out value), "Exposed parameter '" + param + "' must exist on AudioMixer.");
            Assert.AreEqual(expectedDb, value, 0.05f, "Mixer parameter '" + param + "' value.");
        }
    }
}
