using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class EndingRulesTests
    {
        [Test]
        public void EndingTypes_And_DungeonResultValues_AreAppended()
        {
            Assert.AreEqual((byte)0, (byte)GameEnding.None);
            Assert.AreEqual((byte)1, (byte)GameEnding.RoyalBlade);
            Assert.AreEqual(28, (int)DungeonActionResult.PartTaken);
            Assert.AreEqual(29, (int)DungeonActionResult.EndingAlreadyClaimed);
            Assert.AreEqual(30, (int)DungeonActionResult.AltarSealed);
            Assert.AreEqual(ulong.MaxValue, EndingRules.NoHolder);
        }

        [Test]
        public void AltarPrompt_FourArg_IsActionableOnlyAfterBossAndBeforeClaim()
        {
            Assert.IsFalse(DungeonRules.ResolveFinaleAltarPrompt(false, 5, true, GameEnding.None).HasTarget);
            Assert.IsFalse(DungeonRules.ResolveFinaleAltarPrompt(true, 4, true, GameEnding.None).HasTarget);

            DungeonPrompt sealedPrompt = DungeonRules.ResolveFinaleAltarPrompt(true, 5, false, GameEnding.None);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, sealedPrompt.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, sealedPrompt.Status);
            Assert.AreEqual("The royal altar is silent.", sealedPrompt.Text);
            Assert.IsFalse(sealedPrompt.IsActionable);

            DungeonPrompt ready = DungeonRules.ResolveFinaleAltarPrompt(true, 5, true, GameEnding.None);
            Assert.IsTrue(ready.HasTarget);
            Assert.IsTrue(ready.IsActionable);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, ready.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, ready.Status);
            Assert.AreEqual("Take the royal blade: [E]", ready.Text);

            DungeonPrompt claimed = DungeonRules.ResolveFinaleAltarPrompt(true, 5, true, GameEnding.RoyalBlade);
            Assert.IsTrue(claimed.HasTarget);
            Assert.IsFalse(claimed.IsActionable);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, claimed.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, claimed.Status);
            Assert.AreEqual("The royal altar rests. The royal blade has been claimed.", claimed.Text);
            Assert.AreEqual(EndingRules.EndingClaimedAltarText, DungeonRules.ResolveFinaleAltarPrompt(true, 5, false, GameEnding.RoyalBlade).Text, "Claimed wins even without the boss flag.");

            // Legacy 3-arg overload stays as Plan 7 pinned it.
            DungeonPrompt legacy = DungeonRules.ResolveFinaleAltarPrompt(true, 5, true);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, legacy.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, legacy.Status);
            Assert.IsFalse(legacy.IsActionable);
            Assert.AreEqual(DungeonRules.AltarAwakenedText, legacy.Text);
        }

        [Test]
        public void EndingCopy_MatchesPinnedTexts()
        {
            Assert.AreEqual("ENDING - The Royal Blade is reclaimed", EndingRules.EndingTitleText);
            Assert.AreEqual("Take the royal blade: [E]", EndingRules.RoyalBladePromptText);
            Assert.AreEqual("The royal altar rests. The royal blade has been claimed.", EndingRules.EndingClaimedAltarText);
            Assert.AreEqual("Press Return to Lobby to continue.", EndingRules.EndingHostHintText);
            Assert.AreEqual("The host will return everyone to the lobby.", EndingRules.EndingClientHintText);
            Assert.AreEqual(
                "Player 1 raises the Royal Blade. The usurper's curse breaks and the village is free!",
                EndingRules.FormatEndingBody(1));
            Assert.AreEqual(
                "Player 3 raises the Royal Blade. The usurper's curse breaks and the village is free!",
                EndingRules.FormatEndingBody(3));
            Assert.AreEqual(EndingRules.FormatEndingBody(1), EndingRules.FormatEndingBody(0));
            Assert.AreEqual(EndingRules.FormatEndingBody(1), EndingRules.FormatEndingBody(-2));
        }
    }
}
