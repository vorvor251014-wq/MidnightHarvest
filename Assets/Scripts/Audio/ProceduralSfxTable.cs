using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Phase A (P0) procedural recipes from SoundDesignDoc §4 and §7. Every recipe is deterministic
    /// for a given (SfxId, variant) so tests and the clip cache stay stable. All buffers end in
    /// silence (fade edges), so they can start/stop without a click.
    /// </summary>
    public static class ProceduralSfxTable
    {
        public const float AmbDayDurationSeconds = 20f;
        public const float AmbNightDurationSeconds = 16f;
        public const float AmbDungeonBedDurationSeconds = 24f;
        public const float AmbDungeonDeepDurationSeconds = 12f;
        public const float DngStairsDescendDurationSeconds = 0.65f;
        public const float DngStairsAscendDurationSeconds = 0.60f;
        public const float DngExitWhooshDurationSeconds = 0.80f;
        public const float DngRelicPickupDurationSeconds = 0.45f;
        public const float CombatSwingDurationSeconds = 0.20f;
        public const float CombatHitDurationSeconds = 0.20f;
        public const float FarmSowDurationSeconds = 0.32f;
        public const float FarmWaterDurationSeconds = 0.70f;
        public const float FarmFertilizeDurationSeconds = 0.62f;
        public const float FarmHarvestDurationSeconds = 0.42f;
        public const float FarmGrowDawnDurationSeconds = 0.55f;
        public const float FarmDeniedDurationSeconds = 0.24f;
        public const float FootstepDurationSeconds = 0.16f;
        public const float PlayerJumpDurationSeconds = 0.16f;
        public const float PlayerLandDurationSeconds = 0.16f;
        public const float UiClickDurationSeconds = 0.06f;
        public const float UiHoverDurationSeconds = 0.03f;
        public const float UiConfirmDurationSeconds = 0.14f;
        public const float UiBackDurationSeconds = 0.12f;
        public const float UiErrorDurationSeconds = 0.22f;
        public const float UiPanelOpenDurationSeconds = 0.14f;
        public const float UiPanelCloseDurationSeconds = 0.14f;
        public const float UiNotificationDurationSeconds = 0.30f;
        public const float TimeWarning60DurationSeconds = 0.35f;
        public const float TimeWarning30DurationSeconds = 0.50f;
        public const float TimeCountdownTickDurationSeconds = 0.06f;
        public const float TimeDayToNightSwellDurationSeconds = 1.20f;
        public const float TimeNewDayStingDurationSeconds = 0.60f;

        public static float[] Render(SfxId id, int variant)
        {
            Rng rng = ProceduralSynth.CreateRng(id, variant);
            switch (id)
            {
                case SfxId.AmbDayBed:
                    return RenderAmbDayBed(ref rng);
                case SfxId.AmbNightBed:
                    return RenderAmbNightBed(ref rng);
                case SfxId.AmbDungeonBed:
                    return RenderAmbDungeonBed(ref rng);
                case SfxId.AmbDungeonDeep:
                    return RenderAmbDungeonDeep(ref rng);
                case SfxId.FarmSow:
                    return RenderFarmSow(ref rng);
                case SfxId.FarmWater:
                    return RenderFarmWater(ref rng);
                case SfxId.FarmFertilize:
                    return RenderFarmFertilize(ref rng);
                case SfxId.FarmHarvest:
                    return RenderFarmHarvest(ref rng);
                case SfxId.FarmGrowDawn:
                    return RenderFarmGrowDawn(ref rng);
                case SfxId.FarmDenied:
                    return RenderFarmDenied(ref rng);
                case SfxId.PlayerFootstepWalk:
                    return RenderFootstep(ref rng, 75f, 100f, 300f, 1200f, 0.55f);
                case SfxId.PlayerFootstepSprint:
                    return RenderFootstep(ref rng, 85f, 112f, 420f, 1700f, 0.9f);
                case SfxId.PlayerJump:
                    return RenderPlayerJump(ref rng);
                case SfxId.PlayerLand:
                    return RenderPlayerLand(ref rng);
                case SfxId.UiClick:
                    return RenderUiClick(ref rng);
                case SfxId.UiHover:
                    return RenderUiHover(ref rng);
                case SfxId.UiConfirm:
                    return RenderUiConfirm(ref rng);
                case SfxId.UiBack:
                    return RenderUiBack(ref rng);
                case SfxId.UiError:
                    return RenderUiError(ref rng);
                case SfxId.UiPanelOpen:
                    return RenderUiPanel(ref rng, true);
                case SfxId.UiPanelClose:
                    return RenderUiPanel(ref rng, false);
                case SfxId.UiNotification:
                    return RenderUiNotification(ref rng);
                case SfxId.TimeWarning60:
                    return RenderTimeWarning60(ref rng);
                case SfxId.TimeWarning30:
                    return RenderTimeWarning30(ref rng);
                case SfxId.TimeCountdownTick:
                    return RenderTimeCountdownTick(ref rng);
                case SfxId.TimeDayToNightSwell:
                    return RenderTimeDayToNightSwell(ref rng);
                case SfxId.TimeNewDaySting:
                    return RenderTimeNewDaySting(ref rng);
                case SfxId.DngStairsDescend:
                    return RenderDngStairs(ref rng, true);
                case SfxId.DngStairsAscend:
                    return RenderDngStairs(ref rng, false);
                case SfxId.DngExitWhoosh:
                    return RenderDngExitWhoosh(ref rng);
                case SfxId.DngRelicPickup:
                    return RenderDngRelicPickup(ref rng);
                case SfxId.CombatSwing:
                    return RenderCombatSwing(ref rng);
                case SfxId.CombatHit:
                    return RenderCombatHit(ref rng);
                default:
                    return null;
            }
        }

        // ---------- A. Ambience ----------

        private static float[] RenderAmbDayBed(ref Rng rng)
        {
            float dur = AmbDayDurationSeconds;
            float sr = ProceduralSynth.SampleRate;
            float[] buffer = ProceduralSynth.NewBuffer(dur);
            int n = buffer.Length;

            // Layer 1: breeze = white noise -> one-pole low-pass (~700 Hz) with loop-periodic LFO.
            float a = ProceduralSynth.OnePoleCoef(700f);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / sr;
                float white = rng.Range(-1f, 1f);
                lp += a * (white - lp);
                float lfo = 0.62f + 0.24f * Mathf.Sin(2f * Mathf.PI * (3f / dur) * t) + 0.14f * Mathf.Sin(2f * Mathf.PI * (5f / dur) * t + 0.7f);
                buffer[i] += lp * lfo;
            }

            // Layer 2: sparse bird chirps (2-4 syllables each).
            int chirpCount = 8;
            for (int c = 0; c < chirpCount; c++)
            {
                float cursor = rng.Range(0.6f, dur - 1.8f);
                int syllables = rng.NextInt(3) + 2;
                for (int s = 0; s < syllables; s++)
                {
                    float len = rng.Range(0.06f, 0.12f);
                    float f0 = rng.Range(2400f, 3100f);
                    float f1 = f0 + rng.Range(600f, 1100f);
                    float gain = rng.Range(0.10f, 0.20f);
                    ProceduralSynth.AddChirp(buffer, ref rng, cursor, f0, f1, len, gain);
                    cursor += len + rng.Range(0.03f, 0.07f);
                }
            }

            ProceduralSynth.ApplyFadeEdges(buffer, 0.15f, 0.15f);
            ProceduralSynth.NormalizePeak(buffer, 0.55f);
            return buffer;
        }

        private static float[] RenderAmbNightBed(ref Rng rng)
        {
            float dur = AmbNightDurationSeconds;
            float sr = ProceduralSynth.SampleRate;
            float[] buffer = ProceduralSynth.NewBuffer(dur);
            int n = buffer.Length;

            // Layer 1: low night wind (~140 Hz filtered noise) + soft 92 Hz swell.
            float a = ProceduralSynth.OnePoleCoef(140f);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / sr;
                float white = rng.Range(-1f, 1f);
                lp += a * (white - lp);
                float lfo = 0.62f + 0.24f * Mathf.Sin(2f * Mathf.PI * (2f / dur) * t) + 0.14f * Mathf.Sin(2f * Mathf.PI * (3f / dur) * t + 1.1f);
                buffer[i] += lp * lfo * 1.8f;
                buffer[i] += Mathf.Sin(2f * Mathf.PI * 92f * t) * 0.03f * lfo;
            }

            // Layer 2: cricket trills (4.1-4.7 kHz carrier, 22-28 Hz pulse AM).
            int callCount = 7;
            for (int c = 0; c < callCount; c++)
            {
                float start = rng.Range(0.3f, dur - 1.0f);
                float len = rng.Range(0.4f, 0.8f);
                float carrier = rng.Range(4100f, 4700f);
                float am = rng.Range(22f, 28f);
                float gain = rng.Range(0.10f, 0.16f);
                int startSample = Mathf.RoundToInt(start * sr);
                int lenSamples = Mathf.RoundToInt(len * sr);
                double phase = 0.0;
                for (int i = 0; i < lenSamples; i++)
                {
                    int d = startSample + i;
                    if (d >= n)
                    {
                        break;
                    }

                    float t = i / sr;
                    float u = i / (float)lenSamples;
                    phase += 2.0 * System.Math.PI * carrier / sr;
                    float env = Mathf.Sin(Mathf.PI * u);
                    env *= env;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * am * t);
                    buffer[d] += (float)System.Math.Sin(phase) * gain * env * pulse;
                }
            }

            ProceduralSynth.ApplyFadeEdges(buffer, 0.15f, 0.15f);
            ProceduralSynth.NormalizePeak(buffer, 0.5f);
            return buffer;
        }

        // ---------- C. Farm ----------

        private static float[] RenderFarmSow(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(FarmSowDurationSeconds);
            float[] grains = ProceduralSynth.NewBuffer(0.30f);
            ProceduralSynth.AddGrains(grains, ref rng, 0.02f, 5, 0.025f, 0.045f, 0.012f, 0.025f, 0.45f, 0.75f);
            ProceduralSynth.ApplyBandPass(grains, 1500f, 4000f);
            ProceduralSynth.Mix(buffer, grains, 0f, 0.7f);
            ProceduralSynth.AddSineTone(buffer, 0.05f, 0.14f, rng.Range(88f, 98f), 70f, 0.32f, 0.004f, 0.04f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.01f);
            ProceduralSynth.NormalizePeak(buffer, 0.85f);
            return buffer;
        }

        private static float[] RenderFarmWater(ref Rng rng)
        {
            float dur = FarmWaterDurationSeconds;
            float sr = ProceduralSynth.SampleRate;
            float[] buffer = ProceduralSynth.NewBuffer(dur);
            float[] noise = ProceduralSynth.NewBuffer(dur);
            for (int i = 0; i < noise.Length; i++)
            {
                noise[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(noise, 500f, 3000f);
            for (int i = 0; i < noise.Length; i++)
            {
                float t = i / sr;
                float attack = Mathf.Clamp01(t / 0.05f);
                float release = Mathf.Clamp01((dur - t) / 0.18f);
                float am = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                noise[i] *= attack * release * am;
            }

            ProceduralSynth.Mix(buffer, noise, 0f, 1.6f);

            float[] drops = { rng.Range(0.28f, 0.34f), rng.Range(0.40f, 0.46f), rng.Range(0.52f, 0.58f) };
            for (int d = 0; d < drops.Length; d++)
            {
                float f0 = rng.Range(700f, 1200f);
                ProceduralSynth.AddSineTone(buffer, drops[d], 0.05f, f0, f0 * 0.75f, 0.30f, 0.003f, 0.02f);
            }

            ProceduralSynth.ApplyFadeEdges(buffer, 0.003f, 0.01f);
            ProceduralSynth.NormalizePeak(buffer, 0.85f);
            return buffer;
        }

        private static float[] RenderFarmFertilize(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(FarmFertilizeDurationSeconds);

            float[] rustle = ProceduralSynth.NewBuffer(0.15f);
            for (int i = 0; i < rustle.Length; i++)
            {
                rustle[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(rustle, 300f, 1200f);
            for (int i = 0; i < rustle.Length; i++)
            {
                float u = i / (float)(rustle.Length - 1);
                float hann = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * u);
                rustle[i] *= hann;
            }

            ProceduralSynth.Mix(buffer, rustle, 0f, 2.0f);

            float[] grains = ProceduralSynth.NewBuffer(0.42f);
            ProceduralSynth.AddGrains(grains, ref rng, 0f, 8, 0.03f, 0.045f, 0.014f, 0.024f, 0.4f, 0.7f);
            ProceduralSynth.ApplyBandPass(grains, 800f, 2000f);
            ProceduralSynth.Mix(buffer, grains, 0.12f, 0.8f);

            ProceduralSynth.AddSineTone(buffer, 0.50f, 0.10f, rng.Range(92f, 100f), 75f, 0.30f, 0.004f, 0.035f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.01f);
            ProceduralSynth.NormalizePeak(buffer, 0.85f);
            return buffer;
        }

        private static float[] RenderFarmHarvest(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(FarmHarvestDurationSeconds);

            float[] rustle = ProceduralSynth.NewBuffer(0.24f);
            for (int i = 0; i < rustle.Length; i++)
            {
                rustle[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(rustle, 2000f, 6000f);
            for (int i = 0; i < rustle.Length; i++)
            {
                float u = i / (float)(rustle.Length - 1);
                float hann = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * u);
                rustle[i] *= hann;
            }

            ProceduralSynth.Mix(buffer, rustle, 0f, 2.0f);
            ProceduralSynth.AddSineTone(buffer, 0.17f, 0.12f, rng.Range(140f, 160f), 105f, 0.40f, 0.003f, 0.03f);
            float popF0 = rng.Range(640f, 690f);
            ProceduralSynth.AddSineTone(buffer, 0.23f, 0.08f, popF0, popF0 * 1.5f, 0.20f, 0.004f, 0.025f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.01f);
            ProceduralSynth.NormalizePeak(buffer, 0.85f);
            return buffer;
        }

        // ---------- E. Player ----------

        private static float[] RenderFootstep(ref Rng rng, float thudMinHz, float thudMaxHz, float noiseLowHz, float noiseHighHz, float noiseGain)
        {
            float[] buffer = ProceduralSynth.NewBuffer(FootstepDurationSeconds);
            float f0 = rng.Range(thudMinHz, thudMaxHz);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.11f, f0, f0 * 0.72f, 0.60f, 0.002f, 0.03f);

            float[] noise = ProceduralSynth.NewBuffer(0.05f);
            for (int i = 0; i < noise.Length; i++)
            {
                noise[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(noise, noiseLowHz, noiseHighHz);
            for (int i = 0; i < noise.Length; i++)
            {
                float t = i / (float)ProceduralSynth.SampleRate;
                noise[i] *= Mathf.Exp(-t / 0.012f);
            }

            ProceduralSynth.Mix(buffer, noise, 0f, noiseGain);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.01f);
            ProceduralSynth.NormalizePeak(buffer, 0.85f);
            return buffer;
        }

        private static float[] RenderPlayerJump(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(PlayerJumpDurationSeconds);
            float[] noise = ProceduralSynth.NewBuffer(PlayerJumpDurationSeconds);
            for (int i = 0; i < noise.Length; i++)
            {
                noise[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(noise, 400f, 1200f);
            for (int i = 0; i < noise.Length; i++)
            {
                float u = i / (float)(noise.Length - 1);
                noise[i] *= Mathf.Sin(Mathf.PI * u);
            }

            ProceduralSynth.Mix(buffer, noise, 0f, 1.6f);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.08f, 85f, 60f, 0.25f, 0.002f, 0.025f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.01f);
            ProceduralSynth.NormalizePeak(buffer, 0.8f);
            return buffer;
        }

        private static float[] RenderPlayerLand(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(PlayerLandDurationSeconds);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.14f, 80f, 55f, 0.70f, 0.002f, 0.04f);

            float[] noise = ProceduralSynth.NewBuffer(0.12f);
            for (int i = 0; i < noise.Length; i++)
            {
                noise[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(noise, 150f, 700f);
            for (int i = 0; i < noise.Length; i++)
            {
                float t = i / (float)ProceduralSynth.SampleRate;
                noise[i] *= Mathf.Exp(-t / 0.03f);
            }

            ProceduralSynth.Mix(buffer, noise, 0f, 1.6f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.01f);
            ProceduralSynth.NormalizePeak(buffer, 0.85f);
            return buffer;
        }

        // ---------- D. UI ----------

        private static float[] RenderUiClick(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(UiClickDurationSeconds);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.06f, 1200f, 1100f, 0.70f, 0.001f, 0.012f);

            float[] noise = ProceduralSynth.NewBuffer(0.015f);
            for (int i = 0; i < noise.Length; i++)
            {
                noise[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(noise, 2500f, 6000f);
            for (int i = 0; i < noise.Length; i++)
            {
                float t = i / (float)ProceduralSynth.SampleRate;
                noise[i] *= Mathf.Exp(-t / 0.004f);
            }

            ProceduralSynth.Mix(buffer, noise, 0f, 1.5f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.0005f, 0.005f);
            ProceduralSynth.NormalizePeak(buffer, 0.7f);
            return buffer;
        }

        // ---------- C. Farm (Phase B) ----------

        private static float[] RenderFarmGrowDawn(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(FarmGrowDawnDurationSeconds);
            int sparkles = rng.NextInt(2) + 3; // 3..4 chimes
            for (int i = 0; i < sparkles; i++)
            {
                float start = rng.Range(0f, 0.32f);
                float freq = rng.Range(1200f, 2400f);
                float gain = rng.Range(0.25f, 0.40f);
                ProceduralSynth.AddSineTone(buffer, start, 0.22f, freq, freq * 1.02f, gain, 0.004f, 0.09f);
            }

            ProceduralSynth.ApplyFadeEdges(buffer, 0.003f, 0.12f);
            ProceduralSynth.NormalizePeak(buffer, 0.75f);
            return buffer;
        }

        private static float[] RenderFarmDenied(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(FarmDeniedDurationSeconds);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.10f, 185f, 150f, 0.70f, 0.002f, 0.03f);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.10f, 370f, 300f, 0.22f, 0.002f, 0.025f);
            ProceduralSynth.AddSineTone(buffer, 0.09f, 0.11f, 185f, 150f, 0.70f, 0.002f, 0.035f);
            ProceduralSynth.AddSineTone(buffer, 0.09f, 0.11f, 370f, 300f, 0.22f, 0.002f, 0.03f);
            ProceduralSynth.ApplyLowPass(buffer, 600f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.03f);
            ProceduralSynth.NormalizePeak(buffer, 0.7f);
            return buffer;
        }

        // ---------- D. UI (Phase B) ----------

        private static float[] RenderUiHover(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(UiHoverDurationSeconds);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.03f, 1800f, 1780f, 0.8f, 0.001f, 0.008f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.0005f, 0.004f);
            ProceduralSynth.NormalizePeak(buffer, 0.6f);
            return buffer;
        }

        private static float[] RenderUiConfirm(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(UiConfirmDurationSeconds);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.06f, 660f, 665f, 0.70f, 0.002f, 0.03f);
            ProceduralSynth.AddSineTone(buffer, 0.06f, 0.08f, 990f, 985f, 0.75f, 0.002f, 0.035f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.001f, 0.006f);
            ProceduralSynth.NormalizePeak(buffer, 0.75f);
            return buffer;
        }

        private static float[] RenderUiBack(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(UiBackDurationSeconds);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.05f, 660f, 650f, 0.70f, 0.002f, 0.025f);
            ProceduralSynth.AddSineTone(buffer, 0.05f, 0.07f, 440f, 435f, 0.70f, 0.002f, 0.03f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.001f, 0.006f);
            ProceduralSynth.NormalizePeak(buffer, 0.75f);
            return buffer;
        }

        private static float[] RenderUiError(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(UiErrorDurationSeconds);
            // Soft square = odd harmonics (1, 3, 5, 7) around 220 Hz, two short pulses.
            for (int pulse = 0; pulse < 2; pulse++)
            {
                float start = pulse * 0.11f;
                AddSoftSquare(buffer, start, 0.09f, 220f, 0.5f, 0.06f);
            }

            ProceduralSynth.ApplyLowPass(buffer, 1500f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.02f);
            ProceduralSynth.NormalizePeak(buffer, 0.7f);
            return buffer;
        }

        private static void AddSoftSquare(float[] buffer, float startSeconds, float durationSeconds, float frequency, float gain, float decayTauSeconds)
        {
            ProceduralSynth.AddSineTone(buffer, startSeconds, durationSeconds, frequency, frequency, gain, 0.002f, decayTauSeconds);
            ProceduralSynth.AddSineTone(buffer, startSeconds, durationSeconds, frequency * 3f, frequency * 3f, gain / 3f, 0.002f, decayTauSeconds * 0.8f);
            ProceduralSynth.AddSineTone(buffer, startSeconds, durationSeconds, frequency * 5f, frequency * 5f, gain / 5f, 0.002f, decayTauSeconds * 0.6f);
            ProceduralSynth.AddSineTone(buffer, startSeconds, durationSeconds, frequency * 7f, frequency * 7f, gain / 7f, 0.002f, decayTauSeconds * 0.5f);
        }

        private static float[] RenderUiPanel(ref Rng rng, bool opening)
        {
            float dur = opening ? UiPanelOpenDurationSeconds : UiPanelCloseDurationSeconds;
            float[] buffer = ProceduralSynth.NewBuffer(dur);
            float[] noise = ProceduralSynth.NewBuffer(0.12f);
            for (int i = 0; i < noise.Length; i++)
            {
                noise[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(noise, opening ? 800f : 500f, opening ? 5000f : 3500f);
            for (int i = 0; i < noise.Length; i++)
            {
                float u = i / (float)(noise.Length - 1);
                float env = opening ? u : 1f - u;
                env = env * env * (3f - 2f * env); // smoothstep
                noise[i] *= env;
            }

            ProceduralSynth.Mix(buffer, noise, 0f, 1.6f);
            float clickFreq = opening ? 1200f : 1000f;
            ProceduralSynth.AddSineTone(buffer, opening ? 0f : 0f, 0.03f, clickFreq, clickFreq * 0.95f, 0.20f, 0.001f, 0.012f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.001f, 0.008f);
            ProceduralSynth.NormalizePeak(buffer, 0.65f);
            return buffer;
        }

        private static float[] RenderUiNotification(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(UiNotificationDurationSeconds);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.30f, 1175f, 1175f, 0.55f, 0.002f, 0.10f);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.30f, 2350f, 2350f, 0.22f, 0.002f, 0.08f);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.30f, 3537f, 3537f, 0.09f, 0.002f, 0.05f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.03f);
            ProceduralSynth.NormalizePeak(buffer, 0.75f);
            return buffer;
        }

        // ---------- A. Ambience: dungeon (Plan 6) ----------

        private static float[] RenderAmbDungeonBed(ref Rng rng)
        {
            float dur = AmbDungeonBedDurationSeconds;
            float sr = ProceduralSynth.SampleRate;
            float[] buffer = ProceduralSynth.NewBuffer(dur);
            int n = buffer.Length;

            // Layer 1: dark drone (detuned 55/56 Hz beating) + low-passed rumble with loop-periodic LFO.
            float a = ProceduralSynth.OnePoleCoef(180f);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / sr;
                float white = rng.Range(-1f, 1f);
                lp += a * (white - lp);
                float lfo = 0.62f + 0.24f * Mathf.Sin(2f * Mathf.PI * (2f / dur) * t) + 0.14f * Mathf.Sin(2f * Mathf.PI * (5f / dur) * t + 0.6f);
                float drone = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.42f
                    + Mathf.Sin(2f * Mathf.PI * 56f * t) * 0.30f
                    + Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.10f;
                buffer[i] = drone * (0.55f + 0.25f * Mathf.Sin(2f * Mathf.PI * (3f / dur) * t)) + lp * lfo * 1.9f;
            }

            // Layer 2: sparse distant dripping (8 drops across the loop).
            int drops = 8;
            for (int d = 0; d < drops; d++)
            {
                float start = rng.Range(0.5f, dur - 1.0f);
                float f0 = rng.Range(900f, 1300f);
                float gain = rng.Range(0.07f, 0.13f);
                ProceduralSynth.AddSineTone(buffer, start, 0.15f, f0, f0 * 0.72f, gain, 0.002f, 0.05f);
            }

            ProceduralSynth.ApplyFadeEdges(buffer, 0.15f, 0.15f);
            ProceduralSynth.NormalizePeak(buffer, 0.5f);
            return buffer;
        }

        private static float[] RenderAmbDungeonDeep(ref Rng rng)
        {
            float dur = AmbDungeonDeepDurationSeconds;
            float sr = ProceduralSynth.SampleRate;
            float[] buffer = ProceduralSynth.NewBuffer(dur);
            int n = buffer.Length;
            float a = ProceduralSynth.OnePoleCoef(120f);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / sr;
                float white = rng.Range(-1f, 1f);
                lp += a * (white - lp);
                float lfo = 0.62f + 0.24f * Mathf.Sin(2f * Mathf.PI * (2f / dur) * t) + 0.14f * Mathf.Sin(2f * Mathf.PI * (3f / dur) * t + 0.9f);
                // 42 Hz x 12 s = 504 cycles and 43.5 Hz x 12 s = 522 cycles -> loop-periodic beating drone.
                float sub = Mathf.Sin(2f * Mathf.PI * 42f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 43.5f * t) * 0.35f;
                float wobble = 0.35f + 0.15f * Mathf.Sin(2f * Mathf.PI * (1f / dur) * t);
                buffer[i] = sub * wobble + lp * lfo * 1.8f;
            }

            ProceduralSynth.ApplyFadeEdges(buffer, 0.20f, 0.20f);
            ProceduralSynth.NormalizePeak(buffer, 0.5f);
            return buffer;
        }

        // ---------- G. Dungeon one-shots (Plan 6) ----------

        private static float[] RenderDngStairs(ref Rng rng, bool descending)
        {
            float dur = descending ? DngStairsDescendDurationSeconds : DngStairsAscendDurationSeconds;
            float[] buffer = ProceduralSynth.NewBuffer(dur);

            // 4 stone steps; descending pitches down, ascending pitches up.
            int steps = 4;
            for (int k = 0; k < steps; k++)
            {
                float start = k * 0.11f;
                float pitchFactor = descending ? 1f - 0.07f * k : 0.82f + 0.08f * k;
                float f0 = 92f * pitchFactor;
                ProceduralSynth.AddSineTone(buffer, start, 0.09f, f0, f0 * 0.72f, 0.50f, 0.002f, 0.03f);

                float[] stepNoise = ProceduralSynth.NewBuffer(0.04f);
                for (int i = 0; i < stepNoise.Length; i++)
                {
                    stepNoise[i] = rng.Range(-1f, 1f);
                }

                ProceduralSynth.ApplyBandPass(stepNoise, descending ? 250f : 350f, descending ? 900f : 1400f);
                for (int i = 0; i < stepNoise.Length; i++)
                {
                    float t = i / (float)ProceduralSynth.SampleRate;
                    stepNoise[i] *= Mathf.Exp(-t / 0.012f);
                }

                ProceduralSynth.Mix(buffer, stepNoise, start, 0.55f);
            }

            // Low whoosh underneath (darker when going down, lighter when climbing).
            float[] whoosh = ProceduralSynth.NewBuffer(0.50f);
            for (int i = 0; i < whoosh.Length; i++)
            {
                whoosh[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(whoosh, descending ? 150f : 250f, descending ? 600f : 900f);
            for (int i = 0; i < whoosh.Length; i++)
            {
                float u = i / (float)(whoosh.Length - 1);
                whoosh[i] *= Mathf.Sin(Mathf.PI * u);
            }

            ProceduralSynth.Mix(buffer, whoosh, 0.03f, 1.2f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.02f);
            ProceduralSynth.NormalizePeak(buffer, 0.8f);
            return buffer;
        }

        private static float[] RenderDngExitWhoosh(ref Rng rng)
        {
            float dur = DngExitWhooshDurationSeconds;
            float[] buffer = ProceduralSynth.NewBuffer(dur);

            float[] air = ProceduralSynth.NewBuffer(0.65f);
            for (int i = 0; i < air.Length; i++)
            {
                air[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(air, 300f, 1800f);
            for (int i = 0; i < air.Length; i++)
            {
                float u = i / (float)(air.Length - 1);
                float env = Mathf.Sin(Mathf.PI * u);
                air[i] *= env * env;
            }

            ProceduralSynth.Mix(buffer, air, 0f, 2.0f);
            // Soft relieved two-note chime C5 -> E5.
            ProceduralSynth.AddSineTone(buffer, 0.25f, 0.30f, 523.25f, 523.25f, 0.30f, 0.004f, 0.14f);
            ProceduralSynth.AddSineTone(buffer, 0.40f, 0.35f, 659.25f, 659.25f, 0.32f, 0.004f, 0.16f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.003f, 0.06f);
            ProceduralSynth.NormalizePeak(buffer, 0.8f);
            return buffer;
        }

        private static float[] RenderDngRelicPickup(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(DngRelicPickupDurationSeconds);

            // Bright pickup blip + sparkle chimes + a short bell-like ting.
            float blipF0 = rng.Range(680f, 740f);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.12f, blipF0, blipF0 * 1.55f, 0.55f, 0.003f, 0.05f);

            int sparkles = rng.NextInt(2) + 2; // 2..3
            for (int i = 0; i < sparkles; i++)
            {
                float start = rng.Range(0.05f, 0.25f);
                float freq = rng.Range(1500f, 3000f);
                ProceduralSynth.AddSineTone(buffer, start, 0.16f, freq, freq * 1.02f, rng.Range(0.20f, 0.32f), 0.004f, 0.07f);
            }

            ProceduralSynth.AddSineTone(buffer, 0.02f, 0.28f, 1568f, 1568f, 0.30f, 0.003f, 0.11f);
            ProceduralSynth.AddSineTone(buffer, 0.02f, 0.28f, 3136f, 3136f, 0.12f, 0.003f, 0.07f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.04f);
            ProceduralSynth.NormalizePeak(buffer, 0.8f);
            return buffer;
        }

        // ---------- H. Melee combat (Plan 7 audio hook) ----------

        /// <summary>Punch / melee swing whoosh: low + high bandpass noise layers swelling across 0.2 s.</summary>
        private static float[] RenderCombatSwing(ref Rng rng)
        {
            float dur = CombatSwingDurationSeconds;
            float[] buffer = ProceduralSynth.NewBuffer(dur);

            float[] low = ProceduralSynth.NewBuffer(dur);
            float[] high = ProceduralSynth.NewBuffer(dur);
            for (int i = 0; i < low.Length; i++)
            {
                float n = rng.Range(-1f, 1f);
                low[i] = n;
                high[i] = n;
            }

            ProceduralSynth.ApplyBandPass(low, 300f, 900f);
            ProceduralSynth.ApplyBandPass(high, 800f, 2400f);
            for (int i = 0; i < low.Length; i++)
            {
                float u = i / (float)(low.Length - 1);
                float swing = Mathf.Sin(Mathf.PI * u);
                float lowEnv = swing * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.05f));
                float peak = Mathf.Clamp01((u - 0.15f) / 0.35f) * Mathf.Clamp01((0.95f - u) / 0.45f);
                float highEnv = peak * peak;
                low[i] *= lowEnv;
                high[i] *= highEnv;
            }

            ProceduralSynth.Mix(buffer, low, 0f, 1.4f);
            ProceduralSynth.Mix(buffer, high, 0f, 2.4f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.004f, 0.02f);
            ProceduralSynth.NormalizePeak(buffer, 0.75f);
            return buffer;
        }

        /// <summary>Punch impact: low body thud + mid punch noise + short knuckle click.</summary>
        private static float[] RenderCombatHit(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(CombatHitDurationSeconds);

            // Body thud (pitch drops quickly).
            ProceduralSynth.AddSineTone(buffer, 0f, 0.16f, rng.Range(135f, 155f), 62f, 0.85f, 0.002f, 0.045f);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.10f, 240f, 120f, 0.30f, 0.002f, 0.025f);

            // Mid punch noise (flesh impact).
            float[] punch = ProceduralSynth.NewBuffer(0.12f);
            for (int i = 0; i < punch.Length; i++)
            {
                punch[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(punch, 150f, 700f);
            for (int i = 0; i < punch.Length; i++)
            {
                float t = i / (float)ProceduralSynth.SampleRate;
                punch[i] *= Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t / 0.028f);
            }

            ProceduralSynth.Mix(buffer, punch, 0f, 2.2f);

            // Short knuckle click for definition.
            float[] click = ProceduralSynth.NewBuffer(0.03f);
            for (int i = 0; i < click.Length; i++)
            {
                click[i] = rng.Range(-1f, 1f);
            }

            ProceduralSynth.ApplyBandPass(click, 800f, 2200f);
            for (int i = 0; i < click.Length; i++)
            {
                float t = i / (float)ProceduralSynth.SampleRate;
                click[i] *= Mathf.Exp(-t / 0.007f);
            }

            ProceduralSynth.Mix(buffer, click, 0f, 0.9f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.02f);
            ProceduralSynth.NormalizePeak(buffer, 0.85f);
            return buffer;
        }

        // ---------- B. Time signals (Phase B) ----------

        private static void AddBellStrike(float[] buffer, float startSeconds, float frequency, float gain, float decayTauSeconds)
        {
            ProceduralSynth.AddSineTone(buffer, startSeconds, 0.30f, frequency, frequency, gain, 0.002f, decayTauSeconds);
            ProceduralSynth.AddSineTone(buffer, startSeconds, 0.30f, frequency * 2f, frequency * 2f, gain * 0.42f, 0.002f, decayTauSeconds * 0.7f);
            ProceduralSynth.AddSineTone(buffer, startSeconds, 0.30f, frequency * 3.01f, frequency * 3.01f, gain * 0.18f, 0.002f, decayTauSeconds * 0.5f);
        }

        private static float[] RenderTimeWarning60(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(TimeWarning60DurationSeconds);
            AddBellStrike(buffer, 0f, 880f, 0.6f, 0.12f);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.04f, 1200f, 1150f, 0.25f, 0.001f, 0.015f); // woodblock edge
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.03f);
            ProceduralSynth.NormalizePeak(buffer, 0.8f);
            return buffer;
        }

        private static float[] RenderTimeWarning30(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(TimeWarning30DurationSeconds);
            AddBellStrike(buffer, 0f, 880f, 0.55f, 0.10f);
            AddBellStrike(buffer, 0.22f, 880f, 0.60f, 0.12f);
            ProceduralSynth.AddSineTone(buffer, 0.22f, 0.25f, 1320f, 1320f, 0.12f, 0.004f, 0.09f); // soft fifth
            ProceduralSynth.ApplyFadeEdges(buffer, 0.002f, 0.03f);
            ProceduralSynth.NormalizePeak(buffer, 0.8f);
            return buffer;
        }

        private static float[] RenderTimeCountdownTick(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(TimeCountdownTickDurationSeconds);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.06f, 900f, 860f, 0.8f, 0.001f, 0.02f);
            ProceduralSynth.AddSineTone(buffer, 0f, 0.03f, 1800f, 1800f, 0.25f, 0.001f, 0.008f);
            ProceduralSynth.ApplyFadeEdges(buffer, 0.0005f, 0.005f);
            ProceduralSynth.NormalizePeak(buffer, 0.7f);
            return buffer;
        }

        private static float[] RenderTimeDayToNightSwell(ref Rng rng)
        {
            float dur = TimeDayToNightSwellDurationSeconds;
            float[] buffer = ProceduralSynth.NewBuffer(dur);
            float[] noise = ProceduralSynth.NewBuffer(dur);

            // Time-varying low-pass sweep: 200 Hz -> 3000 Hz (first half) -> 400 Hz (second half).
            float state = 0f;
            for (int i = 0; i < noise.Length; i++)
            {
                float u = i / (float)(noise.Length - 1);
                float cutoff = u < 0.5f ? Mathf.Lerp(200f, 3000f, u * 2f) : Mathf.Lerp(3000f, 400f, (u - 0.5f) * 2f);
                float a = ProceduralSynth.OnePoleCoef(cutoff);
                float white = rng.Range(-1f, 1f);
                state += a * (white - state);
                float env = Mathf.Sin(Mathf.PI * u);
                noise[i] = state * env;
            }

            ProceduralSynth.Mix(buffer, noise, 0f, 1.6f);
            ProceduralSynth.AddSineTone(buffer, 0f, 1.1f, 80f, 45f, 0.40f, 0.01f, 0f); // sub drop
            ProceduralSynth.ApplyFadeEdges(buffer, 0.02f, 0.25f);
            ProceduralSynth.NormalizePeak(buffer, 0.85f);
            return buffer;
        }

        private static float[] RenderTimeNewDaySting(ref Rng rng)
        {
            float[] buffer = ProceduralSynth.NewBuffer(TimeNewDayStingDurationSeconds);
            AddBellStrike(buffer, 0f, 523.25f, 0.45f, 0.12f);   // C5
            AddBellStrike(buffer, 0.16f, 659.25f, 0.45f, 0.12f); // E5
            AddBellStrike(buffer, 0.32f, 783.99f, 0.50f, 0.14f); // G5
            ProceduralSynth.ApplyFadeEdges(buffer, 0.003f, 0.05f);
            ProceduralSynth.NormalizePeak(buffer, 0.8f);
            return buffer;
        }
    }
}
