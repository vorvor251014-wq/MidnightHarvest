using System;
using System.Globalization;

namespace ChromaDemo
{
    /// <summary>
    /// Central economy and tax rules for Midnight Harvest (Plan 4). Pure C# so every number,
    /// formula and UI string can be tested without networking. All balance values live here
    /// (Plan 10 tunes balance from this single file).
    /// </summary>
    public static class EconomyRules
    {
        public const int TaxPeriodDays = 3;
        public const int InitialRound = 1;
        public const int InitialStartDay = 1;
        public const int InitialDueDay = InitialStartDay + TaxPeriodDays - 1;
        public const int FirstTaxAmount = 100;
        public const int TaxRound4Amount = 700;
        public const int TaxGrowthAfterRound4 = 500;
        public const int DebtInterestPercent = 25;
        public const int DebtCeiling = 1000;
        public const int MaxOverdueRounds = 3;
        public const int StartingMoney = 40;
        public const int RiceSellPrice = 10;
        public const int SeedUnitPrice = 5;
        public const int SeedBundleSize = 4;
        public const int SeedBundlePrice = 20;
        public const float InteractRange = FarmRules.InteractRange;
        public const string SeizedPromptText = "Farm seized - game over";

        private static readonly int[] EarlyTaxes = { FirstTaxAmount, 220, 400, TaxRound4Amount };

        public static int TaxAmountForRound(int round)
        {
            if (round <= 1)
            {
                return EarlyTaxes[0];
            }

            if (round <= EarlyTaxes.Length)
            {
                return EarlyTaxes[round - 1];
            }

            long amount = EarlyTaxes[EarlyTaxes.Length - 1] + (long)(round - EarlyTaxes.Length) * TaxGrowthAfterRound4;
            return ClampToInt(amount);
        }

        public static int ApplyInterest(int debt)
        {
            return ClampToInt(ApplyInterestLong(debt));
        }

        private static long ApplyInterestLong(long debt)
        {
            if (debt <= 0)
            {
                return 0;
            }

            return (debt * (100 + DebtInterestPercent) + 99) / 100;
        }

        private static int ClampToInt(long value)
        {
            if (value > int.MaxValue)
            {
                return int.MaxValue;
            }

            if (value < 0)
            {
                return 0;
            }

            return (int)value;
        }

        public static int SellRiceProceeds(int rice)
        {
            return rice <= 0 ? 0 : rice * RiceSellPrice;
        }

        public static EconomyActionResult CheckSellRice(int riceStock, bool gameOver)
        {
            if (gameOver)
            {
                return EconomyActionResult.GameOver;
            }

            return riceStock <= 0 ? EconomyActionResult.NoRice : EconomyActionResult.Ok;
        }

        public static EconomyActionResult CheckBuySeeds(int money, bool gameOver)
        {
            if (gameOver)
            {
                return EconomyActionResult.GameOver;
            }

            return money < SeedBundlePrice ? EconomyActionResult.InsufficientFunds : EconomyActionResult.Ok;
        }

        public static int TotalObligation(int roundTax, bool roundPaid, int debt)
        {
            return (roundPaid ? 0 : Math.Max(0, roundTax)) + Math.Max(0, debt);
        }

        public static EconomyActionResult CheckPayTax(int money, int roundTax, bool roundPaid, int debt, bool gameOver)
        {
            if (gameOver)
            {
                return EconomyActionResult.GameOver;
            }

            int obligation = TotalObligation(roundTax, roundPaid, debt);
            if (obligation <= 0)
            {
                return EconomyActionResult.NothingDue;
            }

            return money < obligation ? EconomyActionResult.InsufficientFunds : EconomyActionResult.Ok;
        }

        public static TaxSettlement SettleRound(
            int round,
            bool roundPaid,
            int money,
            int debt,
            int overdueRounds,
            int debtCeiling = DebtCeiling,
            int maxOverdueRounds = MaxOverdueRounds)
        {
            int taxDue = roundPaid ? 0 : TaxAmountForRound(round);
            int paid = Math.Min(Math.Max(0, money), taxDue);
            int shortfall = taxDue - paid;
            int debtBefore = Math.Max(0, debt);
            long rawDebt = (long)debtBefore + shortfall;
            long debtAfterLong = ApplyInterestLong(rawDebt);
            int debtAfter = ClampToInt(debtAfterLong);
            int interest = ClampToInt(debtAfterLong - rawDebt);
            bool fullyPaid = shortfall == 0;
            int overdue = Math.Max(0, overdueRounds) + (fullyPaid ? 0 : 1);

            GameOverReason reason = GameOverReason.None;
            if (debtAfterLong > debtCeiling)
            {
                reason = GameOverReason.DebtCeiling;
            }
            else if (overdue >= maxOverdueRounds)
            {
                reason = GameOverReason.OverdueRounds;
            }

            return new TaxSettlement(
                round,
                taxDue,
                paid,
                shortfall,
                interest,
                debtBefore,
                debtAfter,
                fullyPaid,
                overdue,
                reason != GameOverReason.None,
                reason);
        }

