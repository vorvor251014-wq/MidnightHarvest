using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class FarmRulesTests
    {
        [Test]
        public void Defaults_MatchDesignNumbers()
        {
            Assert.AreEqual(11, FarmRules.FieldCount, "Owner design: 11 fields (1 free + 10 locked).");
            Assert.AreEqual(24, FarmRules.FirstFieldSquares, "Field 1 is free with 24 squares (4x6).");
            Assert.AreEqual(16, FarmRules.LockedFieldSquares, "Fields 2..11 have 16 squares each (4x4).");
            Assert.AreEqual(184, FarmRules.TotalSquareCount, "24 + 10 x 16 = 184 squares.");
            Assert.AreEqual(184, FarmRules.DefaultPlotCount);
            Assert.AreEqual(8, FarmRules.LegacyPlotCount, "Pre-expansion board size for save migration.");
            Assert.AreEqual(184, FarmRules.MaxPlotCount);
            Assert.AreEqual(24, FarmRules.InitialUnlockedPlotCount, "Field 1 (24 squares) is free from the start.");
            Assert.AreEqual(1, FarmRules.InitialUnlockedFieldCount);
            Assert.AreEqual(4, FarmRules.BaseYieldPerPlot);
            Assert.AreEqual(1.5f, FarmRules.FertilizedYieldMultiplier, 0.0001f);
            Assert.AreEqual(6, FarmRules.FertilizedYieldPerPlot);
            Assert.AreEqual(1, FarmRules.SeedsPerSow);
            Assert.AreEqual(1, FarmRules.FertilizerPerUse);
            Assert.AreEqual(10, FarmRules.TemporaryDailySeedSupply, "Owner feedback: start each run with 10 rice seeds.");
            Assert.AreEqual(2, FarmRules.TemporaryDailyFertilizerSupply);
            Assert.AreEqual(4f, FarmRules.InteractRange, 0.0001f);
            Assert.AreEqual("Farm closed at night", FarmRules.ClosedPromptText);
        }

        [Test]
        public void ActionFor_MapsEachStageToExpectedAction()
        {
            Assert.AreEqual(FarmAction.Sow, FarmRules.ActionFor(FarmPlotStage.Empty));
            Assert.AreEqual(FarmAction.Water, FarmRules.ActionFor(FarmPlotStage.Seeded));
            Assert.AreEqual(FarmAction.Fertilize, FarmRules.ActionFor(FarmPlotStage.Watered));
            Assert.AreEqual(FarmAction.Harvest, FarmRules.ActionFor(FarmPlotStage.Grown));
            Assert.AreEqual(FarmAction.None, FarmRules.ActionFor((FarmPlotStage)99));
        }

        [Test]
        public void CheckAction_RejectsClosedFarm_AndMissingSupplies()
        {
            var empty = new FarmPlotState(FarmPlotStage.Empty, false);
            var seeded = new FarmPlotState(FarmPlotStage.Seeded, false);
            var watered = new FarmPlotState(FarmPlotStage.Watered, false);
            var grown = new FarmPlotState(FarmPlotStage.Grown, true);

            Assert.AreEqual(FarmActionResult.FarmClosed, FarmRules.Check(grown, false, 8, 2), "Night closes the farm even for harvest.");
            Assert.AreEqual(FarmActionResult.NoSeeds, FarmRules.Check(empty, true, 0, 2));
            Assert.AreEqual(FarmActionResult.Ok, FarmRules.Check(empty, true, 1, 0));
            Assert.AreEqual(FarmActionResult.Ok, FarmRules.Check(seeded, true, 0, 0), "Watering needs no stock.");
            Assert.AreEqual(FarmActionResult.NoFertilizer, FarmRules.Check(watered, true, 8, 0));
            Assert.AreEqual(FarmActionResult.Ok, FarmRules.Check(watered, true, 0, 1));
            Assert.AreEqual(FarmActionResult.Ok, FarmRules.Check(grown, true, 0, 0), "Harvesting needs no stock.");
            Assert.AreEqual(FarmActionResult.WrongStage, FarmRules.Check(new FarmPlotState((FarmPlotStage)99, false), true, 8, 2));
        }

        [Test]
        public void CheckAction_RejectsMismatchedOrMissingAction()
        {
            var seeded = new FarmPlotState(FarmPlotStage.Seeded, false);
            var watered = new FarmPlotState(FarmPlotStage.Watered, false);
            Assert.AreEqual(FarmActionResult.WrongStage, FarmRules.CheckAction(seeded, FarmAction.None, true, 8, 2));
            Assert.AreEqual(FarmActionResult.WrongStage, FarmRules.CheckAction(seeded, FarmAction.Harvest, true, 8, 2));
            Assert.AreEqual(FarmActionResult.WrongStage, FarmRules.CheckAction(watered, FarmAction.Water, true, 8, 2));
            Assert.AreEqual(FarmActionResult.Ok, FarmRules.CheckAction(seeded, FarmAction.Water, true, 0, 0));
            Assert.AreEqual(FarmActionResult.NoFertilizer, FarmRules.CheckAction(watered, FarmAction.Fertilize, true, 8, 0));
            Assert.AreEqual(FarmActionResult.FarmClosed, FarmRules.CheckAction(seeded, FarmAction.Water, false, 8, 0), "Closed wins over stage checks.");
        }

        [Test]
        public void YieldFor_BaseIsFour_AndFertilizedIsPlusFiftyPercent()
        {
            Assert.AreEqual(4, FarmRules.YieldFor(false));
            Assert.AreEqual(6, FarmRules.YieldFor(true));
            Assert.AreEqual(FarmRules.BaseYieldPerPlot * 1.5f, FarmRules.YieldFor(true), 0.0001f);
        }

        [Test]
        public void NextState_TransitionsSowWaterFertilizeHarvest()
        {
            FarmPlotState seeded = FarmRules.NextState(FarmPlotState.Empty, FarmAction.Sow);
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Seeded, false), seeded);
            FarmPlotState watered = FarmRules.NextState(seeded, FarmAction.Water);
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Watered, false), watered);
            FarmPlotState grown = FarmRules.NextState(watered, FarmAction.Fertilize);
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, true), grown);
            FarmPlotState harvested = FarmRules.NextState(grown, FarmAction.Harvest);
            Assert.AreEqual(FarmPlotState.Empty, harvested);
            Assert.IsFalse(harvested.Fertilized);
            Assert.AreEqual(grown, FarmRules.NextState(grown, FarmAction.None));
            Assert.AreEqual(grown, FarmRules.NextState(grown, FarmAction.Sow), "Mismatched actions never mutate the plot.");
        }

        [Test]
        public void GrowOvernight_OnlyWateredPlotsRipen()
        {
            var seeded = new FarmPlotState(FarmPlotStage.Seeded, false);
            var watered = new FarmPlotState(FarmPlotStage.Watered, false);
            var grown = new FarmPlotState(FarmPlotStage.Grown, false);
            var fertilized = new FarmPlotState(FarmPlotStage.Grown, true);
            Assert.AreEqual(FarmPlotState.Empty, FarmRules.GrowOvernight(FarmPlotState.Empty));
            Assert.AreEqual(seeded, FarmRules.GrowOvernight(seeded), "Seeded without water must not grow.");
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, false), FarmRules.GrowOvernight(watered));
            Assert.AreEqual(grown, FarmRules.GrowOvernight(grown));
            Assert.AreEqual(fertilized, FarmRules.GrowOvernight(fertilized), "An already grown fertilized plot keeps its flag.");
        }

        [Test]
        public void ResolvePrompt_DescribesEachStage_AndIsActionableWhenOk()
        {
            FarmPrompt sow = FarmRules.ResolvePrompt(FarmPlotState.Empty, 0, true, 8, 2);
            Assert.IsTrue(sow.HasTarget);
            Assert.IsTrue(sow.IsActionable);
            Assert.AreEqual(0, sow.PlotIndex);
            Assert.AreEqual(FarmAction.Sow, sow.Action);
            Assert.AreEqual(FarmActionResult.Ok, sow.Status);
            Assert.AreEqual("Field 1 · Square 1: [E] Sow seed", sow.Text);

            FarmPrompt water = FarmRules.ResolvePrompt(new FarmPlotState(FarmPlotStage.Seeded, false), 3, true, 8, 2);
            Assert.AreEqual(FarmAction.Water, water.Action);
            Assert.IsTrue(water.IsActionable);
            Assert.AreEqual("Field 1 · Square 4: [E] Water", water.Text);

            FarmPrompt fertilize = FarmRules.ResolvePrompt(new FarmPlotState(FarmPlotStage.Watered, false), 1, true, 8, 2);
            Assert.AreEqual(FarmAction.Fertilize, fertilize.Action);
            Assert.IsTrue(fertilize.IsActionable);
            Assert.AreEqual("Field 1 · Square 2: [E] Fertilize (+50% yield, grows now)", fertilize.Text);

            FarmPrompt harvest = FarmRules.ResolvePrompt(new FarmPlotState(FarmPlotStage.Grown, false), 7, true, 8, 2);
            Assert.AreEqual(FarmAction.Harvest, harvest.Action);
            Assert.IsTrue(harvest.IsActionable);
            Assert.AreEqual("Field 1 · Square 8: [E] Harvest", harvest.Text);

            FarmPrompt harvestFertilized = FarmRules.ResolvePrompt(new FarmPlotState(FarmPlotStage.Grown, true), 7, true, 0, 0);
            Assert.IsTrue(harvestFertilized.IsActionable, "Harvest needs no stock.");
            Assert.AreEqual("Field 1 · Square 8: [E] Harvest (fertilized)", harvestFertilized.Text);
        }

        [Test]
        public void ResolvePrompt_ClosedOrMissingStock_IsNotActionable()
        {
            FarmPrompt closed = FarmRules.ResolvePrompt(new FarmPlotState(FarmPlotStage.Grown, false), 0, false, 8, 2);
            Assert.IsTrue(closed.HasTarget);
            Assert.IsFalse(closed.IsActionable);
            Assert.AreEqual(FarmActionResult.FarmClosed, closed.Status);
            Assert.AreEqual("Farm closed at night", closed.Text);

            FarmPrompt noSeeds = FarmRules.ResolvePrompt(FarmPlotState.Empty, 2, true, 0, 2);
            Assert.IsFalse(noSeeds.IsActionable);
            Assert.AreEqual(FarmAction.Sow, noSeeds.Action);
            Assert.AreEqual(FarmActionResult.NoSeeds, noSeeds.Status);
            Assert.AreEqual("Field 1 · Square 3: Out of seeds", noSeeds.Text);

            FarmPrompt noFertilizer = FarmRules.ResolvePrompt(new FarmPlotState(FarmPlotStage.Watered, false), 4, true, 8, 0);
            Assert.IsFalse(noFertilizer.IsActionable);
            Assert.AreEqual(FarmAction.Fertilize, noFertilizer.Action);
            Assert.AreEqual(FarmActionResult.NoFertilizer, noFertilizer.Status);
            Assert.AreEqual("Field 1 · Square 5: Watered - grows overnight", noFertilizer.Text);

            Assert.IsFalse(FarmPrompt.None.HasTarget);
            Assert.IsFalse(FarmPrompt.None.IsActionable);
            Assert.AreEqual("", FarmPrompt.None.Text);
            Assert.IsFalse(FarmRules.ResolvePrompt(FarmPlotState.Empty, -1, true, 8, 2).HasTarget);
        }

        [Test]
        public void PlotState_EqualityAndDefaults()
        {
            Assert.AreEqual(FarmPlotStage.Empty, default(FarmPlotState).Stage);
            Assert.AreEqual(FarmPlotState.Empty, default(FarmPlotState));
            var a = new FarmPlotState(FarmPlotStage.Grown, true);
            var b = new FarmPlotState(FarmPlotStage.Grown, true);
            var c = new FarmPlotState(FarmPlotStage.Grown, false);
            Assert.IsTrue(a.Equals(b));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.IsFalse(a.Equals(c));
            Assert.IsFalse(a.Equals((object)"not a plot"));
        }
    }
}



