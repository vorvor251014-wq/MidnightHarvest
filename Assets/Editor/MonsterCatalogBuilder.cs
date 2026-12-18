using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the greybox monster catalog for Midnight Harvest (Plan 7): four MonsterDefinition
    /// assets under Assets/Resources/Monsters (Mana Slime, Storm Bird, Water Crab, Royal Warden).
    /// Safe to run again.
    /// </summary>
    public static class MonsterCatalogBuilder
    {
        public const string MonstersDir = "Assets/Resources/Monsters";
        public const string ManaSlimePath = MonstersDir + "/mana_slime.asset";
        public const string StormBirdPath = MonstersDir + "/storm_bird.asset";
        public const string WaterCrabPath = MonstersDir + "/water_crab.asset";
        public const string RoyalWardenPath = MonstersDir + "/royal_warden.asset";

        [MenuItem("ChromaDemo/Combat/Rebuild Monster Catalog")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static MonsterDefinition[] Build()
        {
            Directory.CreateDirectory(MonstersDir);
            AssetDatabase.Refresh();

            MonsterDefinition slime = CreateOrUpdate(
                ManaSlimePath,
                "mana_slime",
                "Mana Slime",
                "A mana-fed slime. Its bite drains mana from the victim.",
                MonsterKind.ManaSlime,
                MonsterSkillKind.ManaBite,
                10f, 2f,
                6f, 1f,
                1.8f, 1.8f, 1.4f, 0.25f,
                6f, 5.5f,
                MonsterPartKind.ManaSlimeGel, 1, 2, 1f);

            MonsterDefinition bird = CreateOrUpdate(
                StormBirdPath,
                "storm_bird",
                "Storm Bird",
                "A storm-touched bird that fires gust bolts from range.",
                MonsterKind.StormBird,
                MonsterSkillKind.GustBolt,
                8f, 2f,
                5f, 1f,
                3.6f, 7f, 2f, 0.45f,
                6.5f, 5.5f,
                MonsterPartKind.StormFeather, 1, 1, 0.75f);

            MonsterDefinition crab = CreateOrUpdate(
                WaterCrabPath,
                "water_crab",
                "Water Crab",
                "An armored crab that sprays a cone of water.",
                MonsterKind.WaterCrab,
                MonsterSkillKind.WaterJet,
                14f, 3f,
                7f, 1f,
                1.6f, 5f, 2.4f, 0.6f,
                6f, 5.5f,
                MonsterPartKind.WaterCrabShell, 1, 2, 0.75f);

            MonsterDefinition boss = CreateOrUpdate(
                RoyalWardenPath,
                "royal_warden",
                "Royal Warden",
                "The cursed warden of the royal altar on floor 5.",
                MonsterKind.RoyalWarden,
                MonsterSkillKind.RoyalSlam,
                120f, 0f,
                10f, 1f,
                2.2f, 2.8f, 2.2f, 0.5f,
                8f, 6.5f,
                MonsterPartKind.WardenCrownShard, 1, 2, 1f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            MonsterDatabase.Reload();
            Debug.Log("[MonsterCatalogBuilder] Built " + MonstersDir);
            return new[] { slime, bird, crab, boss };
        }

        private static MonsterDefinition CreateOrUpdate(
            string path,
            string id,
            string displayName,
            string description,
            MonsterKind kind,
            MonsterSkillKind skill,
            float baseHp,
            float hpPerLevel,
            float baseDamage,
            float damagePerLevel,
            float moveSpeed,
            float attackRange,
            float attackInterval,
            float windup,
            float aggroRange,
            float leashRange,
            MonsterPartKind dropPart,
            int dropMin,
            int dropMax,
            float dropChance)
        {
            MonsterDefinition def = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<MonsterDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }

            def.Configure(
                id,
                displayName,
                description,
                kind,
                skill,
                baseHp,
                hpPerLevel,
                baseDamage,
                damagePerLevel,
                moveSpeed,
                attackRange,
                attackInterval,
                windup,
                aggroRange,
                leashRange,
                dropPart,
                dropMin,
                dropMax,
                dropChance);
            EditorUtility.SetDirty(def);
            return def;
        }
    }
}
