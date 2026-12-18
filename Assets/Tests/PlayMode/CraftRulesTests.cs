using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class CraftRulesTests
    {
        [Test]
        public void CraftCatalog_RecipesAndItems_MatchPinnedTables()
        {
            RecipeDatabase.Reload();
            ItemDatabase.Reload();
            Assert.AreEqual(6, RecipeDatabase.Count);
            string[] recipeIds = { "compost_bag", "crown_compost", "mana_tonic", "slime_gel_charm", "storm_feather_charm", "water_crab_charm" };
            for (int i = 0; i < recipeIds.Length; i++)
            {
                Assert.AreEqual(recipeIds[i], RecipeDatabase.FindByIndex(i).Id);
                Assert.AreEqual(i, RecipeDatabase.IndexOf(recipeIds[i]));
                Assert.IsFalse(string.IsNullOrEmpty(RecipeDatabase.FindByIndex(i).Description));
            }
            Assert.IsNull(RecipeDatabase.Find("missing_recipe"));
            Assert.IsNull(RecipeDatabase.Find(""));
            Assert.IsNull(RecipeDatabase.Find(null));
            Assert.IsNull(RecipeDatabase.FindByIndex(-1));
            Assert.IsNull(RecipeDatabase.FindByIndex(RecipeDatabase.Count));

            RecipeDefinition tonic = RecipeDatabase.Find("mana_tonic");
            Assert.AreEqual("Mana Tonic", tonic.DisplayName);
            Assert.AreEqual(CraftOutputKind.ManaPotion, tonic.OutputKind);
            Assert.AreEqual("", tonic.OutputItemId);
            Assert.AreEqual(1, tonic.OutputCount);
            Assert.AreEqual(1, tonic.Ingredients.Count);
            Assert.AreEqual(CraftIngredientKind.MonsterPart, tonic.Ingredients[0].Kind);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, tonic.Ingredients[0].Part);
            Assert.AreEqual(2, tonic.Ingredients[0].Count);
            Assert.IsFalse(tonic.HasIngredient(CraftIngredientKind.Rice));

            RecipeDefinition compost = RecipeDatabase.Find("compost_bag");
            Assert.AreEqual(CraftOutputKind.Fertilizer, compost.OutputKind);
            Assert.AreEqual(2, compost.OutputCount);
            Assert.AreEqual(2, compost.Ingredients.Count);
            Assert.AreEqual(MonsterPartKind.WaterCrabShell, compost.Ingredients[0].Part);
            Assert.AreEqual(1, compost.Ingredients[0].Count);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, compost.Ingredients[1].Part);
            Assert.AreEqual(1, compost.Ingredients[1].Count);

            RecipeDefinition crown = RecipeDatabase.Find("crown_compost");
            Assert.AreEqual(CraftOutputKind.Fertilizer, crown.OutputKind);
            Assert.AreEqual(3, crown.OutputCount);
            Assert.AreEqual(1, crown.RequiredCount(CraftIngredientKind.MonsterPart, MonsterPartKind.WardenCrownShard));

            RecipeDefinition slimeRecipe = RecipeDatabase.Find("slime_gel_charm");
            Assert.AreEqual(CraftOutputKind.Gear, slimeRecipe.OutputKind);
            Assert.AreEqual("slime_gel_charm", slimeRecipe.OutputItemId);
            Assert.AreEqual(1, slimeRecipe.OutputCount);
            Assert.AreEqual(2, slimeRecipe.Ingredients.Count);
            Assert.AreEqual(3, slimeRecipe.RequiredCount(CraftIngredientKind.MonsterPart, MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(2, slimeRecipe.RequiredCount(CraftIngredientKind.Rice, MonsterPartKind.None));
            Assert.IsTrue(slimeRecipe.HasIngredient(CraftIngredientKind.Rice));
            Assert.AreEqual(CraftIngredientKind.Rice, slimeRecipe.Ingredients[1].Kind);

            RecipeDefinition stormRecipe = RecipeDatabase.Find("storm_feather_charm");
            Assert.AreEqual("storm_feather_charm", stormRecipe.OutputItemId);
            Assert.AreEqual(3, stormRecipe.RequiredCount(CraftIngredientKind.MonsterPart, MonsterPartKind.StormFeather));
            Assert.AreEqual(1, stormRecipe.RequiredCount(CraftIngredientKind.MonsterPart, MonsterPartKind.ManaSlimeGel));
            Assert.IsFalse(stormRecipe.HasIngredient(CraftIngredientKind.Rice));

            RecipeDefinition crabRecipe = RecipeDatabase.Find("water_crab_charm");
            Assert.AreEqual("water_crab_charm", crabRecipe.OutputItemId);
            Assert.AreEqual(3, crabRecipe.RequiredCount(CraftIngredientKind.MonsterPart, MonsterPartKind.WaterCrabShell));
            Assert.AreEqual(2, crabRecipe.RequiredCount(CraftIngredientKind.Rice, MonsterPartKind.None));

            Assert.AreEqual(6, ItemDatabase.Count);
            string[] itemIds = { "mana_root_ring", "slime_gel_charm", "storm_feather_charm", "storm_staff", "water_crab_charm", "water_sprayer" };
            for (int i = 0; i < itemIds.Length; i++)
            {
                Assert.AreEqual(itemIds[i], ItemDatabase.FindByIndex(i).Id, "ItemDatabase index " + i);
                Assert.AreEqual(i, ItemDatabase.IndexOf(itemIds[i]));
            }

            ItemDefinition slime = ItemDatabase.Find("slime_gel_charm");
            Assert.AreEqual("Slime Gel Charm", slime.DisplayName);
            Assert.AreEqual(ItemRarity.Common, slime.Rarity);
            Assert.AreEqual(ItemType.Active, slime.Type);
            Assert.AreEqual(ItemEffectKind.ManaSiphon, slime.Effect);
            Assert.AreEqual(0.5f, slime.Weight, 0.0001f);
            Assert.AreEqual(10f, slime.ManaCost, 0.0001f);
            Assert.AreEqual(4f, slime.Radius, 0.0001f);
            Assert.AreEqual(0f, slime.Interval, 0.0001f);
            Assert.AreEqual(0f, slime.ManaRegenBonus, 0.0001f);
            Assert.AreEqual(0, slime.Price);

            ItemDefinition feather = ItemDatabase.Find("storm_feather_charm");
            Assert.AreEqual("Storm Feather Charm", feather.DisplayName);
            Assert.AreEqual(ItemRarity.Legendary, feather.Rarity);
            Assert.AreEqual(ItemType.Active, feather.Type);
            Assert.AreEqual(ItemEffectKind.GustBurst, feather.Effect);
            Assert.AreEqual(0.5f, feather.Weight, 0.0001f);
            Assert.AreEqual(15f, feather.ManaCost, 0.0001f);
            Assert.AreEqual(5f, feather.Radius, 0.0001f);
            Assert.AreEqual(0, feather.Price);

            ItemDefinition crab = ItemDatabase.Find("water_crab_charm");
            Assert.AreEqual("Water Crab Charm", crab.DisplayName);
            Assert.AreEqual(ItemRarity.Legendary, crab.Rarity);
            Assert.AreEqual(ItemType.Active, crab.Type);
            Assert.AreEqual(ItemEffectKind.CompostParts, crab.Effect);
            Assert.AreEqual(1f, crab.Weight, 0.0001f);
            Assert.AreEqual(10f, crab.ManaCost, 0.0001f);
            Assert.AreEqual(0f, crab.Radius, 0.0001f);
            Assert.AreEqual(0, crab.Price);

            foreach (ItemDefinition crafted in new[] { slime, feather, crab })
            {
                Assert.IsFalse(string.IsNullOrEmpty(crafted.Description));
                Assert.IsFalse(string.IsNullOrEmpty(crafted.Pros));
                Assert.IsFalse(string.IsNullOrEmpty(crafted.Cons));
            }

            // Starter items remain untouched.
            Assert.AreEqual(ItemEffectKind.WaterAll, ItemDatabase.Find("water_sprayer").Effect);
            Assert.AreEqual(ItemEffectKind.HarvestAll, ItemDatabase.Find("storm_staff").Effect);
            Assert.AreEqual(ItemEffectKind.WaterNearbyPulse, ItemDatabase.Find("mana_root_ring").Effect);
        }

        private static CraftContext Ctx(int gel, int rice = 0, float weight = 0f, float capacity = 10f, bool gameOver = false)
        {
            return new CraftContext
            {
                PartCounts = new[] { 0, gel, 0, 0, 0 },
                RiceStock = rice,
                Weight = weight,
                Capacity = capacity,
                GameOver = gameOver,
            };
        }

        [Test]
        public void CheckCraft_ValidatesRecipeGameOverOwnershipIngredientsAndWeight()
        {
            RecipeDefinition tonic = RecipeDatabase.Find("mana_tonic");
            ItemDefinition slimeCharm = ItemDatabase.Find("slime_gel_charm");
            Assert.AreEqual(ItemActionResult.UnknownRecipe, CraftRules.CheckCraft(null, Ctx(2), null, false, out _));
            Assert.AreEqual(ItemActionResult.GameOver, CraftRules.CheckCraft(tonic, Ctx(2, gameOver: true), null, false, out _));
            Assert.AreEqual(ItemActionResult.MissingIngredients, CraftRules.CheckCraft(tonic, Ctx(1), null, false, out _));
            Assert.AreEqual(ItemActionResult.Overweight, CraftRules.CheckCraft(tonic, Ctx(2, weight: 9.6f), null, false, out _), "9.6 + 0.5 > 10.0");
            Assert.AreEqual(ItemActionResult.Ok, CraftRules.CheckCraft(tonic, Ctx(2, weight: 9.5f), null, false, out float exactWeight), "9.5 + 0.5 == 10.0 fits.");
            Assert.AreEqual(0.5f, exactWeight, 0.01f);
            Assert.AreEqual(ItemActionResult.Ok, CraftRules.CheckCraft(tonic, Ctx(2), null, false, out float potionWeight));
            Assert.AreEqual(0.5f, potionWeight, 0.0001f);
            Assert.AreEqual(ItemActionResult.MissingIngredients, CraftRules.CheckCraft(tonic, new CraftContext { PartCounts = null, Capacity = 10f }, null, false, out _));

            RecipeDefinition slimeRecipe = RecipeDatabase.Find("slime_gel_charm");
            var charmCtx = new CraftContext { PartCounts = new[] { 0, 3, 0, 0, 0 }, RiceStock = 2, Weight = 0f, Capacity = 10f };
            Assert.AreEqual(ItemActionResult.AlreadyOwned, CraftRules.CheckCraft(slimeRecipe, charmCtx, slimeCharm, true, out _));
            Assert.AreEqual(ItemActionResult.InvalidItem, CraftRules.CheckCraft(slimeRecipe, charmCtx, null, false, out _));
            var noRiceCtx = new CraftContext { PartCounts = new[] { 0, 3, 0, 0, 0 }, RiceStock = 1, Weight = 0f, Capacity = 10f };
            Assert.AreEqual(ItemActionResult.MissingIngredients, CraftRules.CheckCraft(slimeRecipe, noRiceCtx, slimeCharm, false, out _));
            Assert.AreEqual(ItemActionResult.Ok, CraftRules.CheckCraft(slimeRecipe, charmCtx, slimeCharm, false, out float charmWeight));
            Assert.AreEqual(0.5f, charmWeight, 0.0001f);

            // Fertilizer output carries no weight and is allowed even at full capacity.
            RecipeDefinition compost = RecipeDatabase.Find("compost_bag");
            var compostCtx = new CraftContext { PartCounts = new[] { 0, 1, 0, 1, 0 }, RiceStock = 0, Weight = 10f, Capacity = 10f };
            Assert.AreEqual(ItemActionResult.Ok, CraftRules.CheckCraft(compost, compostCtx, null, false, out float bagWeight));
            Assert.AreEqual(0f, bagWeight, 0.0001f);
            compostCtx.PartCounts[3] = 0;
            Assert.AreEqual(ItemActionResult.MissingIngredients, CraftRules.CheckCraft(compost, compostCtx, null, false, out _));

            var temp = ScriptableObject.CreateInstance<RecipeDefinition>();
            temp.Configure("x", "X", "d", CraftOutputKind.Gear, "slime_gel_charm", 0, new[]
            {
                CraftIngredient.OfPart(MonsterPartKind.ManaSlimeGel, 0),
                CraftIngredient.OfPart(MonsterPartKind.ManaSlimeGel, 2),
                new CraftIngredient(CraftIngredientKind.None, MonsterPartKind.StormFeather, 5),
            });
            Assert.AreEqual(1, temp.OutputCount);
            Assert.AreEqual(1, temp.Ingredients.Count);
            Assert.AreEqual(2, temp.Ingredients[0].Count);
            Object.DestroyImmediate(temp);
        }

        [Test]
        public void CompostConversion_UsesPartCostsAndIntegerBags()
        {
            Assert.AreEqual(2, CraftRules.CompostCost(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(3, CraftRules.CompostCost(MonsterPartKind.StormFeather));
            Assert.AreEqual(2, CraftRules.CompostCost(MonsterPartKind.WaterCrabShell));
            Assert.AreEqual(1, CraftRules.CompostCost(MonsterPartKind.WardenCrownShard));
            Assert.AreEqual(0, CraftRules.CompostCost(MonsterPartKind.None));
            Assert.AreEqual(0, CraftRules.CompostBags(MonsterPartKind.ManaSlimeGel, 0));
            Assert.AreEqual(0, CraftRules.CompostBags(MonsterPartKind.ManaSlimeGel, 1));
            Assert.AreEqual(1, CraftRules.CompostBags(MonsterPartKind.ManaSlimeGel, 2));
            Assert.AreEqual(2, CraftRules.CompostBags(MonsterPartKind.ManaSlimeGel, 5));
            Assert.AreEqual(2, CraftRules.CompostBags(MonsterPartKind.StormFeather, 7));
            Assert.AreEqual(2, CraftRules.CompostBags(MonsterPartKind.StormFeather, 8));
            Assert.AreEqual(1, CraftRules.CompostBags(MonsterPartKind.WaterCrabShell, 3));
            Assert.AreEqual(1, CraftRules.CompostBags(MonsterPartKind.WardenCrownShard, 1));
            Assert.AreEqual(0, CraftRules.CompostBags(MonsterPartKind.None, 9));
            Assert.AreEqual(0, CraftRules.CompostBags(MonsterPartKind.StormFeather, -2));
        }

        [Test]
        public void FormatRecipeRow_WorkbenchPrompt_And_InventoryLine()
        {
            RecipeDefinition tonic = RecipeDatabase.Find("mana_tonic");
            RecipeDefinition slimeRecipe = RecipeDatabase.Find("slime_gel_charm");
            ItemDefinition slimeCharm = ItemDatabase.Find("slime_gel_charm");
            var okCtx = new CraftContext { PartCounts = new[] { 0, 2, 0, 0, 0 }, RiceStock = 0, Weight = 1f, Capacity = 10f };
            Assert.AreEqual("Mana Slime Gel x2", CraftRules.FormatCost(tonic));
            Assert.AreEqual("Mana Potion x1", CraftRules.FormatOutput(tonic, null));
            Assert.AreEqual("Mana Tonic (Mana Slime Gel x2 -> Mana Potion x1)", CraftRules.FormatRecipeRow(tonic, okCtx, null, false));

            Assert.AreEqual("Mana Slime Gel x3 + Rice x2", CraftRules.FormatCost(slimeRecipe));
            Assert.AreEqual("Slime Gel Charm x1", CraftRules.FormatOutput(slimeRecipe, slimeCharm));
            var needCtx = new CraftContext { PartCounts = new[] { 0, 1, 0, 0, 0 }, RiceStock = 0, Weight = 0f, Capacity = 10f };
            Assert.AreEqual("Slime Gel Charm: Need Mana Slime Gel x3 + Rice x2", CraftRules.FormatRecipeRow(slimeRecipe, needCtx, slimeCharm, false));
            Assert.AreEqual("Slime Gel Charm: Already owned", CraftRules.FormatRecipeRow(slimeRecipe, okCtx, slimeCharm, true));

            var heavyCtx = new CraftContext { PartCounts = new[] { 0, 2, 0, 0, 0 }, RiceStock = 0, Weight = 9.8f, Capacity = 10f };
            Assert.AreEqual("Mana Tonic: Too heavy (carry 10.3/10.0)", CraftRules.FormatRecipeRow(tonic, heavyCtx, null, false));

            var overCtx = new CraftContext { PartCounts = new[] { 0, 2, 0, 0, 0 }, RiceStock = 0, Weight = 0f, Capacity = 10f, GameOver = true };
            Assert.AreEqual("Shop closed - game over", CraftRules.FormatRecipeRow(tonic, overCtx, null, false));

            RecipeDefinition compost = RecipeDatabase.Find("compost_bag");
            Assert.AreEqual("Water Crab Shell x1 + Mana Slime Gel x1", CraftRules.FormatCost(compost));
            Assert.AreEqual("Fertilizer x2", CraftRules.FormatOutput(compost, null));

            Assert.AreEqual(
                "Parts: Gel 2  Feather 0  Shell 1  Shard 0  |  Rice 4  |  Weight 3.5/10.0",
                CraftRules.FormatInventoryLine(new CraftContext { PartCounts = new[] { 0, 2, 0, 1, 0 }, RiceStock = 4, Weight = 3.5f, Capacity = 10f }));

            CraftPrompt open = CraftRules.ResolveWorkbenchPrompt(false, 6);
            Assert.IsTrue(open.HasTarget);
            Assert.IsTrue(open.IsActionable);
            Assert.AreEqual(ItemActionResult.Ok, open.Status);
            Assert.AreEqual("Workbench: [E] Open crafting", open.Text);
            CraftPrompt closed = CraftRules.ResolveWorkbenchPrompt(true, 6);
            Assert.IsTrue(closed.HasTarget);
            Assert.IsFalse(closed.IsActionable);
            Assert.AreEqual(ItemActionResult.GameOver, closed.Status);
            Assert.AreEqual("Shop closed - game over", closed.Text);
            CraftPrompt empty = CraftRules.ResolveWorkbenchPrompt(false, 0);
            Assert.IsTrue(empty.HasTarget);
            Assert.IsFalse(empty.IsActionable);
            Assert.AreEqual(ItemActionResult.NothingToDo, empty.Status);
            Assert.AreEqual("Workbench: No recipes", empty.Text);
            Assert.IsFalse(CraftPrompt.None.HasTarget);
            Assert.IsFalse(CraftPrompt.None.IsActionable);
        }
    }
}
