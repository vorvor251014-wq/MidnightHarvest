using System;

namespace ChromaDemo
{
    // Economy data types shared by EconomyRules and EconomyManager (Plan 4).
    public enum EconomyStationKind : byte
    {
        None = 0,
        SeedShop = 1,
        RiceBuyer = 2,
        TaxCollector = 3,
    }

    public enum EconomyActionResult
    {
        Ok = 0,
        NotServer = 1,
        InvalidStation = 2,
        InvalidAmount = 3,
        InsufficientFunds = 4,
        NoRice = 5,
        NothingDue = 6,
        GameOver = 7,
        NotInDungeon = 8,
        NoFarm = 9,
    }

    public enum GameOverReason : byte
    {
        None = 0,
        DebtCeiling = 1,
        OverdueRounds = 2,
        Wipe = 3,
    }

    public readonly struct EconomyPrompt
    {
        public static readonly EconomyPrompt None = new EconomyPrompt(false, EconomyStationKind.None, EconomyActionResult.Ok, string.Empty);

        public readonly bool HasTarget;
        public readonly EconomyStationKind Station;
        public readonly EconomyActionResult Status;
        public readonly string Text;

        public bool IsActionable => HasTarget && Status == EconomyActionResult.Ok;

        public EconomyPrompt(bool hasTarget, EconomyStationKind station, EconomyActionResult status, string text)
        {
            HasTarget = hasTarget;
            Station = station;
            Status = status;
            Text = text ?? string.Empty;
        }
    }

    public readonly struct TaxSettlement
    {
        public readonly int Round;
        public readonly int TaxDue;
        public readonly int Paid;
        public readonly int Shortfall;
        public readonly int Interest;
        public readonly int DebtBefore;
        public readonly int DebtAfter;
        public readonly bool RoundPaid;
        public readonly int OverdueRounds;
        public readonly bool GameOver;
        public readonly GameOverReason Reason;

        public TaxSettlement(
            int round,
            int taxDue,
            int paid,
            int shortfall,
            int interest,
            int debtBefore,
            int debtAfter,
            bool roundPaid,
            int overdueRounds,
            bool gameOver,
            GameOverReason reason)
        {
            Round = round;
            TaxDue = taxDue;
            Paid = paid;
            Shortfall = shortfall;
            Interest = interest;
            DebtBefore = debtBefore;
            DebtAfter = debtAfter;
            RoundPaid = roundPaid;
            OverdueRounds = overdueRounds;
            GameOver = gameOver;
            Reason = reason;
        }
    }
}
