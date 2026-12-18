using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Static catalog of all MonsterDefinition assets under Resources/Monsters, sorted by Id
    /// (ordinal), mirroring ItemDatabase. Lookup by MonsterKind is used by monsters and HUD.
    /// </summary>
    public static class MonsterDatabase
    {
        public const string ResourcesFolder = "Monsters";

        private static List<MonsterDefinition> _all;
        private static Dictionary<string, MonsterDefinition> _byId;

        public static IReadOnlyList<MonsterDefinition> All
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

        public static MonsterDefinition Find(MonsterKind kind)
        {
            if (kind == MonsterKind.None)
            {
                return null;
            }

            EnsureLoaded();
            for (int i = 0; i < _all.Count; i++)
            {
                if (_all[i].Kind == kind)
                {
                    return _all[i];
                }
            }

            return null;
        }

        public static MonsterDefinition FindById(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            EnsureLoaded();
            return _byId.TryGetValue(id, out MonsterDefinition def) ? def : null;
        }

        public static MonsterDefinition FindByIndex(int index)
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
            return _byId.TryGetValue(id, out MonsterDefinition def) ? _all.IndexOf(def) : -1;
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

            var loaded = new List<MonsterDefinition>();
            MonsterDefinition[] assets = Resources.LoadAll<MonsterDefinition>(ResourcesFolder);
            for (int i = 0; i < assets.Length; i++)
            {
                MonsterDefinition asset = assets[i];
                if (asset == null || string.IsNullOrEmpty(asset.Id))
                {
                    continue;
                }

                loaded.Add(asset);
            }

            loaded.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            var byId = new Dictionary<string, MonsterDefinition>(StringComparer.Ordinal);
            var unique = new List<MonsterDefinition>(loaded.Count);
            for (int i = 0; i < loaded.Count; i++)
            {
                MonsterDefinition def = loaded[i];
                if (byId.ContainsKey(def.Id))
                {
                    continue;
                }

                byId.Add(def.Id, def);
                unique.Add(def);
            }

            _all = unique;
            _byId = byId;
        }
    }
}
