using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class BellToneTests
    {
        [Test]
        public void CreateNightBell_HasExpectedClipShape()
        {
            AudioClip clip = BellTone.CreateNightBell();
            Assert.IsNotNull(clip);
            Assert.AreEqual(1, clip.channels);
            Assert.AreEqual(BellTone.SampleRate, clip.frequency);
            Assert.AreEqual(BellTone.NightBellDurationSeconds, clip.length, 0.01f);
            Assert.Less(BellTone.NightBellFrequency, BellTone.DawnChimeFrequency, "Night bell is lower-pitched than the dawn chime.");
            UnityEngine.Object.DestroyImmediate(clip);
        }

        [Test]
        public void CreateDawnChime_IsShorterAndHigherThanNightBell()
        {
            AudioClip clip = BellTone.CreateDawnChime();
            Assert.IsNotNull(clip);
            Assert.AreEqual(BellTone.DawnChimeDurationSeconds, clip.length, 0.01f);
            Assert.Less(clip.length, BellTone.NightBellDurationSeconds);
            Assert.Greater(BellTone.DawnChimeFrequency, BellTone.NightBellFrequency);
            UnityEngine.Object.DestroyImmediate(clip);
        }

        [Test]
        public void GeneratedClip_HasAudibleEnergy_AndDecaysToSilence()
        {
            AudioClip clip = BellTone.Create("TestBell", 440f, 0.5f);
            int sampleCount = Mathf.CeilToInt(0.5f * BellTone.SampleRate);
            Assert.AreEqual(sampleCount, clip.samples);
            var data = new float[sampleCount];
            Assert.IsTrue(clip.GetData(data, 0));
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            Assert.Greater(peak, 0.05f, "Bell must be audible.");
            Assert.Less(peak, 1f, "Bell must not clip.");
            Assert.Less(Mathf.Abs(data[0]), 0.001f, "Attack ramp must start near silence (no click).");
            int tailStart = Mathf.Max(0, data.Length - 200);
            for (int i = tailStart; i < data.Length; i++)
                Assert.Less(Mathf.Abs(data[i]), 0.01f, "Tail must decay to silence.");
            UnityEngine.Object.DestroyImmediate(clip);
        }
    }
}
