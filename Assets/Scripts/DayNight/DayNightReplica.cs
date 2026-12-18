using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Client-side mirror of the server's day/night state. Adopt() applies the initial snapshot
    /// without raising a transition (late joiners must not hear the bell); Apply() reports a
    /// change only when the synced phase differs from the one held; Advance() predicts the day
    /// countdown locally between network updates.
    /// </summary>
    public sealed class DayNightReplica
    {
        public int DayNumber { get; private set; } = 1;
        public DayNightPhase Phase { get; private set; } = DayNightPhase.Day;
        public float PhaseRemainingSeconds { get; private set; } = DayNightClock.Untimed;
        public bool HasState { get; private set; }
        public int Epoch { get; private set; }

        /// <summary>True when the last Sync adopted a new epoch on an existing state (server reset).</summary>
        public bool LastSyncWasReset { get; private set; }

        /// <summary>
        /// Client-side update from the replicated snapshot. The first sync and any epoch change
        /// (server reset) adopt the snapshot silently and never fire a transition; between resets
        /// this reports phase changes like Apply and predicts the countdown unless paused.
        /// </summary>
        public DayNightChange? Sync(int epoch, int dayNumber, DayNightPhase phase, float remainingSeconds, float deltaTime, bool paused)
        {
            LastSyncWasReset = false;
            if (!HasState || epoch != Epoch)
            {
                LastSyncWasReset = HasState;
                Epoch = epoch;
                Adopt(dayNumber, phase, remainingSeconds);
                return null;
            }

            DayNightChange? change = Apply(dayNumber, phase, remainingSeconds);
            if (!paused)
            {
                Advance(deltaTime);
            }

            return change;
        }

        public void Adopt(int dayNumber, DayNightPhase phase, float remainingSeconds)
        {
            HasState = true;
            DayNumber = dayNumber;
            Phase = phase;
            PhaseRemainingSeconds = phase == DayNightPhase.Day ? Mathf.Max(0f, remainingSeconds) : DayNightClock.Untimed;
        }

        public DayNightChange? Apply(int dayNumber, DayNightPhase phase, float remainingSeconds)
        {
            DayNightPhase previousPhase = Phase;
            bool hadState = HasState;
            Adopt(dayNumber, phase, remainingSeconds);
            if (!hadState || previousPhase == phase)
            {
                return null;
            }

            return new DayNightChange(previousPhase, phase, dayNumber);
        }

        public void Advance(float deltaTime)
        {
            if (!HasState || Phase != DayNightPhase.Day || !(deltaTime > 0f) || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            {
                return;
            }

            PhaseRemainingSeconds = Mathf.Max(0f, PhaseRemainingSeconds - deltaTime);
        }
    }
}
