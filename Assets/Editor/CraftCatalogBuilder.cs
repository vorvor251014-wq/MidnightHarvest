using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the Plan 8 crafting catalog: six RecipeDefinition assets under
    /// Assets/Resources/Crafting/Recipes and three crafted monster-skill ItemDefinition assets
    /// under Assets/Resources/CraftedItems. It never touches the starter assets in
    /// Assets/Resources/Items (Mode A). Safe to run again.
    /// </summary>
    public static class CraftCatalogBuilder
    {
        public const string RecipesDir = "Assets/Resources/Crafting/Recipes";
        public const string CraftedItemsDir = "Assets/Resources/CraftedItems";

        public const string CompostBagId = "compost_bag";
        public const string CrownCompostId = "crown_compost";
        public const string ManaTonicId = "mana_tonic";
        public const string SlimeGelCharmId = "slime_gel_charm";
        public const string StormFeatherCharmId = "storm_feather_charm";
        public const string WaterCrabCharmId = "water_crab_charm";

        public const string SlimeGelCharmItemPath = CraftedItemsDir + "/slime_gel_charm.asset";
        public const string StormFeatherCharmItemPath = CraftedItemsDir + "/storm_feather_charm.asset";
        public const string WaterCrabCharmItemPath = CraftedItemsDir + "/water_crab_charm.asset";

        [MenuItem("ChromaDemo/Crafting/Rebuild Craft Catalog")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static void Build()
        {
            Directory.CreateDirectory(RecipesDir);
            Directory.CreateDirectory(CraftedItemsDir);
            AssetDatabase.Refresh();

            // Crafted monster-skill items (Active; never sold, price 0).
            ItemDefinition slimeCharm = CreateOrUpdateItem(
                SlimeGelCharmItemPath,
                SlimeGelCharmId,
                "Slime Gel Charm",
                "Carved from Mana Slime gel. Siphons mana from nearby allies - part of the slime's mana bite.",
                ItemRarity.Common,
                ItemType.Active,
                ItemEffectKind.ManaSiphon,
                0.5f,
                10f,
                4f,
                0f,
                0f,
                0,
                "Drains 20 mana from each nearby player and returns half to you.",
                "Costs 10 mana; hits your friends; 0.5 kg.");

            ItemDefinition featherCharm = CreateOrUpdateItem(
                StormFeatherCharmItemPath,
                StormFeatherCharmId,
                "Storm Feather Charm",
                "A charm of storm feathers. Releases a gust that shoves nearby allies - a shard of the Storm Bird's gust bolt.",
                ItemRarity.Legendary,
                ItemType.Active,
                ItemEffectKind.GustBurst,
                0.5f,
                15f,
                5f,
                0f,
                0f,
                0,
                "Knocks nearby players back 2.5 m and drains 10 stamina from them.",
                "Costs 15 mana; hits your friends too; 0.5 kg.");

            ItemDefinition crabCharm = CreateOrUpdateItem(
                WaterCrabCharmItemPath,
                WaterCrabCharmId,
                "Water Crab Charm",
                "A water-crab shell charm. Its spray breaks carried monster parts down into fertilizer.",
                ItemRarity.Legendary,
                ItemType.Active,
                ItemEffectKind.CompostParts,
                1f,
                10f,
                0f,
                0f,
                0f,
                0,
                "Turns carried monster parts into fertilizer bags.",
                "Costs 10 mana; only works while the farm is open; 1 kg.");

            // Recipes (sorted by Id ordinal in RecipeDatabase).
            CreateOrUpdateRecipe(
                RecipesDir + "/" + CompostBagId + ".asset",
                CompostBagId,
                "Compost Bag",
                "Packs crab shell and slime gel into two bags of fertilizer.",
                CraftOutputKind.Fertilizer,
                string.Empty,
                2,
                new[]
                {
                    CraftIngredient.OfPart(MonsterPartKind.WaterCrabShell, 1),
                    CraftIngredient.OfPart(MonsterPartKind.ManaSlimeGel, 1),
                });

            CreateOrUpdateRecipe(
                RecipesDir + "/" + CrownCompostId + ".asset",
                CrownCompostId,
                "Crown Compost",
                "Grinds a warden crown shard into three bags of potent fertilizer.",
                CraftOutputKind.Fertilizer,
                string.Empty,
                3,
                new[] { CraftIngredient.OfPart(MonsterPartKind.WardenCrownShard, 1) });

            CreateOrUpdateRecipe(
                RecipesDir + "/" + ManaTonicId + ".asset",
                ManaTonicId,
                "Mana Tonic",
                "Brews two mana slime gels into one mana potion.",
                CraftOutputKind.ManaPotion,
                string.Empty,
                1,
                new[] { CraftIngredient.OfPart(MonsterPartKind.ManaSlimeGel, 2) });

            CreateOrUpdateRecipe(
                RecipesDir + "/" + SlimeGelCharmId + ".asset",
                SlimeGelCharmId,
                "Slime Gel Charm",
                "Shapes slime gel and rice into a charm that siphons mana like a Mana Slime.",
                CraftOutputKind.Gear,
                SlimeGelCharmId,
                1,
                new[]
                {
                    CraftIngredient.OfPart(MonsterPartKind.ManaSlimeGel, 3),
                    CraftIngredient.OfRice(2),
                });

            CreateOrUpdateRecipe(
                RecipesDir + "/" + StormFeatherCharmId + ".asset",
                StormFeatherCharmId,
                "Storm Feather Charm",
                "Binds storm feathers with gel into a charm that looses a gust like a Storm Bird.",
                CraftOutputKind.Gear,
                StormFeatherCharmId,
                1,
                new[]
                {
                    CraftIngredient.OfPart(MonsterPartKind.StormFeather, 3),
                    CraftIngredient.OfPart(MonsterPartKind.ManaSlimeGel, 1),
                });

            CreateOrUpdateRecipe(
                RecipesDir + "/" + WaterCrabCharmId + ".asset",
                WaterCrabCharmId,
                "Water Crab Charm",
                "A crab-shell charm whose spray breaks monster parts into fertilizer.",
                CraftOutputKind.Gear,
                WaterCrabCharmId,
                1,
                new[]
                {
                    CraftIngredient.OfPart(MonsterPartKind.WaterCrabShell, 3),
                    CraftIngredient.OfRice(2),
                });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ItemDatabase.Reload();
            RecipeDatabase.Reload();
            Debug.Log("[CraftCatalogBuilder] Built " + RecipesDir + " + " + CraftedItemsDir);
            _ = slimeCharm;
            _ = featherCharm;
            _ = crabCharm;
        }

        private static ItemDefinition CreateOrUpdateItem(
            string path,
            string id,
            string displayName,
            string description,
            ItemRarity rarity,
            ItemType type,
            ItemEffectKind effect,
            float weight,
            float manaCost,
            float radius,
            float interval,
            float manaRegenBonus,
            int price,
            string pros,
            string cons)
        {
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(item, path);
            }

            item.Configure(id, displayName, description, rarity, type, effect, weight, manaCost, radius, interval, manaRegenBonus, price, pros, cons);
            EditorUtility.SetDirty(item);
            return item;
        }

        private static RecipeDefinition CreateOrUpdateRecipe(
            string path,
            string id,
            string displayName,
            string description,
            CraftOutputKind outputKind,
            string outputItemId,
            int outputCount,
            CraftIngredient[] ingredients)
        {
            RecipeDefinition recipe = AssetDatabase.LoadAssetAtPath<RecipeDefinition>(path);
            if (recipe == null)
            {
                recipe = ScriptableObject.CreateInstance<RecipeDefinition>();
                AssetDatabase.CreateAsset(recipe, path);
            }

            recipe.Configure(id, displayName, description, outputKind, outputItemId, outputCount, ingredients);
            EditorUtility.SetDirty(recipe);
            return recipe;
        }
    }
}
