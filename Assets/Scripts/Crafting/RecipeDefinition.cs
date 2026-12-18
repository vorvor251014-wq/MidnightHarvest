using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Data-driven definition of one workbench recipe (Midnight Harvest — Plan 8). Lives in
    /// Assets/Resources/Crafting/Recipes/*.asset so recipes are data, not code. Rules stay in
    /// CraftRules.
    /// </summary>
    [CreateAssetMenu(menuName = "ChromaDemo/Recipe Definition", fileName = "Recipe")]
    public sealed class RecipeDefinition : ScriptableObject
    {
        [SerializeField] private string id = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private string description = string.Empty;
        [SerializeField] private CraftOutputKind outputKind = CraftOutputKind.None;
        [SerializeField] private string outputItemId = string.Empty;
        [SerializeField] private int outputCount = 1;
        [SerializeField] private CraftIngredient[] ingredients = new CraftIngredient[0];

        public string Id => id;

        public string DisplayName => displayName;

        public string Description => description;

        public CraftOutputKind OutputKind => outputKind;

        public string OutputItemId => outputItemId;

        public int OutputCount => outputCount;

        public IReadOnlyList<CraftIngredient> Ingredients => ingredients;

        public int RequiredCount(CraftIngredientKind kind, MonsterPartKind part)
        {
            int total = 0;
            for (int i = 0; i < ingredients.Length; i++)
            {
                CraftIngredient ingredient = ingredients[i];
                if (ingredient.Kind != kind)
                {
                    continue;
                }

                if (kind == CraftIngredientKind.MonsterPart && ingredient.Part != part)
                {
                    continue;
                }

                total += ingredient.Count;
            }

            return total;
        }

        public bool HasIngredient(CraftIngredientKind kind, int minCount = 1)
        {
            return RequiredCount(kind, MonsterPartKind.None) >= Math.Max(1, minCount);
        }

        public void Configure(
            string newId,
            string newDisplayName,
            string newDescription,
            CraftOutputKind newOutputKind,
            string newOutputItemId,
            int newOutputCount,
            CraftIngredient[] newIngredients)
        {
            id = newId ?? string.Empty;
            displayName = newDisplayName ?? string.Empty;
            description = newDescription ?? string.Empty;
            outputKind = newOutputKind;
            outputItemId = newOutputKind == CraftOutputKind.Gear ? (newOutputItemId ?? string.Empty) : string.Empty;
            outputCount = Math.Max(1, newOutputCount);

            if (newIngredients == null)
            {
                ingredients = new CraftIngredient[0];
                return;
            }

            var kept = new List<CraftIngredient>(newIngredients.Length);
            for (int i = 0; i < newIngredients.Length; i++)
            {
                CraftIngredient ingredient = newIngredients[i];
                if (ingredient.Kind == CraftIngredientKind.None || ingredient.Count == 0)
                {
                    continue;
                }

                if (ingredient.Kind == CraftIngredientKind.MonsterPart && ingredient.Part == MonsterPartKind.None)
                {
                    continue;
                }

                kept.Add(ingredient);
            }

            ingredients = kept.ToArray();
        }
    }
}
