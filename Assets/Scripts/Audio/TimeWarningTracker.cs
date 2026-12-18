using System;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Pure state machine for the day-time warning sounds (SoundDesignDoc §4 B, Phase B):
    /// 60 s and 30 s warnings once per day, then one tick per second for the last 10 seconds.
    /// No Unity scene state lives here, so it is fully testable without a networked cycle.
    /// "Adopt-first-quiet": Adopt() takes a snapshot of an already-running day without firing
    /// any sound for thresholds that already passed (late join rule).
    /// </summary>
    public sealed class TimeWarningTracker
    {
        public const float Warning60ThresholdSeconds = 60f;
        public const float Warning30ThresholdSeconds = 30f;
        public const float CountdownThresholdSeconds = 10f;

        private int _dayNumber = -1;

        public bool FiredWarning60 { get; private set; }
        public bool FiredWarning30 { get; private set; }
        public int LastTickSecond { get; private set; } = -1;

        public int DayNumber => _dayNumber;

        /// <summary>Silently adopts the current day/time state (no callbacks, no sounds).</summary>
        public void Adopt(int dayNumber, DayNightPhase phase, float remainingSeconds)
        {
            _dayNumber = dayNumber;
            bool isDay = phase == DayNightPhase.Day;
            FiredWarning60 = !isDay || remainingSeconds <= Warning60ThresholdSeconds;
            FiredWarning30 = !isDay || remainingSeconds <= Warning30ThresholdSeconds;
            if (isDay && CountdownThresholdSeconds >= remainingSeconds && remainingSeconds > 0f)
            {
                LastTickSecond = Mathf.CeilToInt(remainingSeconds);
            }
            else
            {
                LastTickSecond = -1;
            }
        }

        /// <summary>
        /// Advances the tracker with the replicated clock and reports the sounds that should play
        /// now through <paramref name="play"/> (may be null).
        /// </summary>
        public void Update(int dayNumber, DayNightPhase phase, float remainingSeconds, bool tickEnabled, Action<SfxId> play)
        {
            if (phase != DayNightPhase.Day)
            {
                if (dayNumber != _dayNumber || LastTickSecond != -1 || !FiredWarning60 || !FiredWarning30)
                {
                    Adopt(dayNumber, phase, remainingSeconds);
                }

                return;
            }

            if (dayNumber != _dayNumber)
            {
                // A brand new day: arm every warning again (the DayNightChange replace already adopts,
                // this is the safety net if a day number changes without an event).
                _dayNumber = dayNumber;
                FiredWarning60 = false;
                FiredWarning30 = false;
                LastTickSecond = -1;
            }

            if (remainingSeconds <= 0f)
            {
                return;
            }

            if (!FiredWarning60 && remainingSeconds <= Warning60ThresholdSeconds)
            {
                FiredWarning60 = true;
                if (remainingSeconds > Warning30ThresholdSeconds)
                {
                    Emit(play, SfxId.TimeWarning60);
                }
            }

            if (!FiredWarning30 && remainingSeconds <= Warning30ThresholdSeconds)
            {
                FiredWarning30 = true;
                if (remainingSeconds > CountdownThresholdSeconds)
                {
                    Emit(play, SfxId.TimeWarning30);
                }
            }

            if (remainingSeconds <= CountdownThresholdSeconds)
            {
                int second = Mathf.CeilToInt(remainingSeconds);
                if (second >= 1 && second <= (int)CountdownThresholdSeconds && second != LastTickSecond)
                {
                    LastTickSecond = second;
                    if (tickEnabled)
                    {
                        Emit(play, SfxId.TimeCountdownTick);
                    }
                }
            }
        }

        private static void Emit(Action<SfxId> play, SfxId id)
        {
            if (play != null)
            {
                play(id);
            }
        }
    }
}
