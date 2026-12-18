using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the greybox item catalog for Midnight Harvest (Plan 5): three ItemDefinition assets
    /// under Assets/Resources/Items (Water Sprayer — Common, Storm Staff — Legendary, Mana Root
    /// Ring — Mythic). Safe to run again.
    /// </summary>
    public static class ItemCatalogBuilder
    {
        public const string ItemsDir = "Assets/Resources/Items";
        public const string WaterSprayerId = "water_sprayer";
        public const string StormStaffId = "storm_staff";
        public const string ManaRootRingId = "mana_root_ring";
        public const string WaterSprayerPath = ItemsDir + "/water_sprayer.asset";
        public const string StormStaffPath = ItemsDir + "/storm_staff.asset";
        public const string ManaRootRingPath = ItemsDir + "/mana_root_ring.asset";

        [MenuItem("ChromaDemo/Items/Rebuild Item Catalog")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static ItemDefinition[] Build()
        {
            Directory.CreateDirectory(ItemsDir);
            AssetDatabase.Refresh();

            ItemDefinition sprayer = CreateOrUpdate(
                WaterSprayerPath,
                WaterSprayerId,
                "Water Sprayer",
                "Sprays a wide jet of water over every seeded plot on the farm.",
                ItemRarity.Common,
                ItemType.Active,
                ItemEffectKind.WaterAll,
                3f,
                20f,
                0f,
                0f,
                0f,
                20,
                "Waters every seeded plot at once.",
                "Costs 20 mana; 3 kg.");

            ItemDefinition staff = CreateOrUpdate(
                StormStaffPath,
                StormStaffId,
                "Storm Staff",
                "Calls a storm that harvests every ripe plot on the farm in one sweep.",
                ItemRarity.Legendary,
                ItemType.Active,
                ItemEffectKind.HarvestAll,
                8f,
                30f,
                0f,
                0f,
                0f,
                30,
                "Harvests every ripe plot at once.",
                "Heavy (8 kg) so stamina drains faster; costs 30 mana.");

            ItemDefinition ring = CreateOrUpdate(
                ManaRootRingPath,
                ManaRootRingId,
                "Mana Root Ring",
                "Water roots pulse around the wearer, slowly watering seeded plots and draining mana.",
                ItemRarity.Mythic,
                ItemType.Passive,
                ItemEffectKind.WaterNearbyPulse,
                1.5f,
                8f,
                5f,
                2f,
                0.5f,
                45,
                "Automatically waters nearby seeded plots while carried; +0.5 mana/s.",
                "Drains 8 mana every 2 s while it waters; 1.5 kg.");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ItemCatalogBuilder] Built " + ItemsDir);
            return new[] { sprayer, staff, ring };
        }

        private static ItemDefinition CreateOrUpdate(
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
    }
}
