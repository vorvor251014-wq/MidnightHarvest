using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class ItemCatalogTests
    {
        [Test]
        public void StarterItems_ExistInResources_WithExpectedData()
        {
            ItemDatabase.Reload();
            ItemDefinition sprayer = ItemDatabase.Find("water_sprayer");
            ItemDefinition staff = ItemDatabase.Find("storm_staff");
            ItemDefinition ring = ItemDatabase.Find("mana_root_ring");
            Assert.IsNotNull(sprayer, "Missing Resources/Items water_sprayer asset (run ChromaDemo/Items/Rebuild Item Catalog).");
            Assert.IsNotNull(staff, "Missing Resources/Items storm_staff asset (run ChromaDemo/Items/Rebuild Item Catalog).");
            Assert.IsNotNull(ring, "Missing Resources/Items mana_root_ring asset (run ChromaDemo/Items/Rebuild Item Catalog).");

            Assert.AreEqual("Water Sprayer", sprayer.DisplayName);
            Assert.AreEqual(ItemRarity.Common, sprayer.Rarity);
            Assert.AreEqual(ItemType.Active, sprayer.Type);
            Assert.AreEqual(ItemEffectKind.WaterAll, sprayer.Effect);
            Assert.AreEqual(3f, sprayer.Weight, 0.0001f);
            Assert.AreEqual(20f, sprayer.ManaCost, 0.0001f);
            Assert.AreEqual(0f, sprayer.Radius, 0.0001f);
            Assert.AreEqual(0f, sprayer.Interval, 0.0001f);
            Assert.AreEqual(0f, sprayer.ManaRegenBonus, 0.0001f);
            Assert.AreEqual(20, sprayer.Price);

            Assert.AreEqual("Storm Staff", staff.DisplayName);
            Assert.AreEqual(ItemRarity.Legendary, staff.Rarity);
            Assert.AreEqual(ItemType.Active, staff.Type);
            Assert.AreEqual(ItemEffectKind.HarvestAll, staff.Effect);
            Assert.AreEqual(8f, staff.Weight, 0.0001f);
            Assert.AreEqual(30f, staff.ManaCost, 0.0001f);
            Assert.AreEqual(30, staff.Price);

            Assert.AreEqual("Mana Root Ring", ring.DisplayName);
            Assert.AreEqual(ItemRarity.Mythic, ring.Rarity);
            Assert.AreEqual(ItemType.Passive, ring.Type);
            Assert.AreEqual(ItemEffectKind.WaterNearbyPulse, ring.Effect);
            Assert.AreEqual(1.5f, ring.Weight, 0.0001f);
            Assert.AreEqual(8f, ring.ManaCost, 0.0001f);
            Assert.AreEqual(5f, ring.Radius, 0.0001f);
            Assert.AreEqual(2f, ring.Interval, 0.0001f);
            Assert.AreEqual(0.5f, ring.ManaRegenBonus, 0.0001f);
            Assert.AreEqual(45, ring.Price);

            Assert.IsFalse(string.IsNullOrEmpty(sprayer.Description));
            Assert.IsFalse(string.IsNullOrEmpty(sprayer.Pros));
            Assert.IsFalse(string.IsNullOrEmpty(sprayer.Cons));
            Assert.IsFalse(string.IsNullOrEmpty(staff.Description));
            Assert.IsFalse(string.IsNullOrEmpty(staff.Pros));
            Assert.IsFalse(string.IsNullOrEmpty(staff.Cons));
            Assert.IsFalse(string.IsNullOrEmpty(ring.Description));
            Assert.IsFalse(string.IsNullOrEmpty(ring.Pros));
            Assert.IsFalse(string.IsNullOrEmpty(ring.Cons));

            Assert.GreaterOrEqual(ItemDatabase.Count, 3);
            Assert.IsNull(ItemDatabase.Find("missing_item"));
            Assert.IsNull(ItemDatabase.Find(""));
            Assert.IsNull(ItemDatabase.Find(null));
            Assert.IsNull(ItemDatabase.FindByIndex(-1));
            Assert.IsNull(ItemDatabase.FindByIndex(ItemDatabase.Count));
            int index = ItemDatabase.IndexOf("storm_staff");
            Assert.GreaterOrEqual(index, 0);
            Assert.AreSame(staff, ItemDatabase.FindByIndex(index));
            Assert.AreEqual(-1, ItemDatabase.IndexOf("missing_item"));
        }

        [Test]
        public void Definition_ConfigureStoresValues_AndClampsNegatives()
        {
            ItemDefinition item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.Configure("test_id", "Test Item", "desc", ItemRarity.Common, ItemType.Active, ItemEffectKind.WaterAll,
                -2f, -3f, -1f, -4f, -0.5f, -9, null, null);
            Assert.AreEqual("test_id", item.Id);
            Assert.AreEqual("Test Item", item.DisplayName);
            Assert.AreEqual("desc", item.Description);
            Assert.AreEqual(ItemRarity.Common, item.Rarity);
            Assert.AreEqual(ItemType.Active, item.Type);
            Assert.AreEqual(ItemEffectKind.WaterAll, item.Effect);
            Assert.AreEqual(0f, item.Weight, 0.0001f);
            Assert.AreEqual(0f, item.ManaCost, 0.0001f);
            Assert.AreEqual(0f, item.Radius, 0.0001f);
            Assert.AreEqual(0f, item.Interval, 0.0001f);
            Assert.AreEqual(0f, item.ManaRegenBonus, 0.0001f);
            Assert.AreEqual(0, item.Price);
            Assert.AreEqual("", item.Pros);
            Assert.AreEqual("", item.Cons);
            Object.DestroyImmediate(item);
        }
    }
}
