using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Global audio kill switch (user decision 2026-12-18: designed procedural SFX are ON by default).
    /// While AudioSettingsStore.PlaybackEnabled is true (the default) sound plays normally. When the
    /// player mutes (Settings toggle) the game is silent through two layers:
    ///   1. AudioListener.volume = 0 — hard mute of every AudioSource heard by any listener, including
    ///      DayNightBell/BellTone which play through their own AudioSource and bypass AudioMixer.
    ///   2. AudioManager skips AudioSource.Play() calls while muted. Counters, state and Last* test
    ///      hooks keep updating, so gameplay logic and tests behave identically.
    /// Toggle with AudioSettingsStore.PlaybackEnabled (PlayerPrefs key mh.audio.playback.v2), e.g. the
    /// "Game Sound" button in AudioSettingsPanel, or call Apply().
    /// </summary>
    public static class AudioOutputGate
    {
        public const float UnmutedListenerVolume = 1f;

        public static bool IsMuted => !AudioSettingsStore.PlaybackEnabled;

        /// <summary>Applies the current kill-switch state to the global AudioListener volume.</summary>
        public static void Apply()
        {
            AudioListener.volume = IsMuted ? 0f : UnmutedListenerVolume;
            AudioListener.pause = false;
        }
    }
}
