using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Central dungeon rules for Midnight Harvest (Plan 6): structure numbers, floor progression,
    /// relic economy, geometry helpers, HUD strings and interact prompts. Pure C# + Unity math so
    /// every value and string can be tested without networking. All balance values live here.
    /// </summary>
    public static class DungeonRules
    {
        public const int FloorCount = 5;
        public const int FinaleFloor = 5;
        public const int GridSize = 3;
        public const int MaxCells = GridSize * GridSize;
        public const float RoomSize = 12f;
        public const float RoomWallHeight = 4.2f;
        public const float OriginX = 300f;
        public const float FloorSpacing = 64f;
        public const float InteractionRange = EconomyRules.InteractRange;
        public const int RelicSpotCount = 3;
        public const int MonsterSpawnMarkerCount = 3;
        public const float RelicWeight = 1.5f;
        public const float SpawnYaw = 0f;

        public const string RoomsResourceFolder = "Dungeon/Rooms";
        public const string RelicPrefabName = "RelicPickup";
        public const string ExitPromptText = "Exit to home: [E] Extract";
        public const string ExitWrongFloorText = "Exit: Only on Floor 1";
        public const string NoDeeperFloorText = "Stairs: No deeper floor";
        public const string AlreadyOnFloorOneText = "Stairs: Already on Floor 1";
        public const string NoRelicsText = "Sell relics: None carried";
        public const string NotInDungeonVendorText = "Vendor: Dungeon only";
        public const string FinaleAltarText = "The royal altar is silent.";
        public const string AltarAwakenedText = "The royal altar hums, waiting for the royal blade.";
        public const string InDungeonStatusText = "In dungeon";
        public const string ExtractedStatusText = "Extracted";
        public const string DeadStatusText = "Dead";
        public const string BodyStatusText = "Down";
        public const string NotInDungeonStatusText = "Not in dungeon";
        public const float ReviveSpawnYaw = 0f;

        public static readonly Vector3 SpawnLocal = new Vector3(0f, 0.05f, -3f);
        public static readonly Vector3 StairsDownLocal = new Vector3(0f, 0.05f, 3f);
        public static readonly Vector3 StairsReturnLocal = new Vector3(0f, 0.05f, 1.5f);
        public static readonly Vector3 ReviveSpawnLocal = new Vector3(3.5f, 0.05f, 3.2f);

        // Owner feedback: dungeon money rewards were too low — relic sell values are doubled
        // (was 15 / 25 / 40 / 60 / 90).
        private static readonly int[] RelicValues = { 30, 50, 80, 120, 180 };
        private static readonly Vector3[] RelicSpots =
        {
            new Vector3(2.5f, 0.6f, 0f),
            new Vector3(-2.5f, 0.6f, 0f),
            new Vector3(0f, 0.6f, 2.5f),
        };

        public static int SeedForDay(int dayNumber)
        {
            long day = dayNumber < 1 ? 1L : dayNumber;
            return (int)(((day * 7919L) + 17L) & 0x7FFFFFFFL);
        }

        public static int RoomCountForFloor(int floor)
        {
            if (floor >= FinaleFloor)
            {
                return 1;
            }

            if (floor <= 1)
            {
                return 5;
            }

            return floor == 2 || floor == 3 ? 6 : 7;
        }

        public static int MonsterLevelForFloor(int floor)
        {
            return Mathf.Clamp(floor, 1, FloorCount) * 2;
        }

        public static ItemRarity RarityForFloor(int floor)
        {
            int clamped = Mathf.Clamp(floor, 1, FloorCount);
            if (clamped <= 2)
            {
                return ItemRarity.Common;
            }

            return clamped <= 4 ? ItemRarity.Legendary : ItemRarity.Mythic;
        }

        public static int RelicSellValue(int floor)
        {
            return RelicValues[Mathf.Clamp(floor, 1, FloorCount) - 1];
        }

        public static int RelicSpotsForKind(DungeonRoomKind kind)
        {
            if (kind == DungeonRoomKind.Treasure)
            {
                return 3;
            }

            return kind == DungeonRoomKind.Combat ? 1 : 0;
        }

        public static Vector3 RelicSpotLocal(int slot)
        {
            return RelicSpots[Mathf.Clamp(slot, 0, RelicSpotCount - 1)];
        }

        public static string PrefabNameFor(DungeonRoomKind kind)
        {
            switch (kind)
            {
                case DungeonRoomKind.Entrance:
                    return "Room_Entrance";
                case DungeonRoomKind.Start:
                    return "Room_Start";
                case DungeonRoomKind.Combat:
                    return "Room_Combat";
                case DungeonRoomKind.Treasure:
                    return "Room_Treasure";
                case DungeonRoomKind.Stairs:
                    return "Room_Stairs";
                case DungeonRoomKind.Finale:
                    return "Room_Finale";
                default:
                    return "Room_Combat";
            }
        }

        public static float FloorOriginX(int floor)
        {
            return OriginX + (Mathf.Clamp(floor, 1, FloorCount) - 1) * FloorSpacing;
        }

        public static Vector3 CellCenter(int floor, int cellX, int cellY)
        {
            return new Vector3(FloorOriginX(floor) + cellX * RoomSize, 0f, cellY * RoomSize);
        }

        public static Vector3 StartSpawnPosition(DungeonFloorLayout layout)
        {
            DungeonCell cell = layout.GetCell(layout.StartCellIndex);
            return CellCenter(layout.Floor, cell.X, cell.Y) + SpawnLocal;
        }

        public static Vector3 StairsDownPosition(DungeonFloorLayout layout)
        {
            if (!layout.HasStairs)
            {
                return StartSpawnPosition(layout);
            }

            DungeonCell cell = layout.GetCell(layout.StairsCellIndex);
            return CellCenter(layout.Floor, cell.X, cell.Y) + StairsDownLocal;
        }

        public static Vector3 StairsReturnPosition(DungeonFloorLayout layout)
        {
            if (!layout.HasStairs)
            {
                return StartSpawnPosition(layout);
            }

            DungeonCell cell = layout.GetCell(layout.StairsCellIndex);
            return CellCenter(layout.Floor, cell.X, cell.Y) + StairsReturnLocal;
        }

        public static Vector3 RelicWorldPosition(DungeonFloorLayout layout, int cellIndex, int slot)
        {
            DungeonCell cell = layout.GetCell(cellIndex);
            return CellCenter(layout.Floor, cell.X, cell.Y) + RelicSpotLocal(slot);
        }

        public static Vector3 HomeSpawnPosition(int participantIndex)
        {
            return PlayerSlots.SpawnPosition(participantIndex);
        }

        public static Vector3 ReviveSpawnPosition(DungeonFloorLayout layout)
        {
            DungeonCell cell = layout.GetCell(layout.StartCellIndex);
            return CellCenter(layout.Floor, cell.X, cell.Y) + ReviveSpawnLocal;
        }

        public static float HomeSpawnYaw(int participantIndex)
        {
            return PlayerSlots.SpawnRotation(participantIndex).eulerAngles.y;
        }

        public static bool IsOut(DungeonPlayerStatus status)
        {
            return status == DungeonPlayerStatus.Extracted || status == DungeonPlayerStatus.Dead;
        }

        public static bool AllPlayersOut(IReadOnlyList<DungeonPlayerEntry> players)
        {
            if (players == null || players.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < players.Count; i++)
            {
                if (!IsOut(players[i].Status))
                {
                    return false;
                }
            }

            return true;
        }

        public static DungeonPrompt ResolveExitPrompt(bool inDungeon, int floor)
        {
            if (!inDungeon)
            {
                return DungeonPrompt.None;
            }

            if (floor != 1)
            {
                return new DungeonPrompt(true, DungeonPromptKind.Exit, DungeonActionResult.NotOnFloor, ExitWrongFloorText);
            }

            return new DungeonPrompt(true, DungeonPromptKind.Exit, DungeonActionResult.Ok, ExitPromptText);
        }

        public static DungeonPrompt ResolveExitPrompt(bool inDungeon, int floor, bool carryingBody, int carriedPlayerNumber)
        {
            if (inDungeon && carryingBody && floor == 1 && carriedPlayerNumber > 0)
            {
                return new DungeonPrompt(
                    true,
                    DungeonPromptKind.Revive,
                    DungeonActionResult.Ok,
                    string.Format(CultureInfo.InvariantCulture, "Revive Player {0} at the shrine: [E]", carriedPlayerNumber));
            }

            return ResolveExitPrompt(inDungeon, floor);
        }

        public static DungeonPrompt ResolveStairsPrompt(DungeonStairsDirection direction, bool inDungeon, int floor)
        {
            if (!inDungeon)
            {
                return DungeonPrompt.None;
            }

            if (direction == DungeonStairsDirection.Up)
            {
                if (floor <= 1)
                {
                    return new DungeonPrompt(true, DungeonPromptKind.Stairs, DungeonActionResult.AtTop, AlreadyOnFloorOneText);
                }

                return new DungeonPrompt(
                    true,
                    DungeonPromptKind.Stairs,
                    DungeonActionResult.Ok,
                    string.Format(CultureInfo.InvariantCulture, "Ascend to Floor {0}: [E]", floor - 1));
            }

            if (floor >= FinaleFloor)
            {
                return new DungeonPrompt(true, DungeonPromptKind.Stairs, DungeonActionResult.AtBottom, NoDeeperFloorText);
            }

            return new DungeonPrompt(
                true,
                DungeonPromptKind.Stairs,
                DungeonActionResult.Ok,
                string.Format(CultureInfo.InvariantCulture, "Descend to Floor {0}: [E]", floor + 1));
        }

        public static DungeonPrompt ResolveRelicPrompt(int relicFloor, bool taken, bool inDungeon, int playerFloor, float weight, float capacity)
        {
            if (taken || !inDungeon || playerFloor != relicFloor)
            {
                return DungeonPrompt.None;
            }

            float nextWeight = weight + RelicWeight;
            if (nextWeight > capacity + ItemRules.WeightEpsilon)
            {
                return new DungeonPrompt(
                    true,
                    DungeonPromptKind.Relic,
                    DungeonActionResult.TooHeavy,
                    string.Format(CultureInfo.InvariantCulture, "Relic: Too heavy (carry {0:0.0}/{1:0.0})", nextWeight, capacity));
            }

            return new DungeonPrompt(
                true,
                DungeonPromptKind.Relic,
                DungeonActionResult.Ok,
                string.Format(CultureInfo.InvariantCulture, "Take relic (+{0} special, {1:0.0} kg): [E]", RelicSellValue(relicFloor), RelicWeight));
        }

        public static DungeonPrompt ResolveVendorSellPrompt(bool inDungeon, int relicCount, int relicValue)
        {
            if (!inDungeon)
            {
                return DungeonPrompt.None;
            }

            if (relicCount <= 0)
            {
                return new DungeonPrompt(true, DungeonPromptKind.VendorSell, DungeonActionResult.NoRelics, NoRelicsText);
            }

            return new DungeonPrompt(
                true,
                DungeonPromptKind.VendorSell,
                DungeonActionResult.Ok,
                string.Format(CultureInfo.InvariantCulture, "Sell {0} relic(s): [E] +{1} special", relicCount, Mathf.Max(0, relicValue)));
        }

        public static DungeonPrompt ResolveVendorShopPrompt(
            DungeonVendorKind kind,
            ShopOfferKind offerKind,
            string itemId,
            ItemDefinition item,
            int specialMoney,
            bool inDungeon,
            bool gameOver,
            float currentWeight,
            float capacity,
            bool alreadyOwned,
            int bagLevel,
            int maxBagLevel = ItemRules.MaxBagLevel)
        {
            if (kind != DungeonVendorKind.Shop)
            {
                return DungeonPrompt.None;
            }

            if (offerKind != ShopOfferKind.Gear && offerKind != ShopOfferKind.ManaPotion && offerKind != ShopOfferKind.BagUpgrade)
            {
                return DungeonPrompt.None;
            }

            if (offerKind == ShopOfferKind.Gear && item == null)
            {
                return DungeonPrompt.None;
            }

            if (!inDungeon)
            {
                return new DungeonPrompt(true, DungeonPromptKind.VendorShop, DungeonActionResult.NotInDungeon, NotInDungeonVendorText);
            }

            if (gameOver)
            {
                return new DungeonPrompt(true, DungeonPromptKind.VendorShop, DungeonActionResult.GameOver, ItemRules.GameOverShopText);
            }

            switch (offerKind)
            {
                case ShopOfferKind.Gear:
                    if (alreadyOwned)
                    {
                        return new DungeonPrompt(
                            true,
                            DungeonPromptKind.VendorShop,
                            DungeonActionResult.AlreadyOwned,
                            string.Format(CultureInfo.InvariantCulture, "{0}: Already owned", item.DisplayName));
                    }

                    if (specialMoney < item.Price)
                    {
                        return new DungeonPrompt(
                            true,
                            DungeonPromptKind.VendorShop,
                            DungeonActionResult.InsufficientFunds,
                            string.Format(CultureInfo.InvariantCulture, "{0}: Not enough special money (need {1})", item.DisplayName, item.Price));
                    }

                    if (currentWeight + item.Weight > capacity + ItemRules.WeightEpsilon)
                    {
                        return new DungeonPrompt(
                            true,
                            DungeonPromptKind.VendorShop,
                            DungeonActionResult.Overweight,
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "{0}: Too heavy ({1:0.0} kg, carry {2:0.0}/{3:0.0})",
                                item.DisplayName,
                                item.Weight,
                                currentWeight + item.Weight,
                                capacity));
                    }

                    return new DungeonPrompt(
                        true,
                        DungeonPromptKind.VendorShop,
                        DungeonActionResult.Ok,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "{0} ({1}): [E] Buy ({2} special) {3:0.0} kg",
                            item.DisplayName,
                            item.Rarity,
                            item.Price,
                            item.Weight));

                case ShopOfferKind.ManaPotion:
                    if (specialMoney < ItemRules.ManaPotionPrice)
                    {
                        return new DungeonPrompt(
                            true,
                            DungeonPromptKind.VendorShop,
                            DungeonActionResult.InsufficientFunds,
                            string.Format(CultureInfo.InvariantCulture, "Mana potion: Not enough special money (need {0})", ItemRules.ManaPotionPrice));
                    }

                    if (currentWeight + ItemRules.ManaPotionWeight > capacity + ItemRules.WeightEpsilon)
                    {
                        return new DungeonPrompt(
                            true,
                            DungeonPromptKind.VendorShop,
                            DungeonActionResult.Overweight,
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "Mana potion: Too heavy (carry {0:0.0}/{1:0.0})",
                                currentWeight + ItemRules.ManaPotionWeight,
                                capacity));
                    }

                    return new DungeonPrompt(
                        true,
                        DungeonPromptKind.VendorShop,
                        DungeonActionResult.Ok,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Mana potion: [E] Buy ({0} special) {1:0.0} kg (+{2:0} mana)",
                            ItemRules.ManaPotionPrice,
                            ItemRules.ManaPotionWeight,
                            ItemRules.ManaPotionRestore));

                case ShopOfferKind.BagUpgrade:
                    if (bagLevel >= maxBagLevel)
                    {
                        return new DungeonPrompt(true, DungeonPromptKind.VendorShop, DungeonActionResult.MaxBagLevel, "Bag: Max level");
                    }

                    if (specialMoney < ItemRules.BagUpgradePrice)
                    {
                        return new DungeonPrompt(
                            true,
                            DungeonPromptKind.VendorShop,
                            DungeonActionResult.InsufficientFunds,
                            string.Format(CultureInfo.InvariantCulture, "Bag upgrade: Not enough special money (need {0})", ItemRules.BagUpgradePrice));
                    }

                    return new DungeonPrompt(
                        true,
                        DungeonPromptKind.VendorShop,
                        DungeonActionResult.Ok,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Bag upgrade Lv {0} -> {1}: [E] Buy ({2} special) (+{3:0.0} kg)",
                            bagLevel,
                            bagLevel + 1,
                            ItemRules.BagUpgradePrice,
                            ItemRules.BagUpgradeCapacity));
            }

            return DungeonPrompt.None;
        }

        public static DungeonPrompt ResolveFinaleAltarPrompt(bool inDungeon, int floor)
        {
            return ResolveFinaleAltarPrompt(inDungeon, floor, false);
        }

        public static DungeonPrompt ResolveFinaleAltarPrompt(bool inDungeon, int floor, bool bossDefeated)
        {
            if (!inDungeon || floor != FinaleFloor)
            {
                return DungeonPrompt.None;
            }

            return new DungeonPrompt(
                true,
                DungeonPromptKind.FinaleAltar,
                DungeonActionResult.NotActive,
                bossDefeated ? AltarAwakenedText : FinaleAltarText);
        }

        // Plan 8: the royal-blade ending. Actionable only on floor 5, in dungeon, after the boss
        // fell and before the ending has been claimed this run.
        public static DungeonPrompt ResolveFinaleAltarPrompt(bool inDungeon, int floor, bool bossDefeated, GameEnding ending)
        {
            if (!inDungeon || floor != FinaleFloor)
            {
                return DungeonPrompt.None;
            }

            if (ending != GameEnding.None)
            {
                return new DungeonPrompt(
                    true,
                    DungeonPromptKind.FinaleAltar,
                    DungeonActionResult.NotActive,
                    EndingRules.EndingClaimedAltarText);
            }

            if (!bossDefeated)
            {
                return new DungeonPrompt(
                    true,
                    DungeonPromptKind.FinaleAltar,
                    DungeonActionResult.NotActive,
                    FinaleAltarText);
            }

            return new DungeonPrompt(
                true,
                DungeonPromptKind.FinaleAltar,
                DungeonActionResult.Ok,
                EndingRules.RoyalBladePromptText);
        }

        public static string FormatFloorLine(DungeonPlayerStatus status, int floor)
        {
            if (status != DungeonPlayerStatus.InDungeon)
            {
                return "Floor: -";
            }

            return string.Format(CultureInfo.InvariantCulture, "Floor: {0}/{1}", Mathf.Clamp(floor, 1, FloorCount), FloorCount);
        }

        public static string FormatStatusLine(DungeonPlayerStatus status)
        {
            switch (status)
            {
                case DungeonPlayerStatus.InDungeon:
                    return InDungeonStatusText;
                case DungeonPlayerStatus.Extracted:
                    return ExtractedStatusText;
                case DungeonPlayerStatus.Dead:
                    return DeadStatusText;
                case DungeonPlayerStatus.Body:
                    return BodyStatusText;
                default:
                    return NotInDungeonStatusText;
            }
        }
    }
}
