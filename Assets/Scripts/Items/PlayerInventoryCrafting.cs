using System;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Plan 8 workbench crafting on PlayerInventory: server-authoritative ServerCraft /
    /// ServerCraftByIndex, owner-intent RequestCraft ServerRpc, monster-part consumption and the
    /// client-readable BuildCraftContext used by CraftingHud to preview recipe rows.
    /// </summary>
    public sealed partial class PlayerInventory
    {
        public event Action<ulong, string, ItemActionResult> Crafted;

        public void RequestCraft(string recipeId)
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            int recipeIndex = string.IsNullOrEmpty(recipeId) ? -1 : RecipeDatabase.IndexOf(recipeId);
            RequestCraftServerRpc(recipeIndex);
        }

        [ServerRpc]
        private void RequestCraftServerRpc(int recipeIndex)
        {
            ServerCraftByIndex(recipeIndex);
        }

        public ItemActionResult ServerCraft(string recipeId)
        {
            return ServerCraftByIndex(string.IsNullOrEmpty(recipeId) ? -1 : RecipeDatabase.IndexOf(recipeId));
        }

        public ItemActionResult ServerCraftByIndex(int recipeIndex)
        {
            if (!IsSpawned || !IsServer)
            {
                return ItemActionResult.NotServer;
            }

            RecipeDefinition recipe = RecipeDatabase.FindByIndex(recipeIndex);
            if (recipe == null)
            {
                return ItemActionResult.UnknownRecipe;
            }

            EconomyManager economy = EnsureEconomy();
            bool gameOver = economy != null && economy.IsGameOver;
            if (gameOver)
            {
                Crafted?.Invoke(OwnerClientId, recipe.Id, ItemActionResult.GameOver);
                return ItemActionResult.GameOver;
            }

            FarmManager farm = EnsureFarm();
            bool needsFarm = recipe.OutputKind == CraftOutputKind.Fertilizer || recipe.HasIngredient(CraftIngredientKind.Rice);
            if (needsFarm && (farm == null || !farm.IsSpawned))
            {
                Crafted?.Invoke(OwnerClientId, recipe.Id, ItemActionResult.NoFarm);
                return ItemActionResult.NoFarm;
            }

            ItemDefinition outputGear = recipe.OutputKind == CraftOutputKind.Gear ? ItemDatabase.Find(recipe.OutputItemId) : null;
            bool alreadyOwned = recipe.OutputKind == CraftOutputKind.Gear
                && outputGear != null
                && HasItem(recipe.OutputItemId);
            CraftContext context = BuildCraftContext(farm, false);
            ItemActionResult check = CraftRules.CheckCraft(recipe, context, outputGear, alreadyOwned, out _);
            if (check != ItemActionResult.Ok)
            {
                Crafted?.Invoke(OwnerClientId, recipe.Id, check);
                return check;
            }

            // Validation passed: consume every ingredient, then grant the output.
            for (int i = 0; i < recipe.Ingredients.Count; i++)
            {
                CraftIngredient ingredient = recipe.Ingredients[i];
                if (ingredient.Count == 0)
                {
                    continue;
                }

                if (ingredient.Kind == CraftIngredientKind.MonsterPart)
                {
                    ServerRemoveMonsterPart(ingredient.Part, ingredient.Count);
                }
                else if (ingredient.Kind == CraftIngredientKind.Rice && farm != null)
                {
                    farm.ServerTakeRice(ingredient.Count);
                }
            }

            ItemActionResult grant = ItemActionResult.Ok;
            switch (recipe.OutputKind)
            {
                case CraftOutputKind.Gear:
                {
                    int storedIndex = ItemDatabase.IndexOf(recipe.OutputItemId);
                    if (storedIndex < 0)
                    {
                        grant = ItemActionResult.InvalidItem;
                        break;
                    }

                    _items.Add(new CarriedItem(storedIndex));
                    if (_selectedIndex.Value < 0)
                    {
                        _selectedIndex.Value = _items.Count - 1;
                    }

                    break;
                }
                case CraftOutputKind.ManaPotion:
                    _manaPotions.Value += recipe.OutputCount;
                    break;
                case CraftOutputKind.Fertilizer:
                    if (farm == null || !farm.ServerAddFertilizer(recipe.OutputCount))
                    {
                        grant = ItemActionResult.NoFarm;
                    }

                    break;
            }

            Crafted?.Invoke(OwnerClientId, recipe.Id, grant);
            return grant;
        }

        /// <summary>Server-only: removes up to the carried count of a monster part (never negative).</summary>
        public bool ServerRemoveMonsterPart(MonsterPartKind kind, int count)
        {
            if (!IsSpawned || !IsServer || kind == MonsterPartKind.None || count <= 0)
            {
                return false;
            }

            for (int i = 0; i < _parts.Count; i++)
            {
                if (_parts[i].PartKind != kind)
                {
                    continue;
                }

                int have = _parts[i].Count;
                if (have < count)
                {
                    return false;
                }

                int remaining = have - count;
                if (remaining <= 0)
                {
                    _parts.RemoveAt(i);
                }
                else
                {
                    _parts[i] = new CarriedMonsterPart(kind, remaining);
                }

                return true;
            }

            return false;
        }

        /// <summary>
        /// Snapshots replicated inventory state for craft validation/preview. Safe on clients.
        /// </summary>
        public CraftContext BuildCraftContext(FarmManager farm, bool gameOver)
        {
            var counts = new int[CraftContext.PartKindCount];
            for (int k = 1; k < counts.Length; k++)
            {
                counts[k] = CountOfPart((MonsterPartKind)k);
            }

            return new CraftContext
            {
                PartCounts = counts,
                RiceStock = farm != null && farm.IsSpawned ? farm.RiceStock : 0,
                Weight = Weight,
                Capacity = Capacity,
                GameOver = gameOver,
            };
        }
    }
}
