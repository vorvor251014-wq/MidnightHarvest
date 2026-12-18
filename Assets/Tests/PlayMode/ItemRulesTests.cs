using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class ItemRulesTests
    {
        private static ItemDefinition MakeItem(string id, string name, ItemRarity rarity, ItemType type, ItemEffectKind effect,
            float weight, float manaCost, float radius = 0f, float interval = 0f, float manaRegenBonus = 0f, int price = 0)
        {
            ItemDefinition item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.Configure(id, name, "desc", rarity, type, effect, weight, manaCost, radius, interval, manaRegenBonus, price, "pros", "cons");
            return item;
        }

        [Test]
        public void Defaults_MatchDesignNumbers()
        {
            Assert.AreEqual(100f, ItemRules.MaxMana);
            Assert.AreEqual(2f, ItemRules.ManaRegenPerSecond);
            Assert.AreEqual(40f, ItemRules.ManaPotionRestore);
            Assert.AreEqual(0.5f, ItemRules.ManaPotionWeight);
            Assert.AreEqual(10, ItemRules.ManaPotionPrice);
            Assert.AreEqual(100f, ItemRules.MaxStamina);
            Assert.AreEqual(10f, ItemRules.SprintStaminaPerSecond);
            Assert.AreEqual(12f, ItemRules.JumpStaminaCost);
            Assert.AreEqual(6f, ItemRules.StaminaRegenPerSecond);
            Assert.AreEqual(1f, ItemRules.StaminaRegenDelaySeconds);
            Assert.AreEqual(0.75f, ItemRules.WeightDrainPenalty);
            Assert.AreEqual(10f, ItemRules.BaseCapacity);
            Assert.AreEqual(5f, ItemRules.BagUpgradeCapacity);
            Assert.AreEqual(3, ItemRules.MaxBagLevel);
            Assert.AreEqual(25, ItemRules.BagUpgradePrice);
            Assert.AreEqual(EconomyRules.InteractRange, ItemRules.InteractRange, 0.0001f);
            Assert.AreEqual("Shop closed - game over", ItemRules.GameOverShopText);
        }

        [Test]
        public void CapacityFor_ScalesWithBagLevel_AndClamps()
        {
            Assert.AreEqual(10f, ItemRules.CapacityFor(-1), 0.0001f);
            Assert.AreEqual(10f, ItemRules.CapacityFor(0), 0.0001f);
            Assert.AreEqual(15f, ItemRules.CapacityFor(1), 0.0001f);
            Assert.AreEqual(20f, ItemRules.CapacityFor(2), 0.0001f);
            Assert.AreEqual(25f, ItemRules.CapacityFor(3), 0.0001f);
            Assert.AreEqual(25f, ItemRules.CapacityFor(4), 0.0001f);
        }

        [Test]
        public void LoadMultiplier_AndDrain_IncreaseWithWeight()
        {
            Assert.AreEqual(1f, ItemRules.LoadMultiplier(0f, 10f), 0.0001f);
            Assert.AreEqual(1.375f, ItemRules.LoadMultiplier(5f, 10f), 0.0001f);
            Assert.AreEqual(1.75f, ItemRules.LoadMultiplier(10f, 10f), 0.0001f);
            Assert.AreEqual(1.75f, ItemRules.LoadMultiplier(15f, 10f), 0.0001f);
            Assert.AreEqual(1f, ItemRules.LoadMultiplier(0f, 0f), 0.0001f);
            Assert.AreEqual(1.75f, ItemRules.LoadMultiplier(5f, 0f), 0.0001f);
            Assert.AreEqual(10f, ItemRules.SprintDrainPerSecond(0f, 10f), 0.0001f);
            Assert.AreEqual(13.75f, ItemRules.SprintDrainPerSecond(5f, 10f), 0.0001f);
            Assert.AreEqual(17.5f, ItemRules.SprintDrainPerSecond(10f, 10f), 0.0001f);
            Assert.AreEqual(12f, ItemRules.JumpDrainFor(0f, 10f), 0.0001f);
            Assert.AreEqual(16.5f, ItemRules.JumpDrainFor(5f, 10f), 0.0001f);
            Assert.AreEqual(21f, ItemRules.JumpDrainFor(10f, 10f), 0.0001f);
        }

        [Test]
        public void SprintAndJumpStamina_NeverGoNegative_AndIgnoreNegativeDt()
        {
            Assert.AreEqual(0f, ItemRules.DrainSprint(1f, 1f, 0f, 10f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.DrainSprint(0f, 0.5f, 5f, 10f), 0.0001f);
            Assert.AreEqual(50f, ItemRules.DrainSprint(50f, -1f, 0f, 10f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.SpendJump(5f, 0f, 10f), 0.0001f);
            Assert.AreEqual(8f, ItemRules.SpendJump(20f, 0f, 10f), 0.0001f);
            Assert.AreEqual(100f, ItemRules.RegenStamina(99f, 100f, 1f), 0.0001f);
            Assert.AreEqual(100f, ItemRules.RegenStamina(100f, 100f, 1f), 0.0001f);
            Assert.AreEqual(50f, ItemRules.RegenStamina(50f, 100f, -1f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.RegenStamina(50f, 0f, 1f), 0.0001f);
        }

        [Test]
        public void CanSprint_And_CanJump_UseReplicatedStamina()
        {
            Assert.IsTrue(ItemRules.CanSprint(0.01f));
            Assert.IsFalse(ItemRules.CanSprint(0f));
            Assert.IsFalse(ItemRules.CanSprint(-1f));
            Assert.IsTrue(ItemRules.CanJump(12f, 0f, 10f));
            Assert.IsFalse(ItemRules.CanJump(11.9f, 0f, 10f));
            Assert.IsTrue(ItemRules.CanJump(21f, 10f, 10f));
            Assert.IsFalse(ItemRules.CanJump(20.9f, 10f, 10f));
        }

        [Test]
        public void ManaRegen_UsesBonusAndClamps()
        {
            Assert.AreEqual(2f, ItemRules.NextMana(0f, 100f, 1f, 0f), 0.0001f);
            Assert.AreEqual(100f, ItemRules.NextMana(99.5f, 100f, 1f, 0f), 0.0001f);
            Assert.AreEqual(52.5f, ItemRules.NextMana(50f, 100f, 1f, 0.5f), 0.0001f);
            Assert.AreEqual(100f, ItemRules.NextMana(100f, 100f, 5f, 2f), 0.0001f);
            Assert.AreEqual(2f, ItemRules.NextMana(-10f, 100f, 1f, 0f), 0.0001f);
            Assert.AreEqual(50f, ItemRules.NextMana(50f, 100f, 0f, 0f), 0.0001f);
            Assert.AreEqual(52f, ItemRules.NextMana(50f, 100f, 1f, -5f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.NextMana(50f, 0f, 1f, 0f), 0.0001f);
        }

        [Test]
        public void ManaPotion_RestoresAndValidates()
        {
            Assert.AreEqual(50f, ItemRules.NextManaAfterPotion(10f, 100f), 0.0001f);
            Assert.AreEqual(100f, ItemRules.NextManaAfterPotion(90f, 100f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.NextManaAfterPotion(50f, 0f), 0.0001f);
            Assert.AreEqual(ItemActionResult.NoPotion, ItemRules.CheckPotionUse(0, 10f, 100f));
            Assert.AreEqual(ItemActionResult.ManaFull, ItemRules.CheckPotionUse(1, 100f, 100f));
            Assert.AreEqual(ItemActionResult.ManaFull, ItemRules.CheckPotionUse(1, 99.99995f, 100f));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckPotionUse(1, 99f, 100f));
        }

        [Test]
        public void TotalWeight_CountsItemsAndPotions()
        {
            ItemDefinition staff = MakeItem("storm_staff", "Storm Staff", ItemRarity.Legendary, ItemType.Active, ItemEffectKind.HarvestAll, 8f, 30f, price: 30);
            ItemDefinition ring = MakeItem("mana_root_ring", "Mana Root Ring", ItemRarity.Mythic, ItemType.Passive, ItemEffectKind.WaterNearbyPulse, 1.5f, 8f, 5f, 2f, 0.5f, 45);
            var items = new List<ItemDefinition> { staff, ring, null };
            Assert.AreEqual(11f, ItemRules.TotalWeight(items, 3), 0.0001f);
            Assert.AreEqual(8f, ItemRules.TotalWeight(new List<ItemDefinition> { staff }, -2), 0.0001f);
            Assert.AreEqual(1f, ItemRules.TotalWeight(null, 2), 0.0001f);
            Assert.AreEqual(0f, ItemRules.TotalWeight(null, -1), 0.0001f);
        }

        [Test]
        public void CheckGearPurchase_RespectsRules()
        {
            ItemDefinition staff = MakeItem("storm_staff", "Storm Staff", ItemRarity.Legendary, ItemType.Active, ItemEffectKind.HarvestAll, 8f, 30f, price: 30);
            Assert.AreEqual(ItemActionResult.GameOver, ItemRules.CheckGearPurchase(staff, false, 0f, 10f, 100, true));
            Assert.AreEqual(ItemActionResult.InvalidItem, ItemRules.CheckGearPurchase(null, false, 0f, 10f, 100, false));
            Assert.AreEqual(ItemActionResult.AlreadyOwned, ItemRules.CheckGearPurchase(staff, true, 0f, 10f, 100, false));
            Assert.AreEqual(ItemActionResult.InsufficientFunds, ItemRules.CheckGearPurchase(staff, false, 0f, 10f, 29, false));
            Assert.AreEqual(ItemActionResult.Overweight, ItemRules.CheckGearPurchase(staff, false, 2.5f, 10f, 100, false));
            Assert.AreEqual(ItemActionResult.Overweight, ItemRules.CheckGearPurchase(staff, false, 2.001f, 10f, 100, false));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckGearPurchase(staff, false, 2f, 10f, 30, false));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckGearPurchase(staff, false, 0f, 10f, 100, false));
        }

        [Test]
        public void CheckPotionAndBagUpgrade_RespectRules()
        {
            Assert.AreEqual(ItemActionResult.GameOver, ItemRules.CheckPotionPurchase(0f, 10f, 100, true));
            Assert.AreEqual(ItemActionResult.InsufficientFunds, ItemRules.CheckPotionPurchase(0f, 10f, 9, false));
            Assert.AreEqual(ItemActionResult.Overweight, ItemRules.CheckPotionPurchase(9.8f, 10f, 100, false));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckPotionPurchase(9.5f, 10f, 10, false));
            Assert.AreEqual(ItemActionResult.GameOver, ItemRules.CheckBagUpgradePurchase(0, 100, true));
            Assert.AreEqual(ItemActionResult.MaxBagLevel, ItemRules.CheckBagUpgradePurchase(3, 100, false));
            Assert.AreEqual(ItemActionResult.InsufficientFunds, ItemRules.CheckBagUpgradePurchase(1, 24, false));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckBagUpgradePurchase(2, 25, false));
        }

        [Test]
        public void CheckUseActive_RequiresActiveItemAndMana()
        {
            ItemDefinition staff = MakeItem("storm_staff", "Storm Staff", ItemRarity.Legendary, ItemType.Active, ItemEffectKind.HarvestAll, 8f, 30f, price: 30);
            ItemDefinition ring = MakeItem("mana_root_ring", "Mana Root Ring", ItemRarity.Mythic, ItemType.Passive, ItemEffectKind.WaterNearbyPulse, 1.5f, 8f, 5f, 2f, 0.5f, 45);
            Assert.AreEqual(ItemActionResult.NoSelection, ItemRules.CheckUseActive(null, 100f));
            Assert.AreEqual(ItemActionResult.NotActive, ItemRules.CheckUseActive(ring, 100f));
            Assert.AreEqual(ItemActionResult.NoMana, ItemRules.CheckUseActive(staff, 29.9f));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckUseActive(staff, 30f));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckUseActive(staff, 100f));
        }

        [Test]
        public void ResolveShopPrompt_FormatsTexts()
        {
            ItemDefinition staff = MakeItem("storm_staff", "Storm Staff", ItemRarity.Legendary, ItemType.Active, ItemEffectKind.HarvestAll, 8f, 30f, price: 30);

            Assert.IsFalse(ItemRules.ResolveShopPrompt(ShopOfferKind.None, "", null, 40, false, 0f, 10f, false, 0).HasTarget);
            Assert.IsFalse(ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "missing", null, 40, false, 0f, 10f, false, 0).HasTarget);

            ShopPrompt ok = ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "storm_staff", staff, 40, false, 0f, 10f, false, 0);
            Assert.IsTrue(ok.HasTarget);
            Assert.IsTrue(ok.IsActionable);
            Assert.AreEqual(ShopOfferKind.Gear, ok.OfferKind);
            Assert.AreEqual("storm_staff", ok.ItemId);
            Assert.AreEqual(ItemActionResult.Ok, ok.Status);
            Assert.AreEqual("Storm Staff (Legendary): [E] Buy (30) 8.0 kg", ok.Text);

            ShopPrompt owned = ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "storm_staff", staff, 40, false, 8f, 10f, true, 0);
            Assert.IsFalse(owned.IsActionable);
            Assert.AreEqual(ItemActionResult.AlreadyOwned, owned.Status);
            Assert.AreEqual("Storm Staff: Already owned", owned.Text);

            ShopPrompt poor = ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "storm_staff", staff, 29, false, 0f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, poor.Status);
            Assert.AreEqual("Storm Staff: Not enough money (need 30)", poor.Text);

            ShopPrompt heavy = ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "storm_staff", staff, 40, false, 2.5f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.Overweight, heavy.Status);
            Assert.AreEqual("Storm Staff: Too heavy (8.0 kg, carry 10.5/10.0)", heavy.Text);

            ShopPrompt over = ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "storm_staff", staff, 100, true, 0f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.GameOver, over.Status);
            Assert.AreEqual("Shop closed - game over", over.Text);

            ShopPrompt potionOk = ItemRules.ResolveShopPrompt(ShopOfferKind.ManaPotion, "", null, 40, false, 0f, 10f, false, 0);
            Assert.AreEqual("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)", potionOk.Text);
            ShopPrompt potionPoor = ItemRules.ResolveShopPrompt(ShopOfferKind.ManaPotion, "", null, 9, false, 0f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, potionPoor.Status);
            Assert.AreEqual("Mana potion: Not enough money (need 10)", potionPoor.Text);
            ShopPrompt potionHeavy = ItemRules.ResolveShopPrompt(ShopOfferKind.ManaPotion, "", null, 40, false, 9.8f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.Overweight, potionHeavy.Status);
            Assert.AreEqual("Mana potion: Too heavy (carry 10.3/10.0)", potionHeavy.Text);
            ShopPrompt potionOver = ItemRules.ResolveShopPrompt(ShopOfferKind.ManaPotion, "", null, 100, true, 0f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.GameOver, potionOver.Status);

            ShopPrompt bagOk = ItemRules.ResolveShopPrompt(ShopOfferKind.BagUpgrade, "", null, 25, false, 0f, 10f, false, 0);
            Assert.AreEqual("Bag upgrade Lv 0 -> 1: [E] Buy (25) (+5.0 kg)", bagOk.Text);
            ShopPrompt bagMax = ItemRules.ResolveShopPrompt(ShopOfferKind.BagUpgrade, "", null, 100, false, 0f, 25f, false, 3);
            Assert.AreEqual(ItemActionResult.MaxBagLevel, bagMax.Status);
            Assert.AreEqual("Bag: Max level", bagMax.Text);
            ShopPrompt bagPoor = ItemRules.ResolveShopPrompt(ShopOfferKind.BagUpgrade, "", null, 24, false, 0f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, bagPoor.Status);
            Assert.AreEqual("Bag upgrade: Not enough money (need 25)", bagPoor.Text);
        }

        [Test]
        public void FormatLines_AndActionHint()
        {
            ItemDefinition staff = MakeItem("storm_staff", "Storm Staff", ItemRarity.Legendary, ItemType.Active, ItemEffectKind.HarvestAll, 8f, 30f, price: 30);
            ItemDefinition ring = MakeItem("mana_root_ring", "Mana Root Ring", ItemRarity.Mythic, ItemType.Passive, ItemEffectKind.WaterNearbyPulse, 1.5f, 8f, 5f, 2f, 0.5f, 45);
            Assert.AreEqual("Mana: 45/100", ItemRules.FormatManaLine(45.4f, 100f));
            Assert.AreEqual("Stamina: 100/100", ItemRules.FormatStaminaLine(99.6f, 100f));
            Assert.AreEqual("Weight: 8.5/10.0", ItemRules.FormatWeightLine(8.5f, 10f));
            Assert.AreEqual("Hand: (none)", ItemRules.FormatHandLine(null));
            Assert.AreEqual("Hand: Storm Staff", ItemRules.FormatHandLine(staff));
            Assert.AreEqual("Potions: 0", ItemRules.FormatPotionsLine(0));
            Assert.AreEqual("Potions: 3", ItemRules.FormatPotionsLine(3));
            Assert.AreEqual("Potions: 0", ItemRules.FormatPotionsLine(-2));
            Assert.AreEqual("No items", ItemRules.FormatActionHint(null, 100f, 0));
            Assert.AreEqual("No items  [G] Drink potion", ItemRules.FormatActionHint(null, 100f, 2));
            Assert.AreEqual("Mana Root Ring (passive)  [Q] Next  [T] Drop", ItemRules.FormatActionHint(ring, 100f, 0));
            Assert.AreEqual("Storm Staff: [F] Use (30 mana)  [Q] Next  [T] Drop", ItemRules.FormatActionHint(staff, 100f, 0));
            Assert.AreEqual("Storm Staff: Not enough mana (need 30)  [Q] Next  [T] Drop", ItemRules.FormatActionHint(staff, 29.9f, 0));
            Assert.AreEqual("Storm Staff: [F] Use (30 mana)  [Q] Next  [T] Drop  [G] Drink potion", ItemRules.FormatActionHint(staff, 100f, 1));
        }
    }
}
