using System.Globalization;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Pure server-side day/night state machine: Day counts down, Night never times out.
    /// Night only ends when the server explicitly calls EndNight (Plan 6/7 dungeon exit rule).
    /// </summary>
    public sealed class DayNightClock
    {
        public const float DefaultDayDurationSeconds = 210f; // 3:30 real time
        public const float Untimed = -1f;
        public const float MinDayDurationSeconds = 0.1f;
        public const float MaxDayDurationSeconds = 3600f;

        private float _dayDurationSeconds;

        public DayNightClock(float dayDurationSeconds = DefaultDayDurationSeconds)
        {
            _dayDurationSeconds = ClampDuration(dayDurationSeconds);
            DayNumber = 1;
            Phase = DayNightPhase.Day;
            PhaseRemainingSeconds = _dayDurationSeconds;
        }

        public float DayDurationSeconds => _dayDurationSeconds;
        public int DayNumber { get; private set; }
        public DayNightPhase Phase { get; private set; }
        public float PhaseRemainingSeconds { get; private set; }
        public bool IsNight => Phase == DayNightPhase.Night;

        public DayNightTransition Tick(float deltaTime)
        {
            if (Phase != DayNightPhase.Day || !(deltaTime > 0f) || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            {
                return DayNightTransition.None;
            }

            PhaseRemainingSeconds = Mathf.Max(0f, PhaseRemainingSeconds - deltaTime);
            if (PhaseRemainingSeconds > 0f)
            {
                return DayNightTransition.None;
            }

            Phase = DayNightPhase.Night;
            PhaseRemainingSeconds = Untimed;
            return DayNightTransition.DayToNight;
        }

        public DayNightTransition EndNight()
        {
            if (Phase != DayNightPhase.Night)
            {
                return DayNightTransition.None;
            }

            DayNumber++;
            Phase = DayNightPhase.Day;
            PhaseRemainingSeconds = _dayDurationSeconds;
            return DayNightTransition.NightToDay;
        }

        public void SetDayDuration(float seconds)
        {
            _dayDurationSeconds = ClampDuration(seconds);
            if (Phase == DayNightPhase.Day)
            {
                PhaseRemainingSeconds = _dayDurationSeconds;
            }
        }

        public void Reset()
        {
            DayNumber = 1;
            Phase = DayNightPhase.Day;
            PhaseRemainingSeconds = _dayDurationSeconds;
        }

        /// <summary>Plan 9: restore a saved morning (Day phase with a full day duration).</summary>
        public void RestoreDay(int dayNumber)
        {
            DayNumber = Mathf.Max(1, dayNumber);
            Phase = DayNightPhase.Day;
            PhaseRemainingSeconds = _dayDurationSeconds;
        }

        public static float ClampDuration(float seconds)
        {
            if (float.IsNaN(seconds))
            {
                return DefaultDayDurationSeconds;
            }

            if (float.IsPositiveInfinity(seconds))
            {
                return MaxDayDurationSeconds;
            }

            if (float.IsNegativeInfinity(seconds))
            {
                return MinDayDurationSeconds;
            }

            return Mathf.Clamp(seconds, MinDayDurationSeconds, MaxDayDurationSeconds);
        }

        public static string FormatClock(DayNightPhase phase, float secondsRemaining)
        {
            if (phase != DayNightPhase.Day)
            {
                return "--:--";
            }

            if (float.IsNaN(secondsRemaining))
            {
                secondsRemaining = 0f;
            }

            int totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, secondsRemaining));
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", totalSeconds / 60, totalSeconds % 60);
        }

        public static string FormatDayLabel(int dayNumber)
        {
            return string.Format(CultureInfo.InvariantCulture, "Day {0}", dayNumber);
        }

        public static string FormatPhaseLabel(DayNightPhase phase)
        {
            return phase == DayNightPhase.Day ? "DAY" : "NIGHT";
        }
    }
}
