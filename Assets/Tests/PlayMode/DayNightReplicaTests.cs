using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class DayNightReplicaTests
    {
        [Test]
        public void Adopt_NightSnapshot_ShowsNightWithNoChange()
        {
            var replica = new DayNightReplica();
            replica.Adopt(3, DayNightPhase.Night, DayNightClock.Untimed);
            Assert.IsTrue(replica.HasState);
            Assert.AreEqual(3, replica.DayNumber);
            Assert.AreEqual(DayNightPhase.Night, replica.Phase);
            Assert.AreEqual(DayNightClock.Untimed, replica.PhaseRemainingSeconds, 0.0001f);
            replica.Advance(10f);
            Assert.AreEqual(DayNightClock.Untimed, replica.PhaseRemainingSeconds, 0.0001f);
            Assert.IsNull(replica.Apply(3, DayNightPhase.Night, DayNightClock.Untimed), "Repeated night sync must not raise a transition.");
        }

        [Test]
        public void Apply_ReportsChangeOnlyWhenPhaseChanges_AndResyncsRemaining()
        {
            var replica = new DayNightReplica();
            replica.Adopt(1, DayNightPhase.Day, 210f);
            replica.Advance(1f);
            Assert.AreEqual(209f, replica.PhaseRemainingSeconds, 0.001f);

            Assert.IsNull(replica.Apply(1, DayNightPhase.Day, 100f), "Same-phase sync must not raise a transition.");
            Assert.AreEqual(100f, replica.PhaseRemainingSeconds, 0.001f, "Sync must overwrite predicted remaining.");

            DayNightChange? toNight = replica.Apply(1, DayNightPhase.Night, DayNightClock.Untimed);
            Assert.IsTrue(toNight.HasValue);
            Assert.AreEqual(DayNightPhase.Day, toNight.Value.PreviousPhase);
            Assert.AreEqual(DayNightPhase.Night, toNight.Value.NewPhase);
            Assert.AreEqual(1, toNight.Value.DayNumber);
            Assert.AreEqual(DayNightClock.Untimed, replica.PhaseRemainingSeconds, 0.001f);
            Assert.IsNull(replica.Apply(1, DayNightPhase.Night, DayNightClock.Untimed));

            replica.Advance(5f);
            DayNightChange? toDay = replica.Apply(2, DayNightPhase.Day, 210f);
            Assert.IsTrue(toDay.HasValue);
            Assert.AreEqual(DayNightPhase.Night, toDay.Value.PreviousPhase);
            Assert.AreEqual(DayNightPhase.Day, toDay.Value.NewPhase);
            Assert.AreEqual(2, toDay.Value.DayNumber);
            Assert.AreEqual(2, replica.DayNumber);
            Assert.AreEqual(210f, replica.PhaseRemainingSeconds, 0.001f);
        }

        [Test]
        public void Advance_PredictsDayCountdown_NeverNegative_AndIgnoresInvalidDelta()
        {
            var replica = new DayNightReplica();
            replica.Adopt(1, DayNightPhase.Day, 1f);
            replica.Advance(0.4f);
            Assert.AreEqual(0.6f, replica.PhaseRemainingSeconds, 0.0001f);
            replica.Advance(0f);
            replica.Advance(-2f);
            Assert.AreEqual(0.6f, replica.PhaseRemainingSeconds, 0.0001f);
            replica.Advance(5f);
            Assert.AreEqual(0f, replica.PhaseRemainingSeconds, 0.0001f, "Client prediction clamps at zero; only the server leaves Day.");
            Assert.AreEqual(DayNightPhase.Day, replica.Phase);
        }

        [Test]
        public void Apply_WithoutAdopt_InitializesWithoutChange()
        {
            var replica = new DayNightReplica();
            Assert.IsNull(replica.Apply(2, DayNightPhase.Day, 50f));
            Assert.IsTrue(replica.HasState);
            Assert.AreEqual(2, replica.DayNumber);
            Assert.AreEqual(50f, replica.PhaseRemainingSeconds, 0.0001f);
        }
    }
}
