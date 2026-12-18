using System.Globalization;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Pure farming rules for Midnight Harvest (Plan 3 + field redesign): stage transitions, yields,
    /// stock checks, field/square layout and the HUD prompt strings. Shared by the server
    /// (FarmManager) and clients (FarmInteractor) so both sides agree on what the interact key does.
    ///
    /// Owner design (final): the farm is made of 11 FIELDS (แปลง). Field 1 is the main field and is
    /// free from the start: 24 SQUARES (ช่อง) on a 4x6 chessboard. Fields 2..11 are new and locked
    /// until bought one field at a time with team money; each holds 16 squares on a 4x4 grid.
    /// Total = 24 + 10 * 16 = 184 squares. Square indexes are laid out field by field so field 1
    /// owns squares 0..23 and field k (2..11) owns 24 + (k-2)*16 .. +15.
    /// </summary>
    public static class FarmRules
    {
        public const int FieldCount = 11;
        public const int FirstFieldColumns = 4;
        public const int FirstFieldRows = 6;
        public const int FirstFieldSquares = FirstFieldColumns * FirstFieldRows; // 24
        public const int FieldColumns = 4;
        public const int FieldRows = 4;
        public const int LockedFieldSquares = FieldColumns * FieldRows; // 16
        public const int TotalSquareCount = FirstFieldSquares + (FieldCount - 1) * LockedFieldSquares; // 184
        public const int InitialUnlockedFieldCount = 1;

        // Flat square count == total squares on the standard board.
        public const int DefaultPlotCount = TotalSquareCount;
        public const int MaxPlotCount = TotalSquareCount;
        /// <summary>Square count of the pre-field 2x4 board; used to migrate old save files.</summary>
        public const int LegacyPlotCount = 8;
        /// <summary>Squares unlocked at the start: the whole free Field 1 (24).</summary>
        public const int InitialUnlockedPlotCount = FirstFieldSquares;

        public const int BaseYieldPerPlot = 4;
        public const float FertilizedYieldMultiplier = 1.5f;
        public const int SeedsPerSow = 1;
        public const int FertilizerPerUse = 1;

        // FARM-PLACEHOLDER: temporary daily supply until Plan 4 (seed shop) and Plan 8
        // (fertilizer crafting) replace it through FarmManager.ServerAddSeeds / ServerAddFertilizer.
        // Owner feedback: a new run starts with 10 rice seeds (was 8).
        public const int TemporaryDailySeedSupply = 10;
        /// <summary>Starter rice seeds granted to the team farm when a new run begins.</summary>
        public const int StartingSeedSupply = 10;
        public const int TemporaryDailyFertilizerSupply = 2;

        public const float InteractRange = 4f;
        public const string ClosedPromptText = "Farm closed at night";
        public const string SeizedPromptText = "Farm seized - game over";

        // Field expansion: Field 1 is free; Fields 2..11 are bought one at a time with team money
        // (FarmManager.ServerUnlockNextPlot -> EconomyManager.ServerSpendMoney).
        public const int InitialUnlockedPlotCountLegacy = 4;
        public const int BaseFieldUnlockCost = 120;
        public const int FieldUnlockCostStep = 60;
        public const string ExpansionShopTitle = "Farm Expansion";
        public const string ExpansionButtonLabel = "Buy";
        public const string AllUnlockedRowText = "All fields unlocked";

        /// <summary>Money needed to buy the field with 0-based <paramref name="fieldIndex"/> (1..10). Field 1 is free.</summary>
        public static int FieldUnlockCost(int fieldIndex)
        {
            if (fieldIndex <= 0)
            {
                return 0;
            }

            return BaseFieldUnlockCost + (Mathf.Clamp(fieldIndex, 1, FieldCount - 1) - 1) * FieldUnlockCostStep;
        }

        /// <summary>Price of the next field when <paramref name="unlockedFieldCount"/> fields are open.</summary>
        public static int UnlockCostForFieldCount(int unlockedFieldCount)
        {
            return unlockedFieldCount >= FieldCount ? 0 : FieldUnlockCost(Mathf.Max(1, unlockedFieldCount));
        }

        // ---- field / square index helpers ----

        /// <summary>0-based field index (0 = Field 1 .. 10 = Field 11) that owns a flat square index.</summary>
        public static int FieldIndexForSquare(int squareIndex)
        {
            if (squareIndex < 0)
            {
                return -1;
            }

            if (squareIndex < FirstFieldSquares)
            {
                return 0;
            }

            int field = 1 + (squareIndex - FirstFieldSquares) / LockedFieldSquares;
            return field < FieldCount ? field : -1;
        }

        public static int FieldStartSquare(int fieldIndex)
        {
            if (fieldIndex <= 0)
            {
                return 0;
            }

            return FirstFieldSquares + (fieldIndex - 1) * LockedFieldSquares;
        }

        public static int SquareCountForField(int fieldIndex)
        {
            return fieldIndex <= 0 ? FirstFieldSquares : LockedFieldSquares;
        }

        /// <summary>0-based square number inside its field.</summary>
        public static int LocalSquareIndex(int squareIndex)
        {
            int field = FieldIndexForSquare(squareIndex);
            return field < 0 ? -1 : squareIndex - FieldStartSquare(field);
        }

        public static int FieldNumber(int fieldIndex)
        {
            return fieldIndex + 1;
        }

        /// <summary>Number of usable squares when <paramref name="unlockedFieldCount"/> fields are open.</summary>
        public static int UnlockedSquaresForFields(int unlockedFieldCount)
        {
            int fields = Mathf.Clamp(unlockedFieldCount, 0, FieldCount);
            if (fields <= 0)
            {
                return 0;
            }

            return FirstFieldSquares + (fields - 1) * LockedFieldSquares;
        }

        /// <summary>Number of whole fields needed to cover <paramref name="squareCount"/> squares.</summary>
        public static int FieldsForSquareCount(int squareCount)
        {
            if (squareCount <= 0)
            {
                return 0;
            }

            if (squareCount <= FirstFieldSquares)
            {
                return 1;
            }

            int rest = squareCount - FirstFieldSquares;
            int extra = (rest + LockedFieldSquares - 1) / LockedFieldSquares;
            return Mathf.Clamp(1 + extra, 1, FieldCount);
        }

        public static int FertilizedYieldPerPlot => Mathf.RoundToInt(BaseYieldPerPlot * FertilizedYieldMultiplier);

        public static int YieldFor(bool fertilized)
        {
            return fertilized ? FertilizedYieldPerPlot : BaseYieldPerPlot;
        }

        public static FarmAction ActionFor(FarmPlotStage stage)
        {
            switch (stage)
            {
                case FarmPlotStage.Empty:
                    return FarmAction.Sow;
                case FarmPlotStage.Seeded:
                    return FarmAction.Water;
                case FarmPlotStage.Watered:
                    return FarmAction.Fertilize;
                case FarmPlotStage.Grown:
                    return FarmAction.Harvest;
                default:
                    return FarmAction.None;
            }
        }

        public static FarmActionResult CheckAction(FarmPlotState plot, FarmAction action, bool farmOpen, int seedStock, int fertilizerStock)
        {
            if (!farmOpen)
            {
                return FarmActionResult.FarmClosed;
            }

            if (action == FarmAction.None || action != ActionFor(plot.Stage))
            {
                return FarmActionResult.WrongStage;
            }

            switch (action)
            {
                case FarmAction.Sow:
                    return seedStock >= SeedsPerSow ? FarmActionResult.Ok : FarmActionResult.NoSeeds;
                case FarmAction.Fertilize:
                    return fertilizerStock >= FertilizerPerUse ? FarmActionResult.Ok : FarmActionResult.NoFertilizer;
                default:
                    return FarmActionResult.Ok;
            }
        }

        public static FarmActionResult Check(FarmPlotState plot, bool farmOpen, int seedStock, int fertilizerStock)
        {
            return CheckAction(plot, ActionFor(plot.Stage), farmOpen, seedStock, fertilizerStock);
        }

        public static FarmPlotState NextState(FarmPlotState current, FarmAction action)
        {
            if (action == FarmAction.None || action != ActionFor(current.Stage))
            {
                return current;
            }

            switch (action)
            {
                case FarmAction.Sow:
                    return new FarmPlotState(FarmPlotStage.Seeded, false);
                case FarmAction.Water:
                    return new FarmPlotState(FarmPlotStage.Watered, false);
                case FarmAction.Fertilize:
                    return new FarmPlotState(FarmPlotStage.Grown, true);
                case FarmAction.Harvest:
                    return FarmPlotState.Empty;
                default:
                    return current;
            }
        }

        public static FarmPlotState GrowOvernight(FarmPlotState current)
        {
            if (current.Stage == FarmPlotStage.Watered)
            {
                return new FarmPlotState(FarmPlotStage.Grown, current.Fertilized);
            }

            return current;
        }

        // ---- labels (field = แปลง, square = ช่อง) ----

        /// <summary>e.g. "Field 2/11".</summary>
        public static string FieldLabel(int fieldIndex)
        {
            return string.Format(CultureInfo.InvariantCulture, "Field {0}/{1}", Mathf.Clamp(FieldNumber(fieldIndex), 1, FieldCount), FieldCount);
        }

        /// <summary>e.g. "Field 2 — 16 squares".</summary>
        public static string FieldSquaresLabel(int fieldIndex)
        {
            return string.Format(CultureInfo.InvariantCulture, "Field {0}/{1} ({2} squares)",
                Mathf.Clamp(FieldNumber(fieldIndex), 1, FieldCount), FieldCount, SquareCountForField(fieldIndex));
        }

        /// <summary>e.g. "Field 1 · Square 5" (square is a 1-based number inside its field).</summary>
        public static string PlotLabel(int plotIndex)
        {
            int field = FieldIndexForSquare(plotIndex);
            if (field < 0)
            {
                return "Square " + (plotIndex + 1);
            }

            int local = LocalSquareIndex(plotIndex) + 1;
            return string.Format(CultureInfo.InvariantCulture, "Field {0} · Square {1}", FieldNumber(field), local);
        }

        /// <summary>Row label in the expansion shop: "Buy Field 2/11 (16 squares) - 120".</summary>
        public static string ExpansionRowLabel(int fieldIndex, int cost)
        {
            return string.Format(CultureInfo.InvariantCulture, "Buy {0} - {1}", FieldSquaresLabel(fieldIndex), cost);
        }

        /// <summary>Info line in the expansion shop: "Money: 140   |   Fields 1 / 11   |   Squares 24 / 184".</summary>
        public static string ExpansionInfoLine(int money, int unlockedFieldCount, int unlockedSquares, int totalSquares)
        {
            return string.Format(CultureInfo.InvariantCulture, "Money: {0}   |   Fields {1} / {2}   |   Squares {3} / {4}",
                money, Mathf.Clamp(unlockedFieldCount, 0, FieldCount), FieldCount, unlockedSquares, totalSquares);
        }

        /// <summary>Prompt for a square in a locked field: says locked + the next field price to buy (day only).</summary>
        public static FarmPrompt ResolveLockedPrompt(int plotIndex, int unlockedFieldCount, bool farmOpen)
        {
            if (plotIndex < 0)
            {
                return FarmPrompt.None;
            }

            int field = FieldIndexForSquare(plotIndex);
            if (field < 0)
            {
                return FarmPrompt.None;
            }

            string fieldLabel = FieldLabel(field);
            if (!farmOpen)
            {
                return new FarmPrompt(true, plotIndex, FarmAction.None, FarmActionResult.FarmClosed, fieldLabel + " locked - farm closed at night");
            }

            int unlocked = Mathf.Clamp(unlockedFieldCount, 0, FieldCount);
            if (unlocked >= FieldCount)
            {
                return new FarmPrompt(true, plotIndex, FarmAction.None, FarmActionResult.FarmClosed, fieldLabel + " locked");
            }

            int nextField = unlocked; // 0-based index of the next field to buy (1 = Field 2)
            int cost = FieldUnlockCost(nextField);
            string text = field == nextField
                ? string.Format(CultureInfo.InvariantCulture, "{0} locked — [E] Buy {1}: {2}", fieldLabel, FieldSquaresLabel(nextField), cost)
                : string.Format(CultureInfo.InvariantCulture, "{0} locked — next {1}: {2}", fieldLabel, FieldSquaresLabel(nextField), cost);
            return new FarmPrompt(true, plotIndex, FarmAction.None, FarmActionResult.PlotLocked, text);
        }

        public static FarmPrompt ResolvePrompt(FarmPlotState plot, int plotIndex, bool farmOpen, int seedStock, int fertilizerStock)
        {
            if (plotIndex < 0)
            {
                return FarmPrompt.None;
            }

            FarmAction action = ActionFor(plot.Stage);
            string label = PlotLabel(plotIndex);
            if (!farmOpen)
            {
                return new FarmPrompt(true, plotIndex, action, FarmActionResult.FarmClosed, ClosedPromptText);
            }

            FarmActionResult status = Check(plot, true, seedStock, fertilizerStock);
            switch (status)
            {
                case FarmActionResult.Ok:
                    switch (action)
                    {
                        case FarmAction.Sow:
                            return new FarmPrompt(true, plotIndex, action, status, label + ": [E] Sow seed");
                        case FarmAction.Water:
                            return new FarmPrompt(true, plotIndex, action, status, label + ": [E] Water");
                        case FarmAction.Fertilize:
                            return new FarmPrompt(true, plotIndex, action, status, label + ": [E] Fertilize (+50% yield, grows now)");
                        case FarmAction.Harvest:
                            return new FarmPrompt(true, plotIndex, action, status,
                                plot.Fertilized ? label + ": [E] Harvest (fertilized)" : label + ": [E] Harvest");
                    }

                    break;
                case FarmActionResult.NoSeeds:
                    return new FarmPrompt(true, plotIndex, action, status, label + ": Out of seeds");
                case FarmActionResult.NoFertilizer:
                    return new FarmPrompt(true, plotIndex, action, status, label + ": Watered - grows overnight");
                default:
                    return new FarmPrompt(true, plotIndex, action, status, label + ": -");
            }

            return new FarmPrompt(true, plotIndex, action, FarmActionResult.WrongStage, label + ": -");
        }
    }
}
