using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Static catalog of all ItemDefinition assets under Resources/Items, sorted by Id (ordinal).
    /// The sorted position is the stable index stored in CarriedItem / sent through RPCs, so the
    /// server and every client of the same build agree on item ids without string serialization.
    /// </summary>
    public static class ItemDatabase
    {
        public const string ResourcesFolder = "Items";
        public const string CraftedResourcesFolder = "CraftedItems";

        private static List<ItemDefinition> _all;
        private static Dictionary<string, ItemDefinition> _byId;

        public static IReadOnlyList<ItemDefinition> All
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

        public static ItemDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            EnsureLoaded();
            return _byId.TryGetValue(id, out ItemDefinition item) ? item : null;
        }

        public static ItemDefinition FindByIndex(int index)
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
            return _byId.TryGetValue(id, out ItemDefinition item) ? _all.IndexOf(item) : -1;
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

            var loaded = new List<ItemDefinition>();
            ItemDefinition[] assets = Resources.LoadAll<ItemDefinition>(ResourcesFolder);
            for (int i = 0; i < assets.Length; i++)
            {
                ItemDefinition asset = assets[i];
                if (asset == null || string.IsNullOrEmpty(asset.Id))
                {
                    continue;
                }

                loaded.Add(asset);
            }

            // Plan 8: crafted monster-skill items live in their own Resources folder so the
            // starter item assets under Resources/Items stay untouched.
            ItemDefinition[] crafted = Resources.LoadAll<ItemDefinition>(CraftedResourcesFolder);
            for (int i = 0; i < crafted.Length; i++)
            {
                ItemDefinition asset = crafted[i];
                if (asset == null || string.IsNullOrEmpty(asset.Id))
                {
                    continue;
                }

                loaded.Add(asset);
            }

            loaded.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            var byId = new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);
            var unique = new List<ItemDefinition>(loaded.Count);
            for (int i = 0; i < loaded.Count; i++)
            {
                ItemDefinition item = loaded[i];
                if (byId.ContainsKey(item.Id))
                {
                    continue;
                }

                byId.Add(item.Id, item);
                unique.Add(item);
            }

            _all = unique;
            _byId = byId;
        }
    }
}
