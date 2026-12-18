using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Pure workbench crafting rules for Midnight Harvest (Plan 8): validation, compost
    /// conversion, prompt and row text. Shared by the server (PlayerInventory.ServerCraft) and
    /// clients (CraftingHud preview). All balance values live here and in the recipe assets.
    /// </summary>
    public static class CraftRules
    {
        public const float InteractRange = DungeonRules.InteractionRange;
        public const string WorkbenchPromptText = "Workbench: [E] Open crafting";
        public const string NoRecipesText = "Workbench: No recipes";
        public const string PanelTitleText = "WORKBENCH";
        public const string CloseLabel = "Close";
        public const string CraftButtonLabel = "Craft";
        public const string RiceLabel = "Rice";

        public static int CompostCost(MonsterPartKind kind)
        {
            switch (kind)
            {
                case MonsterPartKind.ManaSlimeGel:
                    return 2;
                case MonsterPartKind.StormFeather:
                    return 3;
                case MonsterPartKind.WaterCrabShell:
                    return 2;
                case MonsterPartKind.WardenCrownShard:
                    return 1;
                default:
                    return 0;
            }
        }

        public static int CompostBags(MonsterPartKind kind, int count)
        {
            int cost = CompostCost(kind);
            if (cost <= 0 || count < cost)
            {
                return 0;
            }

            return count / cost;
        }

        public static CraftPrompt ResolveWorkbenchPrompt(bool gameOver, int recipeCount)
        {
            if (recipeCount <= 0)
            {
                return new CraftPrompt(true, ItemActionResult.NothingToDo, NoRecipesText);
            }

            if (gameOver)
            {
                return new CraftPrompt(true, ItemActionResult.GameOver, ItemRules.GameOverShopText);
            }

            return new CraftPrompt(true, ItemActionResult.Ok, WorkbenchPromptText);
        }

        public static ItemActionResult CheckCraft(
            RecipeDefinition recipe,
            CraftContext context,
            ItemDefinition outputGear,
            bool alreadyOwnedGear,
            out float outputWeight)
        {
            outputWeight = 0f;
            if (recipe == null)
            {
                return ItemActionResult.UnknownRecipe;
            }

            if (context.GameOver)
            {
                return ItemActionResult.GameOver;
            }

            if (recipe.OutputKind == CraftOutputKind.None || recipe.OutputCount <= 0)
            {
                return ItemActionResult.InvalidItem;
            }

            switch (recipe.OutputKind)
            {
                case CraftOutputKind.Gear:
                    if (outputGear == null || string.IsNullOrEmpty(recipe.OutputItemId))
                    {
                        return ItemActionResult.InvalidItem;
                    }

                    if (alreadyOwnedGear)
                    {
                        return ItemActionResult.AlreadyOwned;
                    }

                    outputWeight = Math.Max(0f, outputGear.Weight) * recipe.OutputCount;
                    break;
                case CraftOutputKind.ManaPotion:
                    outputWeight = ItemRules.ManaPotionWeight * recipe.OutputCount;
                    break;
                case CraftOutputKind.Fertilizer:
                    outputWeight = 0f;
                    break;
                default:
                    return ItemActionResult.InvalidItem;
            }

            IReadOnlyList<CraftIngredient> ingredients = recipe.Ingredients;
            for (int i = 0; i < ingredients.Count; i++)
            {
                CraftIngredient ingredient = ingredients[i];
                if (ingredient.Count == 0)
                {
                    continue;
                }

                if (ingredient.Kind == CraftIngredientKind.MonsterPart)
                {
                    if (PartCountOf(context, ingredient.Part) < ingredient.Count)
                    {
                        return ItemActionResult.MissingIngredients;
                    }
                }
                else if (ingredient.Kind == CraftIngredientKind.Rice)
                {
                    if (context.RiceStock < ingredient.Count)
                    {
                        return ItemActionResult.MissingIngredients;
                    }
                }
            }

            if (recipe.OutputKind != CraftOutputKind.Fertilizer
                && context.Weight + outputWeight > context.Capacity + ItemRules.WeightEpsilon)
            {
                return ItemActionResult.Overweight;
            }

            return ItemActionResult.Ok;
        }

        public static string FormatCost(RecipeDefinition recipe)
        {
            if (recipe == null)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            IReadOnlyList<CraftIngredient> ingredients = recipe.Ingredients;
            for (int i = 0; i < ingredients.Count; i++)
            {
                CraftIngredient ingredient = ingredients[i];
                if (ingredient.Kind == CraftIngredientKind.None || ingredient.Count == 0)
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.Append(" + ");
                }

                if (ingredient.Kind == CraftIngredientKind.MonsterPart)
                {
                    sb.Append(MonsterRules.PartDisplayName(ingredient.Part));
                }
                else
                {
                    sb.Append(RiceLabel);
                }

                sb.Append(" x");
                sb.Append(ingredient.Count.ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        public static string FormatOutput(RecipeDefinition recipe, ItemDefinition outputGear)
        {
            if (recipe == null)
            {
                return string.Empty;
            }

            string label;
            switch (recipe.OutputKind)
            {
                case CraftOutputKind.Gear:
                    label = outputGear != null ? outputGear.DisplayName : recipe.OutputItemId;
                    break;
                case CraftOutputKind.Fertilizer:
                    label = "Fertilizer";
                    break;
                case CraftOutputKind.ManaPotion:
                    label = "Mana Potion";
                    break;
                default:
                    return string.Empty;
            }

            return string.Format(CultureInfo.InvariantCulture, "{0} x{1}", label, recipe.OutputCount);
        }

        public static string FormatRecipeRow(
            RecipeDefinition recipe,
            CraftContext context,
            ItemDefinition outputGear,
            bool alreadyOwnedGear)
        {
            if (recipe == null)
            {
                return string.Empty;
            }

            ItemActionResult status = CheckCraft(recipe, context, outputGear, alreadyOwnedGear, out float outputWeight);
            switch (status)
            {
                case ItemActionResult.Ok:
                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} ({1} -> {2})",
                        recipe.DisplayName,
                        FormatCost(recipe),
                        FormatOutput(recipe, outputGear));
                case ItemActionResult.AlreadyOwned:
                    return string.Format(CultureInfo.InvariantCulture, "{0}: Already owned", recipe.DisplayName);
                case ItemActionResult.MissingIngredients:
                    return string.Format(CultureInfo.InvariantCulture, "{0}: Need {1}", recipe.DisplayName, FormatCost(recipe));
                case ItemActionResult.Overweight:
                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}: Too heavy (carry {1:0.0}/{2:0.0})",
                        recipe.DisplayName,
                        context.Weight + outputWeight,
                        context.Capacity);
                case ItemActionResult.GameOver:
                    return ItemRules.GameOverShopText;
                default:
                    return string.Format(CultureInfo.InvariantCulture, "{0}: -", recipe.DisplayName);
            }
        }

        public static string FormatInventoryLine(CraftContext context)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "Parts: Gel {0}  Feather {1}  Shell {2}  Shard {3}  |  Rice {4}  |  Weight {5:0.0}/{6:0.0}",
                PartCountOf(context, MonsterPartKind.ManaSlimeGel),
                PartCountOf(context, MonsterPartKind.StormFeather),
                PartCountOf(context, MonsterPartKind.WaterCrabShell),
                PartCountOf(context, MonsterPartKind.WardenCrownShard),
                context.RiceStock,
                context.Weight,
                context.Capacity);
        }

        private static int PartCountOf(CraftContext context, MonsterPartKind kind)
        {
            if (kind == MonsterPartKind.None || context.PartCounts == null)
            {
                return 0;
            }

            int index = (int)kind;
            if (index < 0 || index >= context.PartCounts.Length)
            {
                return 0;
            }

            return context.PartCounts[index];
        }
    }
}
