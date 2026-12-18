using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Static catalog of all RecipeDefinition assets under Resources/Crafting/Recipes, sorted by
    /// Id (ordinal). The sorted position is the stable recipe index sent through RPCs, so the
    /// server and every client of the same build agree on recipe ids without string serialization.
    /// </summary>
    public static class RecipeDatabase
    {
        public const string ResourcesFolder = "Crafting/Recipes";

        private static List<RecipeDefinition> _all;
        private static Dictionary<string, RecipeDefinition> _byId;

        public static IReadOnlyList<RecipeDefinition> All
        {
            get
            {
                EnsureLoaded();
                return _all;
            }
        }

        public static int Count
        {
            get
            {
                EnsureLoaded();
                return _all.Count;
            }
        }

        public static RecipeDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            EnsureLoaded();
            return _byId.TryGetValue(id, out RecipeDefinition recipe) ? recipe : null;
        }

        public static RecipeDefinition FindByIndex(int index)
        {
            EnsureLoaded();
            if (index < 0 || index >= _all.Count)
            {
                return null;
            }

            return _all[index];
        }

        public static int IndexOf(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return -1;
            }

            EnsureLoaded();
            return _byId.TryGetValue(id, out RecipeDefinition recipe) ? _all.IndexOf(recipe) : -1;
        }

        public static void Reload()
        {
            _all = null;
            _byId = null;
        }

        private static void EnsureLoaded()
        {
            if (_all != null)
            {
                return;
            }

            var loaded = new List<RecipeDefinition>();
            RecipeDefinition[] assets = Resources.LoadAll<RecipeDefinition>(ResourcesFolder);
            for (int i = 0; i < assets.Length; i++)
            {
                RecipeDefinition asset = assets[i];
                if (asset == null || string.IsNullOrEmpty(asset.Id))
                {
                    continue;
                }

                loaded.Add(asset);
            }

            loaded.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            var byId = new Dictionary<string, RecipeDefinition>(StringComparer.Ordinal);
            var unique = new List<RecipeDefinition>(loaded.Count);
            for (int i = 0; i < loaded.Count; i++)
            {
                RecipeDefinition recipe = loaded[i];
                if (byId.ContainsKey(recipe.Id))
                {
                    continue;
                }

                byId.Add(recipe.Id, recipe);
                unique.Add(recipe);
            }

            _all = unique;
            _byId = byId;
        }
    }
}
