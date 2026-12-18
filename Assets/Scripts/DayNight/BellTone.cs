using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// DAYNIGHT-PLACEHOLDER: generates short procedural bell/chime clips (no audio assets in the
    /// greybox project). Plan 10 replaces these with real audio assets.
    /// </summary>
    public static class BellTone
    {
        public const int SampleRate = 44100;
        public const float NightBellFrequency = 392f;   // G4 - lower curfew bell
        public const float DawnChimeFrequency = 523.25f; // C5 - brighter morning chime
        public const float NightBellDurationSeconds = 2.0f;
        public const float DawnChimeDurationSeconds = 1.2f;

        public static AudioClip Create(string name, float baseFrequency, float durationSeconds)
        {
            int sampleCount = Mathf.Max(1, Mathf.CeilToInt(durationSeconds * SampleRate));
            var samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / SampleRate;
                float attack = Mathf.Clamp01(t / 0.005f);
                float decay = Mathf.Exp(-4f * t);
                float fadeOut = Mathf.Clamp01((durationSeconds - t) / (durationSeconds * 0.25f));
                float envelope = 0.32f * attack * decay * fadeOut;
                float wave = Mathf.Sin(2f * Mathf.PI * baseFrequency * t)
                    + 0.45f * Mathf.Sin(2f * Mathf.PI * baseFrequency * 2f * t)
                    + 0.22f * Mathf.Sin(2f * Mathf.PI * baseFrequency * 3.01f * t)
                    + 0.10f * Mathf.Sin(2f * Mathf.PI * baseFrequency * 4.2f * t);
                samples[i] = envelope * wave;
            }

            AudioClip clip = AudioClip.Create(name, sampleCount, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static AudioClip CreateNightBell()
        {
            return Create("NightBell", NightBellFrequency, NightBellDurationSeconds);
        }

        public static AudioClip CreateDawnChime()
        {
            return Create("DawnChime", DawnChimeFrequency, DawnChimeDurationSeconds);
        }
    }
}
