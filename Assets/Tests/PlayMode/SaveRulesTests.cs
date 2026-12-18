using System.Collections.Generic;
using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class SaveRulesTests
    {
        private static SaveFileDto SampleSave()
        {
            return new SaveFileDto
            {
                Version = SaveRules.CurrentVersion,
                SavedAtUtc = "2026-12-16T00:00:00Z",
                DayNumber = 4,
                RoundNumber = 2,
                Economy = new SaveEconomyDto { Money = 120, Debt = 15, SpecialMoney = 35, Round = 2, DueDay = 6, RoundPaid = true, OverdueRounds = 1 },
                Farm = new SaveFarmDto
                {
                    SeedStock = 3, FertilizerStock = 1, RiceStock = 2, UnlockedFieldCount = 3, UnlockedPlotCount = 56,
                    Plots = new[] { new SavePlotDto { Stage = FarmPlotStage.Watered, Fertilized = true }, new SavePlotDto { Stage = FarmPlotStage.Empty, Fertilized = false } },
                },
                Players = new[]
                {
                    new SavePlayerDto
                    {
                        Slot = 0, ItemIds = new List<string> { "mana_root_ring", "water_sprayer" }, SelectedIndex = 1,
                        Mana = 80f, Stamina = 55f, ManaPotions = 1, BagLevel = 2, Hp = 90f,
                        RelicFloors = new List<int> { 3 }, Parts = new List<SavePartDto> { new SavePartDto { Kind = MonsterPartKind.ManaSlimeGel, Count = 3 } },
                    },
                },
            };
        }

        [Test]
        public void Json_RoundTrip_PreservesAllFields()
        {
            SaveFileDto original = SampleSave();
            string json = SaveJson.ToJson(original);
            Assert.IsTrue(SaveJson.TryFromJson(json, out SaveFileDto loaded));
            Assert.AreEqual(SaveRules.CurrentVersion, loaded.Version);
            Assert.AreEqual(2, SaveRules.CurrentVersion, "Save version bumped for the 11-field farm model.");
            Assert.AreEqual(4, loaded.DayNumber);
            Assert.AreEqual(2, loaded.RoundNumber);
            Assert.AreEqual(120, loaded.Economy.Money);
            Assert.AreEqual(15, loaded.Economy.Debt);
            Assert.AreEqual(35, loaded.Economy.SpecialMoney);
            Assert.AreEqual(2, loaded.Economy.Round);
            Assert.AreEqual(6, loaded.Economy.DueDay);
            Assert.IsTrue(loaded.Economy.RoundPaid);
            Assert.AreEqual(1, loaded.Economy.OverdueRounds);
            Assert.AreEqual(3, loaded.Farm.UnlockedFieldCount, "Field unlock count round-trips in save.json.");
            Assert.AreEqual(56, loaded.Farm.UnlockedPlotCount, "Derived unlocked square count round-trips too.");
            Assert.AreEqual(2, loaded.Farm.Plots.Length);
            Assert.AreEqual(FarmPlotStage.Watered, loaded.Farm.Plots[0].Stage);
            Assert.IsTrue(loaded.Farm.Plots[0].Fertilized);
            Assert.AreEqual(1, loaded.Players.Length);
            CollectionAssert.AreEqual(new[] { "mana_root_ring", "water_sprayer" }, loaded.Players[0].ItemIds);
            Assert.AreEqual(1, loaded.Players[0].SelectedIndex);
            Assert.AreEqual(80f, loaded.Players[0].Mana, 0.001f);
            Assert.AreEqual(2, loaded.Players[0].BagLevel);
            CollectionAssert.AreEqual(new[] { 3 }, loaded.Players[0].RelicFloors);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, loaded.Players[0].Parts[0].Kind);
            Assert.AreEqual(3, loaded.Players[0].Parts[0].Count);
        }

        [Test]
        public void SanitizeFarm_FieldModel_MigratesLegacySave_AndClampsFields()
        {
            SaveFarmDto SaveWith(int fields, int legacySquares, SavePlotDto[] plots = null)
            {
                SaveFileDto save = SampleSave();
                save.Farm.UnlockedFieldCount = fields;
                save.Farm.UnlockedPlotCount = legacySquares;
                if (plots != null) save.Farm.Plots = plots;
                return SaveRules.SanitizeSave(save).Farm;
            }

            // Legacy flat-board save (no UnlockedFieldCount): migrates to free Field 1 only (24 squares).
            SaveFarmDto cleanLegacy = SaveWith(0, 0);
            Assert.AreEqual(1, cleanLegacy.UnlockedFieldCount, "Legacy save migrates to Field 1 only.");
            Assert.AreEqual(24, cleanLegacy.UnlockedPlotCount, "Field 1 is free with 24 squares.");
            Assert.AreEqual(1, SaveWith(-5, 7).UnlockedFieldCount, "Negative field counts migrate to Field 1.");
            Assert.AreEqual(24, SaveWith(-5, 7).UnlockedPlotCount);

            // Current v2 saves keep their field count clamped to 1..11.
            Assert.AreEqual(11, SaveWith(99, 0).UnlockedFieldCount);
            Assert.AreEqual(184, SaveWith(99, 0).UnlockedPlotCount);
            SaveFarmDto exact = SaveWith(4, 0);
            Assert.AreEqual(4, exact.UnlockedFieldCount);
            Assert.AreEqual(72, exact.UnlockedPlotCount, "4 fields = 24 + 3 x 16 = 72 squares.");

            // Old 26-square save (26 entries, no UnlockedFieldCount): only squares 0..23 are kept;
            // old entries past Field 1 are dropped so locked fields never inherit old crops.
            var oldPlots = new SavePlotDto[26];
            for (int i = 0; i < oldPlots.Length; i++) oldPlots[i] = new SavePlotDto { Stage = FarmPlotStage.Empty, Fertilized = false };
            oldPlots[23] = new SavePlotDto { Stage = FarmPlotStage.Grown, Fertilized = true };
            oldPlots[25] = new SavePlotDto { Stage = FarmPlotStage.Grown, Fertilized = false };
            SaveFarmDto migratedOld = SaveWith(0, 0, oldPlots);
            Assert.AreEqual(1, migratedOld.UnlockedFieldCount);
            Assert.AreEqual(24, migratedOld.Plots.Length, "Legacy 26-square list is truncated to Field 1's 24 squares.");
            Assert.AreEqual(FarmPlotStage.Grown, migratedOld.Plots[23].Stage);
            Assert.IsTrue(migratedOld.Plots[23].Fertilized);

            // Current v2 save with a full 184-square list keeps all entries.
            var fullPlots = new SavePlotDto[FarmRules.TotalSquareCount];
            for (int i = 0; i < fullPlots.Length; i++) fullPlots[i] = new SavePlotDto { Stage = FarmPlotStage.Empty, Fertilized = false };
            fullPlots[183] = new SavePlotDto { Stage = FarmPlotStage.Seeded, Fertilized = false };
            SaveFarmDto full = SaveWith(11, 184, fullPlots);
            Assert.AreEqual(11, full.UnlockedFieldCount);
            Assert.AreEqual(184, full.Plots.Length);
            Assert.AreEqual(FarmPlotStage.Seeded, full.Plots[183].Stage);
        }
        [Test]
        public void LegacyJson_WithoutUnlockField_PreservesAllPlotsAndCrops()
        {
            const string legacyJson = "{\"Version\":1,\"Economy\":{\"Money\":75},\"Farm\":{\"Plots\":[" +
                "{\"Stage\":0},{\"Stage\":0},{\"Stage\":0},{\"Stage\":0}," +
                "{\"Stage\":3,\"Fertilized\":true},{\"Stage\":0},{\"Stage\":0},{\"Stage\":0}]}}";
            Assert.IsTrue(SaveJson.TryFromJson(legacyJson, out SaveFileDto parsed));
            SaveFileDto migrated = SaveRules.SanitizeSave(parsed);
            Assert.IsNotNull(migrated);
            Assert.AreEqual(SaveRules.CurrentVersion, migrated.Version, "v1 save is upgraded to the current schema.");
            Assert.AreEqual(1, migrated.Farm.UnlockedFieldCount, "Legacy 8-plot save unlocks Field 1 only.");
            Assert.AreEqual(24, migrated.Farm.UnlockedPlotCount, "Field 1 is free with 24 squares.");
            Assert.AreEqual(8, migrated.Farm.Plots.Length, "The 8 legacy squares map into Field 1 squares 0..7.");
            Assert.AreEqual(FarmPlotStage.Grown, migrated.Farm.Plots[4].Stage);
            Assert.IsTrue(migrated.Farm.Plots[4].Fertilized);
            Assert.IsTrue(SaveJson.TryFromJson(SaveJson.ToJson(migrated), out SaveFileDto reloaded));
            Assert.AreEqual(1, reloaded.Farm.UnlockedFieldCount);
            Assert.AreEqual(24, reloaded.Farm.UnlockedPlotCount);
            Assert.AreEqual(FarmPlotStage.Grown, reloaded.Farm.Plots[4].Stage);
            Assert.AreEqual(75, reloaded.Economy.Money);
        }

        [Test]
        public void SimulatedSaveFiles_InMemoryStore_LegacyMigratesToEight_AndExplicitFourStaysFour()
        {
            // Simulated old Plan 9 save.json: no UnlockedPlotCount field, crops in plots 5-8 (indices 4-7).
            const string legacyJson = "{\"Version\":1,\"Economy\":{\"Money\":75},\"Farm\":{\"Plots\":[" +
                "{\"Stage\":0},{\"Stage\":0},{\"Stage\":0},{\"Stage\":0}," +
                "{\"Stage\":3,\"Fertilized\":true},{\"Stage\":1},{\"Stage\":2,\"Fertilized\":true},{\"Stage\":3}]}}";
            var store = new MemorySaveStore();
            Assert.IsTrue(store.Write(SaveRules.SaveFileName, legacyJson));
            Assert.IsTrue(store.TryRead(SaveRules.SaveFileName, out string raw));
            Assert.IsTrue(SaveJson.TryFromJson(raw, out SaveFileDto parsed));
            SaveFileDto migrated = SaveRules.SanitizeSave(parsed);
            Assert.AreEqual(1, migrated.Farm.UnlockedFieldCount, "Old save without the field migrates to the free Field 1.");
            Assert.AreEqual(24, migrated.Farm.UnlockedPlotCount, "Field 1 is free with 24 squares.");
            Assert.AreEqual(8, migrated.Farm.Plots.Length, "The 8 legacy square states stay in Field 1 squares 0..7.");
            Assert.AreEqual(FarmPlotStage.Grown, migrated.Farm.Plots[4].Stage);
            Assert.IsTrue(migrated.Farm.Plots[4].Fertilized);
            Assert.AreEqual(FarmPlotStage.Seeded, migrated.Farm.Plots[5].Stage);
            Assert.AreEqual(FarmPlotStage.Watered, migrated.Farm.Plots[6].Stage);
            Assert.AreEqual(FarmPlotStage.Grown, migrated.Farm.Plots[7].Stage);

            // Save the migrated board back to the simulated store and load again: still 8 unlocked, crops intact.
            Assert.IsTrue(store.Write(SaveRules.SaveFileName, SaveJson.ToJson(migrated)));
            Assert.IsTrue(store.TryRead(SaveRules.SaveFileName, out string migratedRaw));
            Assert.IsTrue(SaveJson.TryFromJson(migratedRaw, out SaveFileDto reloaded));
            SaveFileDto reloadedClean = SaveRules.SanitizeSave(reloaded);
            Assert.AreEqual(1, reloadedClean.Farm.UnlockedFieldCount);
            Assert.AreEqual(24, reloadedClean.Farm.UnlockedPlotCount);
            Assert.AreEqual(FarmPlotStage.Grown, reloadedClean.Farm.Plots[4].Stage);
            Assert.AreEqual(FarmPlotStage.Seeded, reloadedClean.Farm.Plots[5].Stage);
            Assert.AreEqual(FarmPlotStage.Watered, reloadedClean.Farm.Plots[6].Stage);
            Assert.AreEqual(FarmPlotStage.Grown, reloadedClean.Farm.Plots[7].Stage);
            Assert.AreEqual(75, reloadedClean.Economy.Money);

            // A new-schema save that explicitly has 4 unlocked fields keeps exactly 4 through the round-trip.
            SaveFileDto fresh = SampleSave();
            fresh.Farm.UnlockedFieldCount = 4;
            Assert.IsTrue(store.Write(SaveRules.SaveFileName, SaveJson.ToJson(SaveRules.SanitizeSave(fresh))));
            Assert.IsTrue(store.TryRead(SaveRules.SaveFileName, out string freshRaw));
            Assert.IsTrue(SaveJson.TryFromJson(freshRaw, out SaveFileDto freshLoaded));
            Assert.AreEqual(4, SaveRules.SanitizeSave(freshLoaded).Farm.UnlockedFieldCount, "New saves keep their explicit field count (4).");
            Assert.AreEqual(72, SaveRules.SanitizeSave(freshLoaded).Farm.UnlockedPlotCount, "4 fields = 72 squares.");
        }

        [Test]
        public void SanitizeFarm_NullPlot_DoesNotShiftFollowingCrops()
        {
            SaveFileDto save = SampleSave();
            save.Farm.Plots = new[] { null, new SavePlotDto { Stage = FarmPlotStage.Grown, Fertilized = true } };
            SaveFarmDto farm = SaveRules.SanitizeSave(save).Farm;
            Assert.AreEqual(2, farm.Plots.Length);
            Assert.AreEqual(FarmPlotStage.Empty, farm.Plots[0].Stage);
            Assert.AreEqual(FarmPlotStage.Grown, farm.Plots[1].Stage);
            Assert.IsTrue(farm.Plots[1].Fertilized);
        }

        [Test]
        public void TryFromJson_RejectsMalformedOrEmpty_AndSanitizeRejectsUnsupportedVersion()
        {
            Assert.IsFalse(SaveJson.TryFromJson("{not json", out SaveFileDto _));
            Assert.IsFalse(SaveJson.TryFromJson("   ", out SaveFileDto _));
            SaveFileDto future = SampleSave();
            future.Version = 99;
            Assert.IsFalse(SaveRules.IsSupportedVersion(99));
            Assert.IsNull(SaveRules.SanitizeSave(future));
            SaveFileDto zero = SampleSave();
            zero.Version = 0;
            Assert.IsNull(SaveRules.SanitizeSave(zero));
            Assert.IsNull(SaveRules.SanitizeSave(null));
            SaveFileDto missingEconomy = SampleSave();
            missingEconomy.Economy = null;
            Assert.IsNull(SaveRules.SanitizeSave(missingEconomy));
        }

        [Test]
        public void SanitizeSave_ClampsOutOfRangeAndDropsInvalidSlots()
        {
            SaveFileDto raw = SampleSave();
            raw.DayNumber = -3;
            raw.RoundNumber = 0;
            raw.Economy = new SaveEconomyDto { Money = -50, Debt = -1, SpecialMoney = -9, Round = 0, DueDay = 0, RoundPaid = false, OverdueRounds = -2 };
            raw.Farm.SeedStock = -1; raw.Farm.FertilizerStock = -2; raw.Farm.RiceStock = -3;
            raw.Players = new[]
            {
                new SavePlayerDto { Slot = 7, ItemIds = new List<string> { "water_sprayer" } },
                new SavePlayerDto { Slot = -1, ItemIds = new List<string>() },
                new SavePlayerDto
                {
                    Slot = 2, ItemIds = new List<string> { "water_sprayer" }, SelectedIndex = 99,
                    Mana = float.NaN, Stamina = 9999f, ManaPotions = -4, BagLevel = 99, Hp = 0f,
                    RelicFloors = new List<int> { 0, 99 },
                },
                new SavePlayerDto { Slot = 2, ItemIds = new List<string> { "mana_root_ring" } },
            };

            SaveFileDto clean = SaveRules.SanitizeSave(raw);

            Assert.IsNotNull(clean);
            Assert.AreEqual(1, clean.DayNumber);
            Assert.AreEqual(1, clean.RoundNumber);
            Assert.AreEqual(0, clean.Economy.Money);
            Assert.AreEqual(0, clean.Economy.Debt);
            Assert.AreEqual(0, clean.Economy.SpecialMoney);
            Assert.AreEqual(1, clean.Economy.Round);
            Assert.AreEqual(EconomyRules.InitialDueDay, clean.Economy.DueDay);
            Assert.AreEqual(0, clean.Economy.OverdueRounds);
            Assert.AreEqual(0, clean.Farm.SeedStock + clean.Farm.FertilizerStock + clean.Farm.RiceStock);
            Assert.AreEqual(1, clean.Players.Length, "Only slot 2 (first occurrence) is valid.");
            SavePlayerDto p = clean.Players[0];
            Assert.AreEqual(2, p.Slot);
            CollectionAssert.AreEqual(new[] { "water_sprayer" }, p.ItemIds, "Duplicate slot's items are ignored.");
            Assert.AreEqual(0, p.SelectedIndex);
            Assert.AreEqual(ItemRules.MaxMana, p.Mana, 0.001f);
            Assert.AreEqual(ItemRules.MaxStamina, p.Stamina, 0.001f);
            Assert.AreEqual(0, p.ManaPotions);
            Assert.AreEqual(ItemRules.MaxBagLevel, p.BagLevel);
            Assert.AreEqual(CombatRules.MaxHp, p.Hp, 0.001f);
            CollectionAssert.AreEqual(new[] { 1, DungeonRules.FloorCount }, p.RelicFloors);
        }

        [Test]
        public void SanitizeSave_FiltersUnknownDuplicateItemIds_ClampsSelection_AndHandlesNullLists()
        {
            SaveFileDto raw = SampleSave();
            raw.Farm.Plots = null;
            raw.Players[0].ItemIds = new List<string> { "removed_item", "water_sprayer", "", "  ", "water_sprayer", "mana_root_ring" };
            raw.Players[0].SelectedIndex = 5; // pointed at mana_root_ring (last surviving entry)
            raw.Players[0].RelicFloors = null;
            raw.Players[0].Parts = new List<SavePartDto>
            {
                null,
                new SavePartDto { Kind = MonsterPartKind.None, Count = 2 },
                new SavePartDto { Kind = (MonsterPartKind)200, Count = 2 },
                new SavePartDto { Kind = MonsterPartKind.ManaSlimeGel, Count = 2 },
                new SavePartDto { Kind = MonsterPartKind.ManaSlimeGel, Count = 3 },
                new SavePartDto { Kind = MonsterPartKind.WaterCrabShell, Count = 0 },
                new SavePartDto { Kind = MonsterPartKind.WaterCrabShell, Count = 65540 },
            };

            SaveFileDto clean = SaveRules.SanitizeSave(raw);

            Assert.AreEqual(0, clean.Farm.Plots.Length);
            CollectionAssert.AreEqual(new[] { "water_sprayer", "mana_root_ring" }, clean.Players[0].ItemIds);
            Assert.AreEqual(1, clean.Players[0].SelectedIndex);
            Assert.AreEqual(0, clean.Players[0].RelicFloors.Count);
            Assert.AreEqual(2, clean.Players[0].Parts.Count);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, clean.Players[0].Parts[0].Kind);
            Assert.AreEqual(5, clean.Players[0].Parts[0].Count);
            Assert.AreEqual(MonsterPartKind.WaterCrabShell, clean.Players[0].Parts[1].Kind);
            Assert.AreEqual((int)ushort.MaxValue, clean.Players[0].Parts[1].Count);

            SaveFileDto noItems = SampleSave();
            noItems.Players[0].ItemIds = null;
            SaveFileDto cleanNoItems = SaveRules.SanitizeSave(noItems);
            Assert.AreEqual(-1, cleanNoItems.Players[0].SelectedIndex);
            Assert.AreEqual(0, cleanNoItems.Players[0].ItemIds.Count);

            SaveFileDto negativeSelection = SampleSave();
            negativeSelection.Players[0].SelectedIndex = -1;
            Assert.AreEqual(-1, SaveRules.SanitizeSave(negativeSelection).Players[0].SelectedIndex);
        }

        [Test]
        public void SanitizeProfile_AndFormatting_PinnedCopy()
        {
            ProfileDto blank = SaveRules.SanitizeProfile(null);
            Assert.AreEqual(SaveRules.CurrentVersion, blank.Version);
            Assert.IsFalse(blank.RoyalBladeUnlocked);
            Assert.AreEqual(GameEnding.None, blank.LastEnding);
            Assert.AreEqual("", SaveRules.FormatProfileLine(blank));

            ProfileDto raw = new ProfileDto { Version = 1, RoyalBladeUnlocked = true, HighestDayReached = -4, LastEnding = (GameEnding)77, LastEndingHolderNumber = -2, LastEndingUtc = null };
            ProfileDto clean = SaveRules.SanitizeProfile(raw);
            Assert.IsTrue(clean.RoyalBladeUnlocked);
            Assert.AreEqual(0, clean.HighestDayReached);
            Assert.AreEqual(GameEnding.None, clean.LastEnding);
            Assert.AreEqual(0, clean.LastEndingHolderNumber);
            Assert.AreEqual("", clean.LastEndingUtc);
            Assert.AreEqual("Hidden ending unlocked: The Royal Blade", SaveRules.FormatProfileLine(clean));

            ProfileDto otherVersion = new ProfileDto { Version = 9, RoyalBladeUnlocked = true, HighestDayReached = 5 };
            ProfileDto reset = SaveRules.SanitizeProfile(otherVersion);
            Assert.IsFalse(reset.RoyalBladeUnlocked);
            Assert.AreEqual(0, reset.HighestDayReached);

            SaveFileDto save = SampleSave();
            Assert.AreEqual("Saved run: Day 4 - Round 2 - Money 120 - Tax due Day 6", SaveRules.FormatContinueSummary(save));
            Assert.AreEqual("", SaveRules.FormatContinueSummary(null));
        }

        [Test]
        public void FindPlayerRecord_AndResolveSlotForClient_AreOrdinal()
        {
            SaveFileDto save = SampleSave();
            save.Players = new[]
            {
                new SavePlayerDto { Slot = 0, ItemIds = new List<string>() },
                new SavePlayerDto { Slot = 2, ItemIds = new List<string>() },
            };
            Assert.AreEqual(0, SaveRules.FindPlayerRecord(save.Players, 0).Slot);
            Assert.AreEqual(2, SaveRules.FindPlayerRecord(save.Players, 2).Slot);
            Assert.IsNull(SaveRules.FindPlayerRecord(save.Players, 1));
            Assert.IsNull(SaveRules.FindPlayerRecord((SavePlayerDto[])null, 0));
            Assert.AreEqual(2, SaveRules.ResolveSlotForClient(new List<ulong> { 0UL, 5UL, 7UL }, 7UL));
            Assert.AreEqual(0, SaveRules.ResolveSlotForClient(new List<ulong> { 0UL, 5UL, 7UL }, 0UL));
            Assert.AreEqual(-1, SaveRules.ResolveSlotForClient(new List<ulong> { 0UL }, 3UL));
            Assert.AreEqual(-1, SaveRules.ResolveSlotForClient(null, 0UL));
        }
    }
}


