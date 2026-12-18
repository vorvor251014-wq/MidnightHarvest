using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class DayNightClockTests
    {
        [Test]
        public void NewClock_StartsAtDayOneWithDefaultDuration()
        {
            Assert.AreEqual(210f, DayNightClock.DefaultDayDurationSeconds, 0.001f);
            Assert.AreEqual(-1f, DayNightClock.Untimed, 0.001f);
            var clock = new DayNightClock();
            Assert.AreEqual(1, clock.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);
            Assert.AreEqual(210f, clock.PhaseRemainingSeconds, 0.001f);
            Assert.AreEqual(210f, clock.DayDurationSeconds, 0.001f);
            Assert.IsFalse(clock.IsNight);
        }

        [Test]
        public void Tick_CountsDownDuringDay_NeverGoesNegative_AndExpiresExactlyOnce()
        {
            var clock = new DayNightClock(10f);
            Assert.AreEqual(DayNightTransition.None, clock.Tick(3.5f));
            Assert.AreEqual(6.5f, clock.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);

            Assert.AreEqual(DayNightTransition.DayToNight, clock.Tick(6.5f));
            Assert.AreEqual(DayNightPhase.Night, clock.Phase);
            Assert.AreEqual(DayNightClock.Untimed, clock.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(1, clock.DayNumber);

            Assert.AreEqual(DayNightTransition.None, clock.Tick(100000f), "Night must never time out or transition twice.");
            Assert.AreEqual(DayNightClock.Untimed, clock.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(1, clock.DayNumber);
        }

        [Test]
        public void Tick_HugeDelta_TransitionsOnceAndClampsAtZero()
        {
            var clock = new DayNightClock(210f);
            Assert.AreEqual(DayNightTransition.DayToNight, clock.Tick(99999f));
            Assert.AreEqual(DayNightPhase.Night, clock.Phase);
            Assert.AreEqual(DayNightClock.Untimed, clock.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(DayNightTransition.None, clock.Tick(1f));
        }

        [Test]
        public void Tick_IgnoresZeroNegativeAndNonFiniteDelta()
        {
            var clock = new DayNightClock(5f);
            Assert.AreEqual(DayNightTransition.None, clock.Tick(0f));
            Assert.AreEqual(DayNightTransition.None, clock.Tick(-3f));
            Assert.AreEqual(DayNightTransition.None, clock.Tick(float.NaN));
            Assert.AreEqual(DayNightTransition.None, clock.Tick(float.PositiveInfinity));
            Assert.AreEqual(5f, clock.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);
        }

        [Test]
        public void EndNight_OnlyFromNight_IncrementsDayNumberAndResetsFullDuration()
        {
            var clock = new DayNightClock(4f);
            Assert.AreEqual(DayNightTransition.None, clock.EndNight(), "Cannot end the night while it is still day.");
            Assert.AreEqual(1, clock.DayNumber);
            Assert.AreEqual(4f, clock.PhaseRemainingSeconds, 0.0001f);

            clock.Tick(4f);
            Assert.AreEqual(DayNightPhase.Night, clock.Phase);
            Assert.AreEqual(DayNightTransition.NightToDay, clock.EndNight());
            Assert.AreEqual(2, clock.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);
            Assert.AreEqual(4f, clock.PhaseRemainingSeconds, 0.0001f);

            Assert.AreEqual(DayNightTransition.None, clock.EndNight(), "A second EndNight in the same day must be rejected.");
            Assert.AreEqual(2, clock.DayNumber);

            clock.Tick(2f);
            clock.Tick(2f);
            Assert.AreEqual(DayNightPhase.Night, clock.Phase);
            Assert.AreEqual(2, clock.DayNumber);
            Assert.AreEqual(DayNightTransition.NightToDay, clock.EndNight());
            Assert.AreEqual(3, clock.DayNumber);
            Assert.AreEqual(4f, clock.PhaseRemainingSeconds, 0.0001f);
        }

        [Test]
        public void SetDayDuration_ClampsInvalidValues_AndRestartsOnlyDuringDay()
        {
            Assert.AreEqual(0.1f, DayNightClock.MinDayDurationSeconds, 0.0001f);
            Assert.AreEqual(3600f, DayNightClock.MaxDayDurationSeconds, 0.0001f);

            var clock = new DayNightClock(10f);
            clock.SetDayDuration(0f);
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, clock.PhaseRemainingSeconds, 0.0001f);

            clock.SetDayDuration(-5f);
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);

            clock.SetDayDuration(999999f);
            Assert.AreEqual(DayNightClock.MaxDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);

            clock.SetDayDuration(float.NaN);
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);

            clock.SetDayDuration(float.PositiveInfinity);
            Assert.AreEqual(DayNightClock.MaxDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);

            clock.SetDayDuration(float.NegativeInfinity);
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);

            clock.SetDayDuration(30f);
            Assert.AreEqual(30f, clock.PhaseRemainingSeconds, 0.0001f);

            clock.Tick(30f);
            Assert.AreEqual(DayNightPhase.Night, clock.Phase);
            clock.SetDayDuration(12f);
            Assert.AreEqual(DayNightClock.Untimed, clock.PhaseRemainingSeconds, 0.0001f, "Night stays untimed.");
            Assert.AreEqual(DayNightTransition.NightToDay, clock.EndNight());
            Assert.AreEqual(12f, clock.PhaseRemainingSeconds, 0.0001f);
        }

        [Test]
        public void Reset_ReturnsToDayOneWithFullDuration()
        {
            var clock = new DayNightClock(3f);
            clock.Tick(3f);
            clock.EndNight();
            clock.Tick(1f);
            clock.Reset();
            Assert.AreEqual(1, clock.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);
            Assert.AreEqual(3f, clock.PhaseRemainingSeconds, 0.0001f);
        }

        [Test]
        public void FormatClock_ShowsMinutesSeconds_RoundsUp_AndNeverNegative()
        {
            Assert.AreEqual("03:30", DayNightClock.FormatClock(DayNightPhase.Day, 210f));
            Assert.AreEqual("03:30", DayNightClock.FormatClock(DayNightPhase.Day, 209.01f));
            Assert.AreEqual("00:05", DayNightClock.FormatClock(DayNightPhase.Day, 4.2f));
            Assert.AreEqual("00:01", DayNightClock.FormatClock(DayNightPhase.Day, 0.01f));
            Assert.AreEqual("00:00", DayNightClock.FormatClock(DayNightPhase.Day, 0f));
            Assert.AreEqual("00:00", DayNightClock.FormatClock(DayNightPhase.Day, -3f));
            Assert.AreEqual("--:--", DayNightClock.FormatClock(DayNightPhase.Night, -1f));
            Assert.AreEqual("--:--", DayNightClock.FormatClock(DayNightPhase.Night, 99f));
        }

        [Test]
        public void FormatLabels_ShowDayNumberAndPhaseName()
        {
            Assert.AreEqual("Day 1", DayNightClock.FormatDayLabel(1));
            Assert.AreEqual("Day 12", DayNightClock.FormatDayLabel(12));
            Assert.AreEqual("DAY", DayNightClock.FormatPhaseLabel(DayNightPhase.Day));
            Assert.AreEqual("NIGHT", DayNightClock.FormatPhaseLabel(DayNightPhase.Night));
        }
    }
}
