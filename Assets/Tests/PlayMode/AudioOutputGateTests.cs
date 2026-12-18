using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Global sound switch tests (user decision 2026-12-18): designed SFX are ON by default, the
    /// Settings toggle can still mute/unmute, and no background/ambience loops are ever started.
    /// </summary>
    public class AudioOutputGateTests
    {
        private GameObject _managerGo;
        private AudioManager _manager;
        private GameObject _directorGo;
        private GameObject _panelGo;
        private AudioSettingsPanel _panel;

        private void CreateManager()
        {
            AudioSettingsStore.ResetAll();
            _managerGo = new GameObject("AudioGateManagerTest");
            _managerGo.AddComponent<AudioListener>();
            _manager = _managerGo.AddComponent<AudioManager>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_panelGo != null) Object.Destroy(_panelGo);
            if (_directorGo != null) Object.Destroy(_directorGo);
            if (_managerGo != null) Object.Destroy(_managerGo);
            yield return null;
            AudioSettingsStore.ResetAll();
            AudioOutputGate.Apply();
            ProceduralSynth.ClearCache();
        }

        [UnityTest]
        public IEnumerator Default_IsSoundOn_ListenerVolumeFull_AndManagerPlaysSounds()
        {
            CreateManager();
            yield return null;

            Assert.IsTrue(AudioSettingsStore.PlaybackEnabled, "Designed procedural SFX are ON by default.");
            Assert.IsFalse(AudioOutputGate.IsMuted);
            Assert.AreEqual(AudioOutputGate.UnmutedListenerVolume, AudioListener.volume, 0.0001f, "Listener volume must be full by default.");
            Assert.IsFalse(AudioListener.pause, "Listener must not be paused.");

            Assert.IsTrue(_manager.Play2D(SfxId.FarmSow));
            Assert.AreEqual(1, _manager.PlayCount);
            Assert.AreEqual(SfxId.FarmSow, _manager.LastPlayedSfx);

            bool anyPlaying = false;
            foreach (AudioSource source in _managerGo.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.isPlaying)
                {
                    anyPlaying = true;
                    break;
                }
            }

            Assert.IsTrue(anyPlaying, "By default the pooled AudioSource must actually play.");
        }

        [UnityTest]
        public IEnumerator MutePlayback_ZeroesListener_AndSkipsPlays_ThenUnmutePlaysAgain()
        {
            CreateManager();
            yield return null;

            AudioSettingsStore.PlaybackEnabled = false;
            _manager.RefreshSettings();
            yield return null;
            Assert.IsTrue(AudioOutputGate.IsMuted);
            Assert.AreEqual(0f, AudioListener.volume, 0.0001f, "Muting must zero the listener volume immediately.");

            Assert.IsTrue(_manager.Play2D(SfxId.PlayerJump));
            Assert.AreEqual(1, _manager.PlayCount);
            Assert.AreEqual(SfxId.PlayerJump, _manager.LastPlayedSfx, "Hooks still update while muted.");
            foreach (AudioSource source in _managerGo.GetComponentsInChildren<AudioSource>(true))
            {
                Assert.IsFalse(source.isPlaying, "No AudioSource may start while muted.");
            }

            AudioSettingsStore.PlaybackEnabled = true;
            _manager.RefreshSettings();
            yield return null;
            Assert.IsFalse(AudioOutputGate.IsMuted);
            Assert.AreEqual(AudioOutputGate.UnmutedListenerVolume, AudioListener.volume, 0.0001f);

            Assert.IsTrue(_manager.Play2D(SfxId.PlayerLand));
            bool anyPlaying = false;
            foreach (AudioSource source in _managerGo.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.isPlaying)
                {
                    anyPlaying = true;
                    break;
                }
            }

            Assert.IsTrue(anyPlaying, "After unmuting the pooled AudioSource must play again.");
        }

        [Test]
        public void LegacyMutedKey_IsIgnored_NewDefaultIsOn()
        {
            AudioSettingsStore.ResetAll();
            PlayerPrefs.SetInt(AudioSettingsStore.LegacyPlaybackEnabledKey, 0);
            Assert.IsTrue(AudioSettingsStore.PlaybackEnabled, "Old temporary mute save (mh.audio.playback=0) must not keep the game muted.");

            AudioSettingsStore.PlaybackEnabled = false;
            Assert.IsFalse(PlayerPrefs.HasKey(AudioSettingsStore.LegacyPlaybackEnabledKey), "Set writes the new key and removes the legacy key.");
            Assert.IsFalse(AudioSettingsStore.PlaybackEnabled, "Explicit mute via the new key is respected.");
            AudioSettingsStore.PlaybackEnabled = true;
            Assert.IsTrue(AudioSettingsStore.PlaybackEnabled);
            AudioSettingsStore.ResetAll();
        }

        [Test]
        public void ResetAll_RestoresEnabledDefault()
        {
            AudioSettingsStore.PlaybackEnabled = false;
            Assert.IsFalse(AudioSettingsStore.PlaybackEnabled);
            AudioSettingsStore.ResetAll();
            Assert.IsTrue(AudioSettingsStore.PlaybackEnabled, "Reset returns to the new default: sound ON.");
            Assert.IsFalse(AudioOutputGate.IsMuted);
            AudioOutputGate.Apply();
            Assert.AreEqual(AudioOutputGate.UnmutedListenerVolume, AudioListener.volume, 0.0001f);
        }

        [UnityTest]
        public IEnumerator AudioDirector_NeverStartsAmbienceLoops_EvenWhenSoundIsOn()
        {
            CreateManager();
            _directorGo = new GameObject("AudioGateDirectorTest");
            AudioDirector director = _directorGo.AddComponent<AudioDirector>();
            GameObject cycleGo = new GameObject("GateCycleTest");
            DayNightCycle cycle = cycleGo.AddComponent<DayNightCycle>();
            director.Bind(cycle);
            yield return null;
            yield return null;

            Assert.IsTrue(AudioSettingsStore.PlaybackEnabled);
            Assert.IsFalse(AudioDirector.AmbienceLoopsEnabled, "Ambience beds and depth layer are disabled by design.");
            Assert.IsFalse(director.IsAmbienceActive, "Director must not start any background loop.");
            Assert.IsNull(director.ActiveAmbienceClip);
            Assert.AreEqual(0, _directorGo.GetComponentsInChildren<AudioSource>(true).Length, "No ambience AudioSources are created.");
            Assert.AreEqual("Day", director.ActiveSnapshotName, "Snapshot state still tracks the phase.");

            Object.Destroy(cycleGo);
        }

        [UnityTest]
        public IEnumerator AudioSettingsPanel_PlaybackToggle_FlipsStoreLabelAndGate()
        {
            CreateManager();
            _panelGo = new GameObject("AudioGatePanelRoot");
            _panel = _panelGo.AddComponent<AudioSettingsPanel>();
            _panel.Open();
            yield return null;

            Button toggle = _panel.transform.Find("SettingsPanel/" + AudioSettingsPanel.PlaybackToggleButtonName).GetComponent<Button>();
            Assert.IsNotNull(toggle, "Settings panel must expose the Game Sound toggle.");
            Assert.AreEqual(AudioSettingsPanel.PlaybackOnLabel, toggle.transform.Find("Label").GetComponent<Text>().text,
                "Default label must show sound ON.");
            Assert.AreEqual(AudioOutputGate.UnmutedListenerVolume, AudioListener.volume, 0.0001f);

            toggle.onClick.Invoke();
            Assert.IsFalse(AudioSettingsStore.PlaybackEnabled, "First click mutes game sound.");
            Assert.AreEqual(AudioSettingsPanel.PlaybackOffLabel, toggle.transform.Find("Label").GetComponent<Text>().text);
            Assert.AreEqual(0f, AudioListener.volume, 0.0001f);

            toggle.onClick.Invoke();
            Assert.IsTrue(AudioSettingsStore.PlaybackEnabled, "Second click turns game sound back on.");
            Assert.AreEqual(AudioSettingsPanel.PlaybackOnLabel, toggle.transform.Find("Label").GetComponent<Text>().text);
            Assert.AreEqual(AudioOutputGate.UnmutedListenerVolume, AudioListener.volume, 0.0001f);
            Assert.AreEqual(SfxId.UiConfirm, _manager.LastPlayedSfx);
        }
    }
}