        public static EconomyPrompt ResolvePrompt(
            EconomyStationKind station,
            int money,
            int riceStock,
            int roundTax,
            bool roundPaid,
            int debt,
            bool gameOver)
        {
            if (station != EconomyStationKind.SeedShop && station != EconomyStationKind.RiceBuyer && station != EconomyStationKind.TaxCollector)
            {
                return EconomyPrompt.None;
            }

            if (gameOver)
            {
                return new EconomyPrompt(true, station, EconomyActionResult.GameOver, SeizedPromptText);
            }

            switch (station)
            {
                case EconomyStationKind.SeedShop:
                    if (CheckBuySeeds(money, false) != EconomyActionResult.Ok)
                    {
                        return new EconomyPrompt(
                            true,
                            station,
                            EconomyActionResult.InsufficientFunds,
                            string.Format(CultureInfo.InvariantCulture, "Seed stall: Not enough money (need {0})", SeedBundlePrice));
                    }

                    return new EconomyPrompt(
                        true,
                        station,
                        EconomyActionResult.Ok,
                        string.Format(CultureInfo.InvariantCulture, "Seed stall: [E] Buy {0} seeds ({1})", SeedBundleSize, SeedBundlePrice));

                case EconomyStationKind.RiceBuyer:
                    if (CheckSellRice(riceStock, false) != EconomyActionResult.Ok)
                    {
                        return new EconomyPrompt(true, station, EconomyActionResult.NoRice, "Rice buyer: No rice to sell");
                    }

                    return new EconomyPrompt(
                        true,
                        station,
                        EconomyActionResult.Ok,
                        string.Format(CultureInfo.InvariantCulture, "Rice buyer: [E] Sell {0} rice (+{1})", riceStock, SellRiceProceeds(riceStock)));

                case EconomyStationKind.TaxCollector:
                    int obligation = TotalObligation(roundTax, roundPaid, debt);
                    EconomyActionResult check = CheckPayTax(money, roundTax, roundPaid, debt, false);
                    if (check == EconomyActionResult.NothingDue)
                    {
                        return new EconomyPrompt(true, station, check, "Tax collector: Nothing due");
                    }

                    if (check != EconomyActionResult.Ok)
                    {
                        return new EconomyPrompt(
                            true,
                            station,
                            check,
                            string.Format(CultureInfo.InvariantCulture, "Tax collector: Not enough money (need {0})", obligation));
                    }

                    return new EconomyPrompt(
                        true,
                        station,
                        check,
                        string.Format(CultureInfo.InvariantCulture, "Tax collector: [E] Pay {0}", obligation));
            }

            return EconomyPrompt.None;
        }

        public static string FormatMoneyLine(int money)
        {
            return string.Format(CultureInfo.InvariantCulture, "Money: {0}", money);
        }

        public static string FormatDebtLine(int debt)
        {
            return string.Format(CultureInfo.InvariantCulture, "Debt: {0}", debt);
        }

        public static string FormatSpecialLine(int special)
        {
            return string.Format(CultureInfo.InvariantCulture, "Special: {0}", special);
        }

        public static string FormatTaxLine(int roundTax, bool roundPaid, int dueDay)
        {
            return roundPaid
                ? string.Format(CultureInfo.InvariantCulture, "Tax: Paid (due Day {0})", dueDay)
                : string.Format(CultureInfo.InvariantCulture, "Tax: {0} (due Day {1})", roundTax, dueDay);
        }

        public static string GameOverMessage(GameOverReason reason)
        {
            switch (reason)
            {
                case GameOverReason.DebtCeiling:
                    return "GAME OVER - Farm seized (debt limit reached)";
                case GameOverReason.OverdueRounds:
                    return "GAME OVER - Farm seized (tax overdue)";
                case GameOverReason.Wipe:
                    return "GAME OVER - The party was wiped in the dungeon";
                default:
                    return string.Empty;
            }
        }
    }
}
