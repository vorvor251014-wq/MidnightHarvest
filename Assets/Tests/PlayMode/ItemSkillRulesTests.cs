using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class ItemSkillRulesTests
    {
        [Test]
        public void SkillConstants_ArePinned()
        {
            Assert.AreEqual(6f, ItemRules.StormRadius);
            Assert.AreEqual(3f, ItemRules.StormPushDistance);
            Assert.AreEqual(15f, ItemRules.StormPlayerStaminaDrain);
            Assert.AreEqual(12f, ItemRules.StormMonsterDamage);
            Assert.AreEqual(4f, ItemRules.SprayerRadius);
            Assert.AreEqual(1.5f, ItemRules.SprayerPushDistance);
            Assert.AreEqual(5f, ItemRules.SprayerPlayerStaminaDrain);
            Assert.AreEqual(0.5f, ItemRules.SprayerSlowMultiplier);
            Assert.AreEqual(4f, ItemRules.SprayerSoakSeconds);
            Assert.AreEqual(0.25f, ItemRules.RingRootMultiplier);
            Assert.AreEqual(2f, ItemRules.RingRootSeconds);
            Assert.AreEqual(8f, ItemRules.RingFriendStaminaDrain);
            Assert.AreEqual(20f, ItemRules.ManaSiphonDrain);
            Assert.AreEqual(0.5f, ItemRules.ManaSiphonGainRatio);
            Assert.AreEqual(2.5f, ItemRules.GustPushDistance);
            Assert.AreEqual(10f, ItemRules.GustStaminaDrain);
            Assert.AreEqual(0.0001f, ItemRules.SkillRadiusEpsilon);
            // Plan 5 values unchanged.
            Assert.AreEqual(100f, ItemRules.MaxMana);
            Assert.AreEqual(100f, ItemRules.MaxStamina);
            Assert.AreEqual(40f, ItemRules.ManaPotionRestore);
            Assert.AreEqual(0.5f, ItemRules.ManaPotionWeight);
        }

        [Test]
        public void InSkillRadius_UsesHorizontalDistanceAndEpsilon()
        {
            Assert.IsTrue(ItemRules.InSkillRadius(Vector3.zero, new Vector3(6f, 3f, 0f), ItemRules.StormRadius), "Vertical offset is ignored.");
            Assert.IsTrue(ItemRules.InSkillRadius(Vector3.zero, new Vector3(0f, -2f, 4f), ItemRules.SprayerRadius), "Exact boundary is inside.");
            Assert.IsFalse(ItemRules.InSkillRadius(Vector3.zero, new Vector3(0f, 0f, 4.001f), ItemRules.SprayerRadius));
            Assert.IsTrue(ItemRules.InSkillRadius(new Vector3(1f, 0f, 1f), new Vector3(4f, 0f, 5f), 5f), "3-4-5 boundary.");
            Assert.IsFalse(ItemRules.InSkillRadius(Vector3.zero, Vector3.zero, 0f), "Zero radius hits nothing.");
            Assert.IsFalse(ItemRules.InSkillRadius(Vector3.zero, Vector3.zero, -1f));
        }

        [Test]
        public void PushPosition_PushesAwayFromCaster_WithFallbacks()
        {
            Vector3 pos = ItemRules.PushPosition(Vector3.zero, Vector3.forward, new Vector3(4f, 0.1f, 0f), 3f);
            Assert.AreEqual(7f, pos.x, 0.0001f);
            Assert.AreEqual(0.1f, pos.y, 0.0001f);
            Assert.AreEqual(0f, pos.z, 0.0001f);

            Vector3 diag = ItemRules.PushPosition(Vector3.zero, Vector3.forward, new Vector3(3f, 0f, 4f), 2.5f);
            Assert.AreEqual(4.5f, diag.x, 0.0001f);
            Assert.AreEqual(0f, diag.y, 0.0001f);
            Assert.AreEqual(6f, diag.z, 0.0001f);

            Vector3 stacked = ItemRules.PushPosition(Vector3.zero, Vector3.right, Vector3.zero, 2f);
            Assert.AreEqual(2f, stacked.x, 0.0001f);
            Assert.AreEqual(0f, stacked.z, 0.0001f);

            Vector3 fallback = ItemRules.PushPosition(Vector3.zero, Vector3.zero, Vector3.zero, 2f);
            Assert.AreEqual(0f, fallback.x, 0.0001f);
            Assert.AreEqual(2f, fallback.z, 0.0001f);

            Vector3 unchanged = ItemRules.PushPosition(Vector3.zero, Vector3.forward, new Vector3(1f, 0f, 2f), 0f);
            Assert.AreEqual(new Vector3(1f, 0f, 2f), unchanged);
            Assert.AreEqual(new Vector3(1f, 0f, 2f), ItemRules.PushPosition(Vector3.zero, Vector3.forward, new Vector3(1f, 0f, 2f), -3f));
        }

        [Test]
        public void SiphonGain_And_NewEnumValues_AreAppended()
        {
            Assert.AreEqual((byte)3, (byte)ItemEffectKind.WaterNearbyPulse);
            Assert.AreEqual((byte)4, (byte)ItemEffectKind.ManaSiphon);
            Assert.AreEqual((byte)5, (byte)ItemEffectKind.GustBurst);
            Assert.AreEqual((byte)6, (byte)ItemEffectKind.CompostParts);
            Assert.AreEqual(18, (int)ItemActionResult.ManaFull);
            Assert.AreEqual(19, (int)ItemActionResult.UnknownRecipe);
            Assert.AreEqual(20, (int)ItemActionResult.MissingIngredients);
            Assert.AreEqual(12.5f, ItemRules.SiphonGain(25f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.SiphonGain(0f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.SiphonGain(-4f), 0.0001f);
        }
    }
}
