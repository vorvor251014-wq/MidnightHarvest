using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class FarmDeniedAudioTests
    {
        private GameObject _audioGo;
        private GameObject _componentGo;
        private AudioManager _audio;
        private FarmDeniedAudio _denied;

        private void CreateAudioManager()
        {
            AudioSettingsStore.ResetAll();
            _audioGo = new GameObject("AudioManagerTest");
            _audioGo.AddComponent<AudioListener>();
            _audio = _audioGo.AddComponent<AudioManager>();
        }

        private void CreateComponent()
        {
            _componentGo = new GameObject("FarmDeniedAudioTest");
            _denied = _componentGo.AddComponent<FarmDeniedAudio>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_componentGo != null)
            {
                Object.Destroy(_componentGo);
            }

            if (_audioGo != null)
            {
                Object.Destroy(_audioGo);
            }

            yield return null;
            AudioSettingsStore.ResetAll();
            ProceduralSynth.ClearCache();
        }

        [Test]
        public void ShouldPlayDenied_OnlyWhenPromptTargetsPlotButIsBlocked()
        {
            var actionable = new FarmPrompt(true, 0, FarmAction.Sow, FarmActionResult.Ok, "Field 1 · Square 1: [E] Sow seed");
            var outOfSeeds = new FarmPrompt(true, 0, FarmAction.Sow, FarmActionResult.NoSeeds, "Field 1 · Square 1: Out of seeds");
            var closed = new FarmPrompt(true, 2, FarmAction.Water, FarmActionResult.FarmClosed, "Farm closed at night");

            Assert.IsFalse(FarmDeniedAudio.ShouldPlayDenied(actionable));
            Assert.IsFalse(FarmDeniedAudio.ShouldPlayDenied(FarmPrompt.None));
            Assert.IsTrue(FarmDeniedAudio.ShouldPlayDenied(outOfSeeds));
            Assert.IsTrue(FarmDeniedAudio.ShouldPlayDenied(closed));
        }

        [UnityTest]
        public IEnumerator TryPlayDenied_PlaysFarmDenied_OnlyForBlockedPrompts()
        {
            CreateAudioManager();
            CreateComponent();
            yield return null;

            var actionable = new FarmPrompt(true, 0, FarmAction.Water, FarmActionResult.Ok, "Field 1 · Square 1: [E] Water");
            Assert.IsFalse(_denied.TryPlayDenied(actionable));
            Assert.AreEqual(0, _audio.PlayCount);

            var blocked = new FarmPrompt(true, 1, FarmAction.Fertilize, FarmActionResult.NoFertilizer, "Field 1 · Square 2: Watered - grows overnight");
            Assert.IsTrue(_denied.TryPlayDenied(blocked));
            Assert.AreEqual(1, _audio.PlayCount);
            Assert.AreEqual(SfxId.FarmDenied, _audio.LastPlayedSfx);
            Assert.IsFalse(_audio.LastPlayUsed3D, "Farm denied feedback is local 2D only.");
        }

        [UnityTest]
        public IEnumerator TryPlayDenied_IsSafeWithoutAudioManager()
        {
            if (AudioManager.Instance != null)
            {
                Object.Destroy(AudioManager.Instance.gameObject);
            }

            yield return null;
            CreateComponent();
            yield return null;
            var blocked = new FarmPrompt(true, 0, FarmAction.Sow, FarmActionResult.NoSeeds, "Field 1 · Square 1: Out of seeds");
            Assert.DoesNotThrow(() => Assert.IsTrue(_denied.TryPlayDenied(blocked)));
        }
    }
}

