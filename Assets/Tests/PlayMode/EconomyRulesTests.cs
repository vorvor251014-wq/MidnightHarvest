using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class EconomyRulesTests
    {
        [Test]
        public void Defaults_MatchDesignNumbers()
        {
            Assert.AreEqual(3, EconomyRules.TaxPeriodDays);
            Assert.AreEqual(1, EconomyRules.InitialRound);
            Assert.AreEqual(1, EconomyRules.InitialStartDay);
            Assert.AreEqual(3, EconomyRules.InitialDueDay);
            Assert.AreEqual(100, EconomyRules.FirstTaxAmount);
            Assert.AreEqual(700, EconomyRules.TaxRound4Amount);
            Assert.AreEqual(500, EconomyRules.TaxGrowthAfterRound4);
            Assert.AreEqual(25, EconomyRules.DebtInterestPercent);
            Assert.AreEqual(1000, EconomyRules.DebtCeiling);
            Assert.AreEqual(3, EconomyRules.MaxOverdueRounds);
            Assert.AreEqual(40, EconomyRules.StartingMoney);
            Assert.AreEqual(10, EconomyRules.RiceSellPrice);
            Assert.AreEqual(5, EconomyRules.SeedUnitPrice);
            Assert.AreEqual(4, EconomyRules.SeedBundleSize);
            Assert.AreEqual(20, EconomyRules.SeedBundlePrice);
            Assert.AreEqual(EconomyRules.SeedUnitPrice * EconomyRules.SeedBundleSize, EconomyRules.SeedBundlePrice);
            Assert.AreEqual(FarmRules.InteractRange, EconomyRules.InteractRange, 0.0001f);
            Assert.AreEqual("Farm seized - game over", EconomyRules.SeizedPromptText);
        }

        [Test]
        public void TaxAmountForRound_EscalatesEveryRound()
        {
            Assert.AreEqual(100, EconomyRules.TaxAmountForRound(0));
            Assert.AreEqual(100, EconomyRules.TaxAmountForRound(1));
            Assert.AreEqual(220, EconomyRules.TaxAmountForRound(2));
            Assert.AreEqual(400, EconomyRules.TaxAmountForRound(3));
            Assert.AreEqual(700, EconomyRules.TaxAmountForRound(4));
            Assert.AreEqual(1200, EconomyRules.TaxAmountForRound(5));
            Assert.AreEqual(1700, EconomyRules.TaxAmountForRound(6));
            Assert.AreEqual(2200, EconomyRules.TaxAmountForRound(7));
        }

        [Test]
        public void TaxAmountForRound_ClampsHugeRound_InsteadOfOverflowing()
        {
            Assert.AreEqual(499998700, EconomyRules.TaxAmountForRound(1000000));
            Assert.AreEqual(int.MaxValue, EconomyRules.TaxAmountForRound(int.MaxValue));
        }

        [Test]
        public void ApplyInterest_ExtremeDebt_ClampsInsteadOfOverflowing()
        {
            Assert.AreEqual(37500000, EconomyRules.ApplyInterest(30000000));
            Assert.AreEqual(int.MaxValue, EconomyRules.ApplyInterest(int.MaxValue));
        }

        [Test]
        public void SettleRound_ExtremeDebt_ClampsToIntMax()
        {
            TaxSettlement clamped = EconomyRules.SettleRound(1, false, 0, int.MaxValue, 0);
            Assert.AreEqual(int.MaxValue, clamped.DebtBefore);
            Assert.AreEqual(100, clamped.Shortfall);
            Assert.AreEqual(536870937, clamped.Interest);
            Assert.AreEqual(int.MaxValue, clamped.DebtAfter);
            Assert.AreEqual(1, clamped.OverdueRounds);
            Assert.IsTrue(clamped.GameOver);
            Assert.AreEqual(GameOverReason.DebtCeiling, clamped.Reason);

            TaxSettlement overMaxCeiling = EconomyRules.SettleRound(1, false, 0, int.MaxValue, 0, int.MaxValue, int.MaxValue);
            Assert.AreEqual(int.MaxValue, overMaxCeiling.DebtAfter);
            Assert.IsTrue(overMaxCeiling.GameOver, "The unclamped debt still exceeds the ceiling.");
            Assert.AreEqual(GameOverReason.DebtCeiling, overMaxCeiling.Reason);

            TaxSettlement belowClamp = EconomyRules.SettleRound(1, false, 0, 20000000, 0, int.MaxValue, int.MaxValue);
            Assert.AreEqual(25000125, belowClamp.DebtAfter);
            Assert.AreEqual(5000025, belowClamp.Interest);
            Assert.IsFalse(belowClamp.GameOver);
        }

        [Test]
        public void ApplyInterest_RoundsUpTwentyFivePercent()
        {
            Assert.AreEqual(0, EconomyRules.ApplyInterest(0));
            Assert.AreEqual(0, EconomyRules.ApplyInterest(-5));
            Assert.AreEqual(125, EconomyRules.ApplyInterest(100));
            Assert.AreEqual(75, EconomyRules.ApplyInterest(60));
            Assert.AreEqual(2, EconomyRules.ApplyInterest(1));
            Assert.AreEqual(432, EconomyRules.ApplyInterest(345));
            Assert.AreEqual(275, EconomyRules.ApplyInterest(220));
            Assert.AreEqual(962, EconomyRules.ApplyInterest(769));
        }

        [Test]
        public void SellAndBuyChecks_RespectFundsAndGameOver()
        {
            Assert.AreEqual(EconomyActionResult.NoRice, EconomyRules.CheckSellRice(0, false));
            Assert.AreEqual(EconomyActionResult.Ok, EconomyRules.CheckSellRice(1, false));
            Assert.AreEqual(EconomyActionResult.GameOver, EconomyRules.CheckSellRice(5, true));
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, EconomyRules.CheckBuySeeds(19, false));
            Assert.AreEqual(EconomyActionResult.Ok, EconomyRules.CheckBuySeeds(20, false));
            Assert.AreEqual(EconomyActionResult.GameOver, EconomyRules.CheckBuySeeds(100, true));
            Assert.AreEqual(0, EconomyRules.SellRiceProceeds(0));
            Assert.AreEqual(0, EconomyRules.SellRiceProceeds(-3));
            Assert.AreEqual(60, EconomyRules.SellRiceProceeds(6));
        }

        [Test]
        public void TotalObligation_And_CheckPayTax()
        {
            Assert.AreEqual(0, EconomyRules.TotalObligation(100, true, 0));
            Assert.AreEqual(100, EconomyRules.TotalObligation(100, false, 0));
            Assert.AreEqual(225, EconomyRules.TotalObligation(100, false, 125));
            Assert.AreEqual(125, EconomyRules.TotalObligation(100, true, 125));
            Assert.AreEqual(EconomyActionResult.NothingDue, EconomyRules.CheckPayTax(50, 100, true, 0, false));
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, EconomyRules.CheckPayTax(224, 100, false, 125, false));
            Assert.AreEqual(EconomyActionResult.Ok, EconomyRules.CheckPayTax(225, 100, false, 125, false));
            Assert.AreEqual(EconomyActionResult.GameOver, EconomyRules.CheckPayTax(500, 100, false, 125, true));
        }

        [Test]
        public void SettleRound_FullPayment_ClearsRoundWithoutDebt()
        {
            TaxSettlement s = EconomyRules.SettleRound(1, false, 250, 0, 0);
            Assert.AreEqual(1, s.Round);
            Assert.AreEqual(100, s.TaxDue);
            Assert.AreEqual(100, s.Paid);
            Assert.AreEqual(0, s.Shortfall);
            Assert.AreEqual(0, s.Interest);
            Assert.AreEqual(0, s.DebtBefore);
            Assert.AreEqual(0, s.DebtAfter);
            Assert.IsTrue(s.RoundPaid);
            Assert.AreEqual(0, s.OverdueRounds);
            Assert.IsFalse(s.GameOver);
            Assert.AreEqual(GameOverReason.None, s.Reason);

            TaxSettlement prepaid = EconomyRules.SettleRound(2, true, 50, 0, 0);
            Assert.AreEqual(220, EconomyRules.TaxAmountForRound(2));
            Assert.AreEqual(0, prepaid.TaxDue);
            Assert.AreEqual(0, prepaid.Paid);
            Assert.AreEqual(0, prepaid.Shortfall);
            Assert.IsTrue(prepaid.RoundPaid);
            Assert.AreEqual(0, prepaid.OverdueRounds);
            Assert.IsFalse(prepaid.GameOver);
        }

        [Test]
        public void SettleRound_Shortfall_BecomesDebtWithInterest_AndOverdueCounts()
        {
            TaxSettlement s = EconomyRules.SettleRound(1, false, 40, 0, 0);
            Assert.AreEqual(100, s.TaxDue);
            Assert.AreEqual(40, s.Paid);
            Assert.AreEqual(60, s.Shortfall);
            Assert.AreEqual(0, s.DebtBefore);
            Assert.AreEqual(75, s.DebtAfter);
            Assert.AreEqual(15, s.Interest);
            Assert.IsFalse(s.RoundPaid);
            Assert.AreEqual(1, s.OverdueRounds);
            Assert.IsFalse(s.GameOver);
            Assert.AreEqual(GameOverReason.None, s.Reason);
        }

        [Test]
        public void SettleRound_DebtCompoundsEveryRound_EvenWhenRoundPaid()
        {
            TaxSettlement first = EconomyRules.SettleRound(1, false, 40, 0, 0);
            Assert.AreEqual(75, first.DebtAfter);

            TaxSettlement second = EconomyRules.SettleRound(2, false, 0, first.DebtAfter, first.OverdueRounds);
            Assert.AreEqual(220, second.TaxDue);
            Assert.AreEqual(0, second.Paid);
            Assert.AreEqual(220, second.Shortfall);
            Assert.AreEqual(75, second.DebtBefore);
            Assert.AreEqual(369, second.DebtAfter);
            Assert.AreEqual(74, second.Interest);
            Assert.AreEqual(2, second.OverdueRounds);
            Assert.IsFalse(second.GameOver);

            TaxSettlement paidRoundWithDebt = EconomyRules.SettleRound(2, true, 500, 125, 1);
            Assert.AreEqual(0, paidRoundWithDebt.TaxDue);
            Assert.AreEqual(0, paidRoundWithDebt.Shortfall);
            Assert.AreEqual(125, paidRoundWithDebt.DebtBefore);
            Assert.AreEqual(157, paidRoundWithDebt.DebtAfter);
            Assert.AreEqual(32, paidRoundWithDebt.Interest);
            Assert.IsTrue(paidRoundWithDebt.RoundPaid);
            Assert.AreEqual(1, paidRoundWithDebt.OverdueRounds, "A prepaid round does not add an overdue count.");
            Assert.IsFalse(paidRoundWithDebt.GameOver);
        }

        [Test]
        public void SettleRound_GameOver_OnDebtCeiling()
        {
            TaxSettlement r1 = EconomyRules.SettleRound(1, false, 0, 0, 0);
            Assert.AreEqual(125, r1.DebtAfter);
            Assert.AreEqual(1, r1.OverdueRounds);
            Assert.IsFalse(r1.GameOver);

            TaxSettlement r2 = EconomyRules.SettleRound(2, false, 0, r1.DebtAfter, r1.OverdueRounds);
            Assert.AreEqual(432, r2.DebtAfter);
            Assert.AreEqual(2, r2.OverdueRounds);
            Assert.IsFalse(r2.GameOver);

            TaxSettlement r3 = EconomyRules.SettleRound(3, false, 0, r2.DebtAfter, r2.OverdueRounds);
            Assert.AreEqual(400, r3.TaxDue);
            Assert.AreEqual(1040, r3.DebtAfter);
            Assert.AreEqual(3, r3.OverdueRounds);
            Assert.IsTrue(r3.GameOver);
            Assert.AreEqual(GameOverReason.DebtCeiling, r3.Reason, "Debt ceiling is checked before the overdue count.");
        }

        [Test]
        public void SettleRound_GameOver_OnOverdueRounds()
        {
            TaxSettlement r1 = EconomyRules.SettleRound(1, false, 40, 0, 0, 100000, 2);
            Assert.IsFalse(r1.GameOver);
            Assert.AreEqual(1, r1.OverdueRounds);

            TaxSettlement r2 = EconomyRules.SettleRound(2, false, 0, r1.DebtAfter, r1.OverdueRounds, 100000, 2);
            Assert.AreEqual(369, r2.DebtAfter);
            Assert.AreEqual(2, r2.OverdueRounds);
            Assert.IsTrue(r2.GameOver);
            Assert.AreEqual(GameOverReason.OverdueRounds, r2.Reason);

            TaxSettlement underCeilingDefaultOverdue = EconomyRules.SettleRound(3, false, 0, 369, 2);
            Assert.AreEqual(962, underCeilingDefaultOverdue.DebtAfter);
            Assert.IsTrue(underCeilingDefaultOverdue.GameOver);
            Assert.AreEqual(GameOverReason.OverdueRounds, underCeilingDefaultOverdue.Reason);
        }

        [Test]
        public void ResolvePrompt_SeedShopMessages()
        {
            EconomyPrompt ok = EconomyRules.ResolvePrompt(EconomyStationKind.SeedShop, 40, 0, 100, false, 0, false);
            Assert.IsTrue(ok.HasTarget);
            Assert.IsTrue(ok.IsActionable);
            Assert.AreEqual(EconomyStationKind.SeedShop, ok.Station);
            Assert.AreEqual(EconomyActionResult.Ok, ok.Status);
            Assert.AreEqual("Seed stall: [E] Buy 4 seeds (20)", ok.Text);

            EconomyPrompt broke = EconomyRules.ResolvePrompt(EconomyStationKind.SeedShop, 19, 0, 100, false, 0, false);
            Assert.IsTrue(broke.HasTarget);
            Assert.IsFalse(broke.IsActionable);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, broke.Status);
            Assert.AreEqual("Seed stall: Not enough money (need 20)", broke.Text);
        }

        [Test]
        public void ResolvePrompt_RiceBuyerMessages()
        {
            EconomyPrompt ok = EconomyRules.ResolvePrompt(EconomyStationKind.RiceBuyer, 0, 6, 100, false, 0, false);
            Assert.IsTrue(ok.IsActionable);
            Assert.AreEqual(EconomyStationKind.RiceBuyer, ok.Station);
            Assert.AreEqual(EconomyActionResult.Ok, ok.Status);
            Assert.AreEqual("Rice buyer: [E] Sell 6 rice (+60)", ok.Text);

            EconomyPrompt empty = EconomyRules.ResolvePrompt(EconomyStationKind.RiceBuyer, 100, 0, 100, false, 0, false);
            Assert.IsTrue(empty.HasTarget);
            Assert.IsFalse(empty.IsActionable);
            Assert.AreEqual(EconomyActionResult.NoRice, empty.Status);
            Assert.AreEqual("Rice buyer: No rice to sell", empty.Text);
        }

        [Test]
        public void ResolvePrompt_TaxCollectorMessages_AndGameOver()
        {
            EconomyPrompt ok = EconomyRules.ResolvePrompt(EconomyStationKind.TaxCollector, 225, 0, 100, false, 125, false);
            Assert.IsTrue(ok.IsActionable);
            Assert.AreEqual("Tax collector: [E] Pay 225", ok.Text);

            EconomyPrompt paid = EconomyRules.ResolvePrompt(EconomyStationKind.TaxCollector, 10, 0, 100, true, 0, false);
            Assert.IsTrue(paid.HasTarget);
            Assert.IsFalse(paid.IsActionable);
            Assert.AreEqual(EconomyActionResult.NothingDue, paid.Status);
            Assert.AreEqual("Tax collector: Nothing due", paid.Text);

            EconomyPrompt broke = EconomyRules.ResolvePrompt(EconomyStationKind.TaxCollector, 224, 0, 100, false, 125, false);
            Assert.IsFalse(broke.IsActionable);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, broke.Status);
            Assert.AreEqual("Tax collector: Not enough money (need 225)", broke.Text);

            EconomyPrompt over = EconomyRules.ResolvePrompt(EconomyStationKind.SeedShop, 500, 6, 100, false, 0, true);
            Assert.IsTrue(over.HasTarget);
            Assert.IsFalse(over.IsActionable);
            Assert.AreEqual(EconomyActionResult.GameOver, over.Status);
            Assert.AreEqual("Farm seized - game over", over.Text);
            Assert.AreEqual("Farm seized - game over", EconomyRules.ResolvePrompt(EconomyStationKind.RiceBuyer, 500, 6, 100, false, 0, true).Text);
            Assert.AreEqual("Farm seized - game over", EconomyRules.ResolvePrompt(EconomyStationKind.TaxCollector, 500, 6, 100, false, 0, true).Text);
        }

        [Test]
        public void FormatLines_AndGameOverMessages()
        {
            Assert.AreEqual("Money: 40", EconomyRules.FormatMoneyLine(40));
            Assert.AreEqual("Debt: 75", EconomyRules.FormatDebtLine(75));
            Assert.AreEqual("Special: 12", EconomyRules.FormatSpecialLine(12));
            Assert.AreEqual("Tax: 100 (due Day 3)", EconomyRules.FormatTaxLine(100, false, 3));
            Assert.AreEqual("Tax: Paid (due Day 3)", EconomyRules.FormatTaxLine(100, true, 3));
            Assert.AreEqual("", EconomyRules.GameOverMessage(GameOverReason.None));
            Assert.AreEqual("GAME OVER - Farm seized (debt limit reached)", EconomyRules.GameOverMessage(GameOverReason.DebtCeiling));
            Assert.AreEqual("GAME OVER - Farm seized (tax overdue)", EconomyRules.GameOverMessage(GameOverReason.OverdueRounds));
            Assert.AreEqual("", EconomyRules.GameOverMessage((GameOverReason)99));
        }

        [Test]
        public void PromptNone_AndUnknownStation_ReturnNone()
        {
            Assert.IsFalse(EconomyPrompt.None.HasTarget);
            Assert.IsFalse(EconomyPrompt.None.IsActionable);
            Assert.AreEqual(EconomyStationKind.None, EconomyPrompt.None.Station);
            Assert.AreEqual("", EconomyPrompt.None.Text);
            Assert.IsFalse(EconomyRules.ResolvePrompt(EconomyStationKind.None, 40, 4, 100, false, 0, false).HasTarget);
            Assert.IsFalse(EconomyRules.ResolvePrompt((EconomyStationKind)99, 40, 4, 100, false, 0, false).HasTarget);
        }
    }
}
