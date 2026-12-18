using System;

namespace ChromaDemo
{
    /// <summary>Volume group a sound belongs to (SoundDesignDoc §5.2).</summary>
    public enum SfxGroup
    {
        Sfx = 0,
        Ui = 1,
        Ambience = 2,
        Music = 3,
    }

    /// <summary>
    /// Per-sound playback configuration (SoundDesignDoc §3). Procedural clips are normalized,
    /// so the mix balance lives here as VolumeDb (relative to full scale, before group/master).
    /// </summary>
    public readonly struct SfxDef
    {
        public readonly SfxId Id;
        public readonly SfxGroup Group;
        public readonly float VolumeDb;
        /// <summary>Random pitch spread as a fraction, e.g. 0.08 = +-8%.</summary>
        public readonly float PitchJitter;
        /// <summary>Random volume spread in dB (+- value).</summary>
        public readonly float VolumeJitterDb;
        public readonly int Variants;
        public readonly float CooldownSeconds;
        public readonly int MaxConcurrent;
        /// <summary>Looping sounds are owned by AudioDirector, never by the one-shot pool.</summary>
        public readonly bool Loop;
        public readonly float MinDistance;
        public readonly float MaxDistance;

        public SfxDef(
            SfxId id,
            SfxGroup group,
            float volumeDb,
            float pitchJitter = 0f,
            float volumeJitterDb = 0f,
            int variants = 1,
            float cooldownSeconds = 0f,
            int maxConcurrent = 4,
            bool loop = false,
            float minDistance = 1.5f,
            float maxDistance = 20f)
        {
            Id = id;
            Group = group;
            VolumeDb = volumeDb;
            PitchJitter = pitchJitter;
            VolumeJitterDb = volumeJitterDb;
            Variants = Math.Max(1, variants);
            CooldownSeconds = Math.Max(0f, cooldownSeconds);
            MaxConcurrent = Math.Max(1, maxConcurrent);
            Loop = loop;
            MinDistance = Math.Max(0.01f, minDistance);
            MaxDistance = Math.Max(minDistance + 0.01f, maxDistance);
        }

        /// <summary>Linear gain for VolumeDb.</summary>
        public float LinearVolume => (float)Math.Pow(10.0, VolumeDb / 20.0);
    }

