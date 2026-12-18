using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class DungeonRulesTests
    {
        [Test]
        public void SeedForDay_IsStableAndPositive()
        {
            Assert.AreEqual(7936, DungeonRules.SeedForDay(1));
            Assert.AreEqual(15855, DungeonRules.SeedForDay(2));
            Assert.AreEqual(DungeonRules.SeedForDay(1), DungeonRules.SeedForDay(0));
            Assert.AreEqual(DungeonRules.SeedForDay(1), DungeonRules.SeedForDay(-7));
            int big = DungeonRules.SeedForDay(int.MaxValue);
            Assert.Greater(big, 0);
            Assert.AreEqual(big, DungeonRules.SeedForDay(int.MaxValue));
        }

        [Test]
        public void Progression_MonsterLevel_Rarity_RelicValue_AndRoomCounts_ScaleWithDepth()
        {
            Assert.AreEqual(2, DungeonRules.MonsterLevelForFloor(1));
            Assert.AreEqual(4, DungeonRules.MonsterLevelForFloor(2));
            Assert.AreEqual(6, DungeonRules.MonsterLevelForFloor(3));
            Assert.AreEqual(8, DungeonRules.MonsterLevelForFloor(4));
            Assert.AreEqual(10, DungeonRules.MonsterLevelForFloor(5));
            Assert.AreEqual(2, DungeonRules.MonsterLevelForFloor(0));
            Assert.AreEqual(10, DungeonRules.MonsterLevelForFloor(99));

            Assert.AreEqual(ItemRarity.Common, DungeonRules.RarityForFloor(1));
            Assert.AreEqual(ItemRarity.Common, DungeonRules.RarityForFloor(2));
            Assert.AreEqual(ItemRarity.Legendary, DungeonRules.RarityForFloor(3));
            Assert.AreEqual(ItemRarity.Legendary, DungeonRules.RarityForFloor(4));
            Assert.AreEqual(ItemRarity.Mythic, DungeonRules.RarityForFloor(5));
            Assert.AreEqual(ItemRarity.Common, DungeonRules.RarityForFloor(0));
            Assert.AreEqual(ItemRarity.Mythic, DungeonRules.RarityForFloor(99));

            int[] values = { 30, 50, 80, 120, 180 }; // owner feedback: relic sell values doubled
            for (int floor = 1; floor <= 5; floor++)
            {
                Assert.AreEqual(values[floor - 1], DungeonRules.RelicSellValue(floor));
            }
            Assert.AreEqual(30, DungeonRules.RelicSellValue(0));
            Assert.AreEqual(180, DungeonRules.RelicSellValue(99));
            Assert.AreEqual(1.5f, DungeonRules.RelicWeight, 0.0001f);

            Assert.AreEqual(3, DungeonRules.RelicSpotsForKind(DungeonRoomKind.Treasure));
            Assert.AreEqual(1, DungeonRules.RelicSpotsForKind(DungeonRoomKind.Combat));
            Assert.AreEqual(0, DungeonRules.RelicSpotsForKind(DungeonRoomKind.Entrance));
            Assert.AreEqual(0, DungeonRules.RelicSpotsForKind(DungeonRoomKind.Start));
            Assert.AreEqual(0, DungeonRules.RelicSpotsForKind(DungeonRoomKind.Stairs));
            Assert.AreEqual(0, DungeonRules.RelicSpotsForKind(DungeonRoomKind.Finale));

            Assert.AreEqual(5, DungeonRules.RoomCountForFloor(1));
            Assert.AreEqual(6, DungeonRules.RoomCountForFloor(2));
            Assert.AreEqual(6, DungeonRules.RoomCountForFloor(3));
            Assert.AreEqual(7, DungeonRules.RoomCountForFloor(4));
            Assert.AreEqual(1, DungeonRules.RoomCountForFloor(5));
            Assert.AreEqual(5, DungeonRules.RoomCountForFloor(0));
            Assert.AreEqual(1, DungeonRules.RoomCountForFloor(99));
        }

        [Test]
        public void Geometry_PositionsAndPrefabNames_MatchPinnedValues()
        {
            Assert.AreEqual(300f, DungeonRules.FloorOriginX(1), 0.0001f);
            Assert.AreEqual(364f, DungeonRules.FloorOriginX(2), 0.0001f);
            Assert.AreEqual(556f, DungeonRules.FloorOriginX(5), 0.0001f);
            Assert.AreEqual(300f, DungeonRules.FloorOriginX(0), 0.0001f);
            Assert.AreEqual(556f, DungeonRules.FloorOriginX(99), 0.0001f);
            Assert.AreEqual(new Vector3(376f, 0f, 24f), DungeonRules.CellCenter(2, 1, 2));

            Assert.AreEqual("Room_Entrance", DungeonRules.PrefabNameFor(DungeonRoomKind.Entrance));
            Assert.AreEqual("Room_Start", DungeonRules.PrefabNameFor(DungeonRoomKind.Start));
            Assert.AreEqual("Room_Combat", DungeonRules.PrefabNameFor(DungeonRoomKind.Combat));
            Assert.AreEqual("Room_Treasure", DungeonRules.PrefabNameFor(DungeonRoomKind.Treasure));
            Assert.AreEqual("Room_Stairs", DungeonRules.PrefabNameFor(DungeonRoomKind.Stairs));
            Assert.AreEqual("Room_Finale", DungeonRules.PrefabNameFor(DungeonRoomKind.Finale));
            Assert.AreEqual("Dungeon/Rooms", DungeonRules.RoomsResourceFolder);
            Assert.AreEqual("RelicPickup", DungeonRules.RelicPrefabName);
            Assert.AreEqual(4f, DungeonRules.InteractionRange, 0.0001f);

            Assert.AreEqual(new Vector3(2.5f, 0.6f, 0f), DungeonRules.RelicSpotLocal(0));
            Assert.AreEqual(new Vector3(-2.5f, 0.6f, 0f), DungeonRules.RelicSpotLocal(1));
            Assert.AreEqual(new Vector3(0f, 0.6f, 2.5f), DungeonRules.RelicSpotLocal(2));
            Assert.AreEqual(DungeonRules.RelicSpotLocal(0), DungeonRules.RelicSpotLocal(-3));
            Assert.AreEqual(DungeonRules.RelicSpotLocal(2), DungeonRules.RelicSpotLocal(99));

            DungeonFloorLayout floor1 = DungeonGenerator.GenerateFloor(7, 1);
            DungeonCell start = floor1.GetCell(floor1.StartCellIndex);
            Vector3 startCenter = DungeonRules.CellCenter(1, start.X, start.Y);
            Assert.AreEqual(startCenter + DungeonRules.SpawnLocal, DungeonRules.StartSpawnPosition(floor1));

            DungeonFloorLayout floor2 = DungeonGenerator.GenerateFloor(7, 2);
            DungeonCell stairs = floor2.GetCell(floor2.StairsCellIndex);
            Vector3 stairsCenter = DungeonRules.CellCenter(2, stairs.X, stairs.Y);
            Assert.AreEqual(stairsCenter + DungeonRules.StairsDownLocal, DungeonRules.StairsDownPosition(floor2));
            Assert.AreEqual(stairsCenter + DungeonRules.StairsReturnLocal, DungeonRules.StairsReturnPosition(floor2));
            DungeonFloorLayout finaleFloor = DungeonGenerator.GenerateFloor(7, 5);
            Assert.AreEqual(DungeonRules.StartSpawnPosition(finaleFloor), DungeonRules.StairsDownPosition(finaleFloor));
            Assert.AreEqual(DungeonRules.StartSpawnPosition(finaleFloor), DungeonRules.StairsReturnPosition(finaleFloor));

            DungeonCell relicCell = floor1.GetCell(2);
            Vector3 relicExpected = DungeonRules.CellCenter(1, relicCell.X, relicCell.Y) + DungeonRules.RelicSpotLocal(1);
            Assert.AreEqual(relicExpected, DungeonRules.RelicWorldPosition(floor1, 2, 1));

            Assert.AreEqual(PlayerSlots.SpawnPosition(0), DungeonRules.HomeSpawnPosition(0));
            Assert.AreEqual(PlayerSlots.SpawnPosition(2), DungeonRules.HomeSpawnPosition(2));
            Assert.AreEqual(PlayerSlots.SpawnRotation(1).eulerAngles.y, DungeonRules.HomeSpawnYaw(1), 0.0001f);
        }

        [Test]
        public void AllPlayersOut_AndStatusRules()
        {
            Assert.IsFalse(DungeonRules.IsOut(DungeonPlayerStatus.None));
            Assert.IsFalse(DungeonRules.IsOut(DungeonPlayerStatus.InDungeon));
            Assert.IsTrue(DungeonRules.IsOut(DungeonPlayerStatus.Extracted));
            Assert.IsTrue(DungeonRules.IsOut(DungeonPlayerStatus.Dead));

            Assert.IsFalse(DungeonRules.AllPlayersOut(null));
            Assert.IsFalse(DungeonRules.AllPlayersOut(new DungeonPlayerEntry[0]));
            Assert.IsFalse(DungeonRules.AllPlayersOut(new[]
            {
                new DungeonPlayerEntry(0, 1, DungeonPlayerStatus.InDungeon),
                new DungeonPlayerEntry(1, 1, DungeonPlayerStatus.Extracted),
            }));
            Assert.IsTrue(DungeonRules.AllPlayersOut(new[]
            {
                new DungeonPlayerEntry(0, 1, DungeonPlayerStatus.Extracted),
                new DungeonPlayerEntry(1, 3, DungeonPlayerStatus.Dead),
            }));
            Assert.IsTrue(DungeonRules.AllPlayersOut(new[] { new DungeonPlayerEntry(0, 2, DungeonPlayerStatus.Dead) }));
            Assert.IsFalse(DungeonRules.AllPlayersOut(new[] { new DungeonPlayerEntry(0, 1, DungeonPlayerStatus.None) }));
        }

        [Test]
        public void ResolveExitAndStairsPrompts_MatchPinnedTexts()
        {
            Assert.IsFalse(DungeonRules.ResolveExitPrompt(false, 1).HasTarget);
            DungeonPrompt exit = DungeonRules.ResolveExitPrompt(true, 1);
            Assert.IsTrue(exit.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Exit, exit.Kind);
            Assert.AreEqual("Exit to home: [E] Extract", exit.Text);
            DungeonPrompt wrongFloor = DungeonRules.ResolveExitPrompt(true, 2);
            Assert.AreEqual(DungeonActionResult.NotOnFloor, wrongFloor.Status);
            Assert.AreEqual("Exit: Only on Floor 1", wrongFloor.Text);
            Assert.IsFalse(wrongFloor.IsActionable);

            Assert.IsFalse(DungeonRules.ResolveStairsPrompt(DungeonStairsDirection.Down, false, 1).HasTarget);
            DungeonPrompt down1 = DungeonRules.ResolveStairsPrompt(DungeonStairsDirection.Down, true, 1);
            Assert.AreEqual(DungeonPromptKind.Stairs, down1.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, down1.Status);
            Assert.AreEqual("Descend to Floor 2: [E]", down1.Text);
            Assert.AreEqual("Descend to Floor 5: [E]", DungeonRules.ResolveStairsPrompt(DungeonStairsDirection.Down, true, 4).Text);
            DungeonPrompt bottom = DungeonRules.ResolveStairsPrompt(DungeonStairsDirection.Down, true, 5);
            Assert.AreEqual(DungeonActionResult.AtBottom, bottom.Status);
            Assert.AreEqual("Stairs: No deeper floor", bottom.Text);
            Assert.IsFalse(bottom.IsActionable);

            DungeonPrompt top = DungeonRules.ResolveStairsPrompt(DungeonStairsDirection.Up, true, 1);
            Assert.AreEqual(DungeonActionResult.AtTop, top.Status);
            Assert.AreEqual("Stairs: Already on Floor 1", top.Text);
            Assert.IsFalse(top.IsActionable);
            DungeonPrompt up3 = DungeonRules.ResolveStairsPrompt(DungeonStairsDirection.Up, true, 3);
            Assert.AreEqual(DungeonActionResult.Ok, up3.Status);
            Assert.AreEqual("Ascend to Floor 2: [E]", up3.Text);
        }

        [Test]
        public void ResolveRelicPrompt_ChecksTakenFloorAndWeight()
        {
            Assert.IsFalse(DungeonRules.ResolveRelicPrompt(1, true, true, 1, 0f, 10f).HasTarget);
            Assert.IsFalse(DungeonRules.ResolveRelicPrompt(1, false, false, 1, 0f, 10f).HasTarget);
            Assert.IsFalse(DungeonRules.ResolveRelicPrompt(1, false, true, 2, 0f, 10f).HasTarget);

            DungeonPrompt ok = DungeonRules.ResolveRelicPrompt(1, false, true, 1, 0f, 10f);
            Assert.IsTrue(ok.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Relic, ok.Kind);
            Assert.AreEqual("Take relic (+30 special, 1.5 kg): [E]", ok.Text);
            Assert.AreEqual("Take relic (+120 special, 1.5 kg): [E]", DungeonRules.ResolveRelicPrompt(4, false, true, 4, 0f, 10f).Text);

            DungeonPrompt boundary = DungeonRules.ResolveRelicPrompt(2, false, true, 2, 8.5f, 10f);
            Assert.IsTrue(boundary.IsActionable, "8.5 + 1.5 = 10.0 fits capacity 10 (+epsilon).");
            DungeonPrompt heavy = DungeonRules.ResolveRelicPrompt(2, false, true, 2, 8.6f, 10f);
            Assert.AreEqual(DungeonActionResult.TooHeavy, heavy.Status);
            Assert.AreEqual("Relic: Too heavy (carry 10.1/10.0)", heavy.Text); // 8.6 + 1.5 = 10.1
            Assert.IsFalse(heavy.IsActionable);
            DungeonPrompt heavy2 = DungeonRules.ResolveRelicPrompt(1, false, true, 1, 9.5f, 10f);
            Assert.AreEqual("Relic: Too heavy (carry 11.0/10.0)", heavy2.Text);
        }

        [Test]
        public void ResolveVendorSellPrompt_And_FinaleAltar()
        {
            Assert.IsFalse(DungeonRules.ResolveVendorSellPrompt(false, 2, 30).HasTarget);
            DungeonPrompt none = DungeonRules.ResolveVendorSellPrompt(true, 0, 0);
            Assert.AreEqual(DungeonActionResult.NoRelics, none.Status);
            Assert.AreEqual("Sell relics: None carried", none.Text);
            Assert.IsFalse(none.IsActionable);
            DungeonPrompt sell = DungeonRules.ResolveVendorSellPrompt(true, 2, 30);
            Assert.IsTrue(sell.IsActionable);
            Assert.AreEqual(DungeonPromptKind.VendorSell, sell.Kind);
            Assert.AreEqual("Sell 2 relic(s): [E] +30 special", sell.Text);
            Assert.AreEqual("Sell 1 relic(s): [E] +15 special", DungeonRules.ResolveVendorSellPrompt(true, 1, 15).Text);

            Assert.IsFalse(DungeonRules.ResolveFinaleAltarPrompt(false, 5).HasTarget);
            Assert.IsFalse(DungeonRules.ResolveFinaleAltarPrompt(true, 4).HasTarget);
            DungeonPrompt altar = DungeonRules.ResolveFinaleAltarPrompt(true, 5);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, altar.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, altar.Status);
            Assert.AreEqual("The royal altar is silent.", altar.Text);
            Assert.IsFalse(altar.IsActionable);
        }

        [Test]
        public void ResolveVendorShopPrompt_SpecialMoneyRules()
        {
            ItemDefinition staff = ItemDatabase.Find("storm_staff");
            ItemDefinition ring = ItemDatabase.Find("mana_root_ring");
            Assert.IsNotNull(staff);
            Assert.IsNotNull(ring);

            Assert.IsFalse(DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.None, ShopOfferKind.Gear, "storm_staff", staff, 50, true, false, 0f, 10f, false, 0).HasTarget);
            Assert.IsFalse(DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.None, "", null, 50, true, false, 0f, 10f, false, 0).HasTarget);
            Assert.IsFalse(DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.Gear, "missing", null, 50, true, false, 0f, 10f, false, 0).HasTarget);

            DungeonPrompt closed = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.Gear, "storm_staff", staff, 50, false, false, 0f, 10f, false, 0);
            Assert.AreEqual(DungeonActionResult.NotInDungeon, closed.Status);
            Assert.AreEqual("Vendor: Dungeon only", closed.Text);

            DungeonPrompt gameOver = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.ManaPotion, "", null, 50, true, true, 0f, 10f, false, 0);
            Assert.AreEqual(DungeonActionResult.GameOver, gameOver.Status);
            Assert.AreEqual("Shop closed - game over", gameOver.Text);

            DungeonPrompt gearOk = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.Gear, "storm_staff", staff, 50, true, false, 0f, 10f, false, 0);
            Assert.IsTrue(gearOk.IsActionable);
            Assert.AreEqual(DungeonPromptKind.VendorShop, gearOk.Kind);
            Assert.AreEqual("Storm Staff (Legendary): [E] Buy (30 special) 8.0 kg", gearOk.Text);
            Assert.AreEqual("Mana Root Ring (Mythic): [E] Buy (45 special) 1.5 kg",
                DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.Gear, "mana_root_ring", ring, 45, true, false, 0f, 10f, false, 0).Text);

            DungeonPrompt owned = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.Gear, "storm_staff", staff, 50, true, false, 0f, 10f, true, 0);
            Assert.AreEqual(DungeonActionResult.AlreadyOwned, owned.Status);
            Assert.AreEqual("Storm Staff: Already owned", owned.Text);

            DungeonPrompt poor = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.Gear, "storm_staff", staff, 20, true, false, 0f, 10f, false, 0);
            Assert.AreEqual(DungeonActionResult.InsufficientFunds, poor.Status);
            Assert.AreEqual("Storm Staff: Not enough special money (need 30)", poor.Text);
            DungeonPrompt poorHeavy = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.Gear, "storm_staff", staff, 20, true, false, 8f, 10f, false, 0);
            Assert.AreEqual(DungeonActionResult.InsufficientFunds, poorHeavy.Status, "Funds are checked before carry weight.");

            DungeonPrompt heavy = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.Gear, "storm_staff", staff, 50, true, false, 8f, 10f, false, 0);
            Assert.AreEqual(DungeonActionResult.Overweight, heavy.Status);
            Assert.AreEqual("Storm Staff: Too heavy (8.0 kg, carry 16.0/10.0)", heavy.Text);

            DungeonPrompt potionOk = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.ManaPotion, "", null, 10, true, false, 0f, 10f, false, 0);
            Assert.IsTrue(potionOk.IsActionable);
            Assert.AreEqual("Mana potion: [E] Buy (10 special) 0.5 kg (+40 mana)", potionOk.Text);
            DungeonPrompt potionPoor = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.ManaPotion, "", null, 9, true, false, 0f, 10f, false, 0);
            Assert.AreEqual(DungeonActionResult.InsufficientFunds, potionPoor.Status);
            Assert.AreEqual("Mana potion: Not enough special money (need 10)", potionPoor.Text);
            DungeonPrompt potionHeavy = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.ManaPotion, "", null, 10, true, false, 10f, 10f, false, 0);
            Assert.AreEqual(DungeonActionResult.Overweight, potionHeavy.Status);
            Assert.AreEqual("Mana potion: Too heavy (carry 10.5/10.0)", potionHeavy.Text);

            DungeonPrompt bagOk = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.BagUpgrade, "", null, 25, true, false, 0f, 15f, false, 1);
            Assert.IsTrue(bagOk.IsActionable);
            Assert.AreEqual("Bag upgrade Lv 1 -> 2: [E] Buy (25 special) (+5.0 kg)", bagOk.Text);
            DungeonPrompt bagPoor = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.BagUpgrade, "", null, 24, true, false, 0f, 10f, false, 0);
            Assert.AreEqual(DungeonActionResult.InsufficientFunds, bagPoor.Status);
            Assert.AreEqual("Bag upgrade: Not enough special money (need 25)", bagPoor.Text);
            DungeonPrompt bagMax = DungeonRules.ResolveVendorShopPrompt(DungeonVendorKind.Shop, ShopOfferKind.BagUpgrade, "", null, 100, true, false, 0f, 25f, false, 3);
            Assert.AreEqual(DungeonActionResult.MaxBagLevel, bagMax.Status);
            Assert.AreEqual("Bag: Max level", bagMax.Text);
        }

        [Test]
        public void FormatHudLines_MatchPinnedTexts()
        {
            Assert.AreEqual("Floor: 1/5", DungeonRules.FormatFloorLine(DungeonPlayerStatus.InDungeon, 1));
            Assert.AreEqual("Floor: 5/5", DungeonRules.FormatFloorLine(DungeonPlayerStatus.InDungeon, 5));
            Assert.AreEqual("Floor: -", DungeonRules.FormatFloorLine(DungeonPlayerStatus.Extracted, 1));
            Assert.AreEqual("Floor: -", DungeonRules.FormatFloorLine(DungeonPlayerStatus.Dead, 3));
            Assert.AreEqual("Floor: -", DungeonRules.FormatFloorLine(DungeonPlayerStatus.None, 0));

            Assert.AreEqual("In dungeon", DungeonRules.FormatStatusLine(DungeonPlayerStatus.InDungeon));
            Assert.AreEqual("Extracted", DungeonRules.FormatStatusLine(DungeonPlayerStatus.Extracted));
            Assert.AreEqual("Dead", DungeonRules.FormatStatusLine(DungeonPlayerStatus.Dead));
            Assert.AreEqual("Not in dungeon", DungeonRules.FormatStatusLine(DungeonPlayerStatus.None));
        }
    }
}

