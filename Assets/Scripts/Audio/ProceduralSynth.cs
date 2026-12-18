using System.Collections.Generic;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Procedural sound synthesis for Midnight Harvest's greybox build (SoundDesignDoc §3, §7).
    /// Everything is rendered as pure float[] samples so PlayMode tests can assert on the waveform
    /// without an audio device; AudioClip objects are created lazily and cached per (SfxId, variant).
    /// Sound recipes live in ProceduralSfxTable.
    /// </summary>
    public static class ProceduralSynth
    {
        public const int SampleRate = 44100;
        private const int KeyStride = 1000;

        private static readonly Dictionary<int, float[]> SampleCache = new Dictionary<int, float[]>();
        private static readonly Dictionary<int, AudioClip> ClipCache = new Dictionary<int, AudioClip>();

        public static float[] Render(SfxId id, int variant = 0)
        {
            int safeVariant = SafeVariant(id, variant);
            int key = ((int)id * KeyStride) + safeVariant;
            if (SampleCache.TryGetValue(key, out float[] cached) && cached != null)
            {
                return cached;
            }

            float[] samples = ProceduralSfxTable.Render(id, safeVariant);
            if (samples == null || samples.Length == 0)
            {
                samples = new float[SampleRate / 20]; // 50 ms silence for unknown ids
            }

            SampleCache[key] = samples;
            return samples;
        }

        public static AudioClip GetClip(SfxId id, int variant = 0)
        {
            int safeVariant = SafeVariant(id, variant);
            int key = ((int)id * KeyStride) + safeVariant;
            if (ClipCache.TryGetValue(key, out AudioClip cached) && cached != null)
            {
                return cached;
            }

            float[] samples = Render(id, safeVariant);
            AudioClip clip = AudioClip.Create(id + "_v" + safeVariant, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            ClipCache[key] = clip;
            return clip;
        }

        public static void ClearCache()
        {
            foreach (KeyValuePair<int, AudioClip> pair in ClipCache)
            {
                if (pair.Value != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(pair.Value);
                    else UnityEngine.Object.DestroyImmediate(pair.Value);
                }
            }

            ClipCache.Clear();
            SampleCache.Clear();
        }

        public static int SafeVariant(SfxId id, int variant)
        {
            int variants = SfxDefs.Get(id).Variants;
            if (variants <= 1)
            {
                return 0;
            }

            int v = variant % variants;
            return v < 0 ? v + variants : v;
        }

        public static Rng CreateRng(SfxId id, int variant)
        {
            return new Rng(((int)id * 7919) + (variant * 104729) + 17);
        }

        // ---------- buffer + DSP helpers ----------

        public static int SecondsToSamples(float seconds)
        {
            return Mathf.Max(1, Mathf.CeilToInt(seconds * SampleRate));
        }

        public static float[] NewBuffer(float seconds)
        {
            return new float[SecondsToSamples(seconds)];
        }

        public static void Mix(float[] destination, float[] source, float offsetSeconds, float gain)
        {
            int offset = Mathf.RoundToInt(offsetSeconds * SampleRate);
            for (int i = 0; i < source.Length; i++)
            {
                int d = offset + i;
                if (d < 0)
                {
                    continue;
                }

                if (d >= destination.Length)
                {
                    break;
                }

                destination[d] += source[i] * gain;
            }
        }

        public static float OnePoleCoef(float cutoffHz)
        {
            float c = Mathf.Clamp(cutoffHz, 1f, SampleRate * 0.45f);
            return 1f - Mathf.Exp(-2f * Mathf.PI * c / SampleRate);
        }

        public static void ApplyLowPass(float[] samples, float cutoffHz)
        {
            float a = OnePoleCoef(cutoffHz);
            float y = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                y += a * (samples[i] - y);
                samples[i] = y;
            }
        }

        public static void ApplyHighPass(float[] samples, float cutoffHz)
        {
            float a = OnePoleCoef(cutoffHz);
            float previousX = 0f;
            float previousY = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float x = samples[i];
                float y = a * (previousY + x - previousX);
                previousX = x;
                previousY = y;
                samples[i] = y;
            }
        }

        public static void ApplyBandPass(float[] samples, float lowHz, float highHz)
        {
            if (lowHz > 0f)
            {
                ApplyHighPass(samples, lowHz);
            }

            if (highHz > 0f)
            {
                ApplyLowPass(samples, highHz);
            }
        }

        public static void ApplyFadeEdges(float[] samples, float fadeInSeconds, float fadeOutSeconds)
        {
            int fadeIn = Mathf.Min(samples.Length, Mathf.RoundToInt(fadeInSeconds * SampleRate));
            int fadeOut = Mathf.Min(samples.Length, Mathf.RoundToInt(fadeOutSeconds * SampleRate));
            for (int i = 0; i < fadeIn; i++)
            {
                samples[i] *= i / (float)fadeIn;
            }

            for (int i = 0; i < fadeOut; i++)
            {
                int index = samples.Length - 1 - i;
                samples[index] *= i / (float)fadeOut;
            }
        }

        public static float PeakOf(float[] samples)
        {
            float peak = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float a = samples[i] < 0f ? -samples[i] : samples[i];
                if (a > peak)
                {
                    peak = a;
                }
            }

            return peak;
        }

        public static void NormalizePeak(float[] samples, float targetPeak)
        {
            float peak = PeakOf(samples);
            if (peak < 1e-6f)
            {
                return;
            }

            float scale = targetPeak / peak;
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] *= scale;
            }
        }

        /// <summary>Adds a sine tone with a linear frequency glide and exponential decay envelope.</summary>
        public static void AddSineTone(float[] dst, float startSeconds, float durationSeconds, float freqStart, float freqEnd, float gain, float attackSeconds, float decayTauSeconds)
        {
            int start = Mathf.Max(0, Mathf.RoundToInt(startSeconds * SampleRate));
            int length = Mathf.Max(1, Mathf.RoundToInt(durationSeconds * SampleRate));
            int end = Mathf.Min(dst.Length, start + length);
            double phase = 0.0;
            for (int i = start; i < end; i++)
            {
                int local = i - start;
                float u = local / (float)length;
                float t = local / (float)SampleRate;
                float freq = freqStart + (freqEnd - freqStart) * u;
                phase += 2.0 * System.Math.PI * freq / SampleRate;
                float attack = attackSeconds <= 0f ? 1f : Mathf.Clamp01(t / attackSeconds);
                float decay = decayTauSeconds > 0f ? Mathf.Exp(-t / decayTauSeconds) : 1f;
                float release = Mathf.Clamp01((durationSeconds - t) / 0.008f);
                dst[i] += (float)System.Math.Sin(phase) * gain * attack * decay * release;
            }
        }

        /// <summary>Adds a train of short noise grains (seed scatter / fertilizer pour).</summary>
        public static void AddGrains(float[] dst, ref Rng rng, float startSeconds, int count, float spacingMinSeconds, float spacingMaxSeconds, float lengthMinSeconds, float lengthMaxSeconds, float gainMin, float gainMax)
        {
            float cursor = startSeconds;
            for (int g = 0; g < count; g++)
            {
                float grainStart = cursor + rng.Range(0f, spacingMinSeconds * 0.35f);
                float length = rng.Range(lengthMinSeconds, lengthMaxSeconds);
                float gain = rng.Range(gainMin, gainMax);
                int start = Mathf.RoundToInt(grainStart * SampleRate);
                int samples = Mathf.Max(1, Mathf.RoundToInt(length * SampleRate));
                float decayTau = Mathf.Max(0.001f, length * 0.35f);
                for (int i = 0; i < samples; i++)
                {
                    int d = start + i;
                    if (d < 0)
                    {
                        continue;
                    }

                    if (d >= dst.Length)
                    {
                        break;
                    }

                    float t = i / (float)SampleRate;
                    float attack = Mathf.Clamp01(t / 0.002f);
                    float decay = Mathf.Exp(-t / decayTau);
                    dst[d] += rng.Range(-1f, 1f) * gain * attack * decay;
                }

                cursor += rng.Range(spacingMinSeconds, spacingMaxSeconds);
            }
        }

        /// <summary>Adds a short sine-sweep bird chirp with a Hann envelope.</summary>
        public static void AddChirp(float[] dst, ref Rng rng, float startSeconds, float frequencyStart, float frequencyEnd, float durationSeconds, float gain)
        {
            int start = Mathf.Max(0, Mathf.RoundToInt(startSeconds * SampleRate));
            int length = Mathf.Max(1, Mathf.RoundToInt(durationSeconds * SampleRate));
            int end = Mathf.Min(dst.Length, start + length);
            double phase = 0.0;
            for (int i = start; i < end; i++)
            {
                float u = (i - start) / (float)length;
                float t = (i - start) / (float)SampleRate;
                float freq = frequencyStart + (frequencyEnd - frequencyStart) * u;
                phase += 2.0 * System.Math.PI * freq / SampleRate;
                float env = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * Mathf.Clamp01(t / durationSeconds));
                dst[i] += (float)System.Math.Sin(phase) * gain * env;
            }
        }
    }

    /// <summary>Deterministic xorshift RNG used by the procedural recipes (seeded per SfxId + variant).</summary>
    public struct Rng
    {
        private uint _state;

        public Rng(int seed)
        {
            _state = unchecked((uint)seed * 2654435761u);
            if (_state == 0u)
            {
                _state = 0x9E3779B9u;
            }
        }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        public float Next01()
        {
            return (NextUInt() & 0x00FFFFFFu) / 16777216f;
        }

        public float Range(float min, float max)
        {
            return min + (max - min) * Next01();
        }

        public int NextInt(int maxExclusive)
        {
            return maxExclusive <= 1 ? 0 : (int)(NextUInt() % (uint)maxExclusive);
        }
    }
}