    /// <summary>Phase A sound table (SoundDesignDoc §4).</summary>
    public static class SfxDefs
    {
        public static SfxDef Get(SfxId id)
        {
            switch (id)
            {
                case SfxId.AmbDayBed:
                    return new SfxDef(id, SfxGroup.Ambience, -6f, loop: true, variants: 1);
                case SfxId.AmbNightBed:
                    return new SfxDef(id, SfxGroup.Ambience, -6f, loop: true, variants: 1);
                case SfxId.AmbDungeonBed:
                    return new SfxDef(id, SfxGroup.Ambience, -6f, loop: true, variants: 1);
                case SfxId.AmbDungeonDeep:
                    return new SfxDef(id, SfxGroup.Ambience, -4f, loop: true, variants: 1);

                case SfxId.FarmSow:
                    return new SfxDef(id, SfxGroup.Sfx, -8f, 0.08f, 1.5f, 3, 0.06f, 3);
                case SfxId.FarmWater:
                    return new SfxDef(id, SfxGroup.Sfx, -8f, 0.05f, 1.5f, 3, 0.06f, 3);
                case SfxId.FarmFertilize:
                    return new SfxDef(id, SfxGroup.Sfx, -8f, 0.05f, 1.5f, 3, 0.06f, 3);
                case SfxId.FarmHarvest:
                    return new SfxDef(id, SfxGroup.Sfx, -7f, 0.07f, 1.5f, 3, 0.06f, 4);
                case SfxId.FarmGrowDawn:
                    return new SfxDef(id, SfxGroup.Sfx, -20f, 0.06f, 1.5f, 3, 0.05f, 2);
                case SfxId.FarmDenied:
                    return new SfxDef(id, SfxGroup.Sfx, -16f, 0f, 0f, 1, 0.05f, 1);

                case SfxId.PlayerFootstepWalk:
                    return new SfxDef(id, SfxGroup.Sfx, -18f, 0.06f, 1.5f, 4, 0.08f, 2);
                case SfxId.PlayerFootstepSprint:
                    return new SfxDef(id, SfxGroup.Sfx, -15f, 0.06f, 1.5f, 4, 0.06f, 2);
                case SfxId.PlayerJump:
                    return new SfxDef(id, SfxGroup.Sfx, -14f, 0.05f, 1.0f, 2, 0.05f, 1);
                case SfxId.PlayerLand:
                    return new SfxDef(id, SfxGroup.Sfx, -12f, 0.08f, 1.0f, 2, 0.05f, 1);

                case SfxId.UiClick:
                    return new SfxDef(id, SfxGroup.Ui, -12f, 0.03f, 0f, 2, 0.02f, 2);
                case SfxId.UiHover:
                    return new SfxDef(id, SfxGroup.Ui, -22f, 0f, 0f, 1, 0.03f, 1);
                case SfxId.UiConfirm:
                    return new SfxDef(id, SfxGroup.Ui, -12f, 0f, 0f, 1, 0.05f, 2);
                case SfxId.UiBack:
                    return new SfxDef(id, SfxGroup.Ui, -12f, 0f, 0f, 1, 0.05f, 2);
                case SfxId.UiError:
                    return new SfxDef(id, SfxGroup.Ui, -12f, 0f, 0f, 1, 0.05f, 1);
                case SfxId.UiPanelOpen:
                    return new SfxDef(id, SfxGroup.Ui, -14f, 0f, 0f, 1, 0.05f, 1);
                case SfxId.UiPanelClose:
                    return new SfxDef(id, SfxGroup.Ui, -14f, 0f, 0f, 1, 0.05f, 1);
                case SfxId.UiNotification:
                    return new SfxDef(id, SfxGroup.Ui, -16f, 0f, 0f, 1, 0.1f, 1);

                case SfxId.TimeWarning60:
                    return new SfxDef(id, SfxGroup.Sfx, -14f, 0f, 0f, 1, 0.25f, 1);
                case SfxId.TimeWarning30:
                    return new SfxDef(id, SfxGroup.Sfx, -12f, 0f, 0f, 1, 0.25f, 1);
                case SfxId.TimeCountdownTick:
                    return new SfxDef(id, SfxGroup.Sfx, -18f, 0f, 0f, 1, 0.15f, 1);
                case SfxId.TimeDayToNightSwell:
                    return new SfxDef(id, SfxGroup.Sfx, -10f, 0f, 0f, 1, 0.5f, 1);
                case SfxId.TimeNewDaySting:
                    return new SfxDef(id, SfxGroup.Sfx, -12f, 0f, 0f, 1, 0.5f, 1);

                case SfxId.DngStairsDescend:
                    return new SfxDef(id, SfxGroup.Sfx, -12f, 0.05f, 1.5f, 2, 0.08f, 2);
                case SfxId.DngStairsAscend:
                    return new SfxDef(id, SfxGroup.Sfx, -12f, 0.05f, 1.5f, 2, 0.08f, 2);
                case SfxId.DngExitWhoosh:
                    return new SfxDef(id, SfxGroup.Sfx, -10f, 0f, 0f, 1, 0.3f, 1);
                case SfxId.DngRelicPickup:
                    return new SfxDef(id, SfxGroup.Sfx, -8f, 0.05f, 1.5f, 2, 0.05f, 2);

                case SfxId.CombatSwing:
                    return new SfxDef(id, SfxGroup.Sfx, -10f, 0.10f, 1.5f, 3, 0.05f, 2);
                case SfxId.CombatHit:
                    return new SfxDef(id, SfxGroup.Sfx, -7f, 0.08f, 1.5f, 3, 0.05f, 2);

                default:
                    return new SfxDef(id, SfxGroup.Sfx, 0f);
            }
        }
    }
}
