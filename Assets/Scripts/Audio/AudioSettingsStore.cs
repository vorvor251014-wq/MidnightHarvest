using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Persisted volume preferences (SoundDesignDoc §9 item 6 defaults approved by the owner:
    /// Master 80 / Music 60 / Ambience 50 / SFX 80 / UI 70). Phase A stores them as plain
    /// PlayerPrefs multipliers; Phase B maps the same keys onto AudioMixer exposed parameters.
    /// </summary>
    public static class AudioSettingsStore
    {
        public const float DefaultMaster = 0.8f;
        public const float DefaultMusic = 0.6f;
        public const float DefaultAmbience = 0.5f;
        public const float DefaultSfx = 0.8f;
        public const float DefaultUi = 0.7f;

        public const string MasterKey = "mh.audio.master";
        public const string MusicKey = "mh.audio.music";
        public const string AmbienceKey = "mh.audio.ambience";
        public const string SfxKey = "mh.audio.sfx";
        public const string UiKey = "mh.audio.ui";
        public const string CountdownTickKey = "mh.audio.countdownTick";
        public const bool DefaultCountdownTick = true;
        /// <summary>
        /// New key (v2) so the old temporary default-muted value ("mh.audio.playback" = 0) saved on
        /// some machines does not keep the game muted after sound was switched back on by default.
        /// </summary>
        public const string PlaybackEnabledKey = "mh.audio.playback.v2";
        public const string LegacyPlaybackEnabledKey = "mh.audio.playback";
        /// <summary>Sound is ON by default again (user decision 2026-12-18); the Settings toggle can still mute.</summary>
        public const bool DefaultPlaybackEnabled = true;

        public static float Master
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, DefaultMaster));
            set => PlayerPrefs.SetFloat(MasterKey, Mathf.Clamp01(value));
        }

        public static float Music
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, DefaultMusic));
            set => PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value));
        }

        public static float Ambience
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(AmbienceKey, DefaultAmbience));
            set => PlayerPrefs.SetFloat(AmbienceKey, Mathf.Clamp01(value));
        }

        public static float Sfx
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, DefaultSfx));
            set => PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value));
        }

        public static float Ui
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(UiKey, DefaultUi));
            set => PlayerPrefs.SetFloat(UiKey, Mathf.Clamp01(value));
        }

        /// <summary>Last-10-seconds countdown ticks can be switched off by the player (SoundDesignDoc §4 B).</summary>
        public static bool CountdownTickEnabled
        {
            get => PlayerPrefs.GetInt(CountdownTickKey, DefaultCountdownTick ? 1 : 0) != 0;
            set => PlayerPrefs.SetInt(CountdownTickKey, value ? 1 : 0);
        }

        /// <summary>
        /// Global audio kill switch: true by default (sound ON), false mutes the whole game.
        /// Only the v2 key is read, so a stale legacy "muted" save cannot force silence.
        /// The setter applies the change immediately through AudioOutputGate.
        /// </summary>
        public static bool PlaybackEnabled
        {
            get
            {
                if (PlayerPrefs.HasKey(PlaybackEnabledKey))
                {
                    return PlayerPrefs.GetInt(PlaybackEnabledKey, DefaultPlaybackEnabled ? 1 : 0) != 0;
                }

                return DefaultPlaybackEnabled;
            }
            set
            {
                PlayerPrefs.SetInt(PlaybackEnabledKey, value ? 1 : 0);
                PlayerPrefs.DeleteKey(LegacyPlaybackEnabledKey);
                AudioOutputGate.Apply();
            }
        }

        /// <summary>Deletes the saved keys so defaults apply again (used by tests).</summary>
        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(MasterKey);
            PlayerPrefs.DeleteKey(MusicKey);
            PlayerPrefs.DeleteKey(AmbienceKey);
            PlayerPrefs.DeleteKey(SfxKey);
            PlayerPrefs.DeleteKey(UiKey);
            PlayerPrefs.DeleteKey(CountdownTickKey);
            PlayerPrefs.DeleteKey(PlaybackEnabledKey);
            PlayerPrefs.DeleteKey(LegacyPlaybackEnabledKey);
        }
    }
}
