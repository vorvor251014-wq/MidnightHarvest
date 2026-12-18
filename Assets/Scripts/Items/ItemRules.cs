using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Central item, mana, weight and stamina rules for Midnight Harvest (Plan 5). Pure C# so every
    /// number, formula and UI string can be tested without networking. All balance values live
    /// here (Plan 10 tunes balance from this single file).
    /// </summary>
    public static class ItemRules
    {
        public const float MaxMana = 100f;
        public const float ManaRegenPerSecond = 2f;
        public const float ManaPotionRestore = 40f;
        public const float ManaPotionWeight = 0.5f;
        public const int ManaPotionPrice = 10;

        public const float MaxStamina = 100f;
        public const float SprintStaminaPerSecond = 10f;
        public const float JumpStaminaCost = 12f;
        public const float StaminaRegenPerSecond = 6f;
        public const float StaminaRegenDelaySeconds = 1f;

        public const float WeightDrainPenalty = 0.75f;
        public const float BaseCapacity = 10f;
        public const float BagUpgradeCapacity = 5f;
        public const int MaxBagLevel = 3;
        public const int BagUpgradePrice = 25;
        public const float WeightEpsilon = 0.0001f;

        public const float InteractRange = EconomyRules.InteractRange;
        public const string GameOverShopText = "Shop closed - game over";
        public const string NoHandText = "(none)";

        // Plan 8 — full item skills (area effects; skills hit friends and monsters).
        public const float StormRadius = 6f;
        public const float StormPushDistance = 3f;
        public const float StormPlayerStaminaDrain = 15f;
        public const float StormMonsterDamage = 12f;
        public const float SprayerRadius = 4f;
        public const float SprayerPushDistance = 1.5f;
        public const float SprayerPlayerStaminaDrain = 5f;
        public const float SprayerSlowMultiplier = 0.5f;
        public const float SprayerSoakSeconds = 4f;
        public const float RingRootMultiplier = 0.25f;
        public const float RingRootSeconds = 2f;
        public const float RingFriendStaminaDrain = 8f;
        public const float ManaSiphonDrain = 20f;
        public const float ManaSiphonGainRatio = 0.5f;
        public const float GustPushDistance = 2.5f;
        public const float GustStaminaDrain = 10f;
        public const float SkillRadiusEpsilon = 0.0001f;

        public static bool InSkillRadius(Vector3 a, Vector3 b, float radius)
        {
            if (radius <= 0f)
            {
                return false;
            }

            float dx = a.x - b.x;
            float dz = a.z - b.z;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            return distance <= radius + SkillRadiusEpsilon;
        }

        public static Vector3 PushPosition(Vector3 casterPosition, Vector3 casterForward, Vector3 targetPosition, float distance)
        {
            if (distance <= 0f)
            {
                return targetPosition;
            }

            float dirX = targetPosition.x - casterPosition.x;
            float dirZ = targetPosition.z - casterPosition.z;
            if (dirX * dirX + dirZ * dirZ < 1e-8)
            {
                dirX = casterForward.x;
                dirZ = casterForward.z;
            }

            if (dirX * dirX + dirZ * dirZ < 1e-8)
            {
                dirX = 0f;
                dirZ = 1f;
            }

            float length = (float)Math.Sqrt(dirX * dirX + dirZ * dirZ);
            dirX /= length;
            dirZ /= length;
            return new Vector3(targetPosition.x + dirX * distance, targetPosition.y, targetPosition.z + dirZ * distance);
        }

        public static float SiphonGain(float totalDrained)
        {
            return Math.Max(0f, totalDrained) * ManaSiphonGainRatio;
        }

        public static float CapacityFor(int bagLevel)
        {
            int clamped = Math.Max(0, Math.Min(MaxBagLevel, bagLevel));
            return BaseCapacity + clamped * BagUpgradeCapacity;
        }

        public static float TotalWeight(IReadOnlyList<ItemDefinition> items, int manaPotions)
        {
            float total = Math.Max(0, manaPotions) * ManaPotionWeight;
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    ItemDefinition item = items[i];
                    if (item != null)
                    {
                        total += Math.Max(0f, item.Weight);
                    }
                }
            }

            return total;
        }

        public static float LoadMultiplier(float weight, float capacity)
        {
            float w = Math.Max(0f, weight);
            if (w <= 0f)
            {
                return 1f;
            }

            if (capacity <= 0f)
            {
                return 1f + WeightDrainPenalty;
            }

            float ratio = Math.Min(1f, w / capacity);
            return 1f + WeightDrainPenalty * ratio;
        }

        public static float SprintDrainPerSecond(float weight, float capacity)
        {
            return SprintStaminaPerSecond * LoadMultiplier(weight, capacity);
        }

        public static float JumpDrainFor(float weight, float capacity)
        {
            return JumpStaminaCost * LoadMultiplier(weight, capacity);
        }

        public static float DrainSprint(float stamina, float dt, float weight, float capacity)
        {
            float s = Math.Max(0f, stamina);
            if (dt <= 0f)
            {
                return s;
            }

            return Math.Max(0f, s - SprintDrainPerSecond(weight, capacity) * dt);
        }

        public static float SpendJump(float stamina, float weight, float capacity)
        {
            return Math.Max(0f, Math.Max(0f, stamina) - JumpDrainFor(weight, capacity));
        }

        public static float RegenStamina(float stamina, float maxStamina, float dt)
        {
            if (maxStamina <= 0f)
            {
                return 0f;
            }

            float s = Math.Max(0f, Math.Min(maxStamina, stamina));
            if (dt <= 0f)
            {
                return s;
            }

            return Math.Min(maxStamina, s + StaminaRegenPerSecond * dt);
        }

        public static bool CanSprint(float stamina)
        {
            return stamina > 0f;
        }

        public static bool CanJump(float stamina, float weight, float capacity)
        {
            return stamina + WeightEpsilon >= JumpDrainFor(weight, capacity);
        }

        public static float NextMana(float mana, float maxMana, float dt, float bonusPerSecond)
        {
            if (maxMana <= 0f)
            {
                return 0f;
            }

            float m = Math.Max(0f, Math.Min(maxMana, mana));
            if (dt <= 0f)
            {
                return m;
            }

            float bonus = Math.Max(0f, bonusPerSecond);
            return Math.Min(maxMana, m + (ManaRegenPerSecond + bonus) * dt);
        }

        public static float NextManaAfterPotion(float mana, float maxMana)
        {
            if (maxMana <= 0f)
            {
                return 0f;
            }

            return Math.Min(maxMana, Math.Max(0f, mana) + ManaPotionRestore);
        }

        public static ItemActionResult CheckGearPurchase(
            ItemDefinition item,
            bool alreadyOwned,
            float currentWeight,
            float capacity,
            int money,
            bool gameOver)
        {
            if (gameOver)
            {
                return ItemActionResult.GameOver;
            }

            if (item == null)
            {
                return ItemActionResult.InvalidItem;
            }

            if (alreadyOwned)
            {
                return ItemActionResult.AlreadyOwned;
            }

            if (money < item.Price)
            {
                return ItemActionResult.InsufficientFunds;
            }

            if (currentWeight + item.Weight > capacity + WeightEpsilon)
            {
                return ItemActionResult.Overweight;
            }

            return ItemActionResult.Ok;
        }

        public static ItemActionResult CheckPotionPurchase(float currentWeight, float capacity, int money, bool gameOver)
        {
            if (gameOver)
            {
                return ItemActionResult.GameOver;
            }

            if (money < ManaPotionPrice)
            {
                return ItemActionResult.InsufficientFunds;
            }

            if (currentWeight + ManaPotionWeight > capacity + WeightEpsilon)
            {
                return ItemActionResult.Overweight;
            }

            return ItemActionResult.Ok;
        }

        public static ItemActionResult CheckBagUpgradePurchase(int bagLevel, int money, bool gameOver)
        {
            if (gameOver)
            {
                return ItemActionResult.GameOver;
            }

            if (bagLevel >= MaxBagLevel)
            {
                return ItemActionResult.MaxBagLevel;
            }

            if (money < BagUpgradePrice)
            {
                return ItemActionResult.InsufficientFunds;
            }

            return ItemActionResult.Ok;
        }

        public static ItemActionResult CheckUseActive(ItemDefinition item, float mana)
        {
            if (item == null)
            {
                return ItemActionResult.NoSelection;
            }

            if (item.Type != ItemType.Active)
            {
                return ItemActionResult.NotActive;
            }

            if (mana + WeightEpsilon < item.ManaCost)
            {
                return ItemActionResult.NoMana;
            }

            return ItemActionResult.Ok;
        }

        public static ItemActionResult CheckPotionUse(int manaPotions, float mana, float maxMana)
        {
            if (manaPotions <= 0)
            {
                return ItemActionResult.NoPotion;
            }

            if (mana >= maxMana - WeightEpsilon)
            {
                return ItemActionResult.ManaFull;
            }

            return ItemActionResult.Ok;
        }

        public static int RoundToInt(float value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        public static ShopPrompt ResolveShopPrompt(
            ShopOfferKind offerKind,
            string itemId,
            ItemDefinition item,
            int money,
            bool gameOver,
            float currentWeight,
            float capacity,
            bool alreadyOwned,
            int bagLevel,
            int maxBagLevel = MaxBagLevel)
        {
            if (offerKind != ShopOfferKind.Gear && offerKind != ShopOfferKind.ManaPotion && offerKind != ShopOfferKind.BagUpgrade)
            {
                return ShopPrompt.None;
            }

            if (offerKind == ShopOfferKind.Gear && item == null)
            {
                return ShopPrompt.None;
            }

            string id = offerKind == ShopOfferKind.Gear ? (itemId ?? string.Empty) : string.Empty;
            if (gameOver)
            {
                return new ShopPrompt(true, offerKind, id, ItemActionResult.GameOver, GameOverShopText);
            }

            switch (offerKind)
            {
                case ShopOfferKind.Gear:
                    if (alreadyOwned)
                    {
                        return new ShopPrompt(
                            true,
                            offerKind,
                            id,
                            ItemActionResult.AlreadyOwned,
                            string.Format(CultureInfo.InvariantCulture, "{0}: Already owned", item.DisplayName));
                    }

                    if (money < item.Price)
                    {
                        return new ShopPrompt(
                            true,
                            offerKind,
                            id,
                            ItemActionResult.InsufficientFunds,
                            string.Format(CultureInfo.InvariantCulture, "{0}: Not enough money (need {1})", item.DisplayName, item.Price));
                    }

                    if (currentWeight + item.Weight > capacity + WeightEpsilon)
                    {
                        return new ShopPrompt(
                            true,
                            offerKind,
                            id,
                            ItemActionResult.Overweight,
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "{0}: Too heavy ({1:0.0} kg, carry {2:0.0}/{3:0.0})",
                                item.DisplayName,
                                item.Weight,
                                currentWeight + item.Weight,
                                capacity));
                    }

                    return new ShopPrompt(
                        true,
                        offerKind,
                        id,
                        ItemActionResult.Ok,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "{0} ({1}): [E] Buy ({2}) {3:0.0} kg",
                            item.DisplayName,
                            item.Rarity,
                            item.Price,
                            item.Weight));

                case ShopOfferKind.ManaPotion:
                    if (money < ManaPotionPrice)
                    {
                        return new ShopPrompt(
                            true,
                            offerKind,
                            id,
                            ItemActionResult.InsufficientFunds,
                            string.Format(CultureInfo.InvariantCulture, "Mana potion: Not enough money (need {0})", ManaPotionPrice));
                    }

                    if (currentWeight + ManaPotionWeight > capacity + WeightEpsilon)
                    {
                        return new ShopPrompt(
                            true,
                            offerKind,
                            id,
                            ItemActionResult.Overweight,
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "Mana potion: Too heavy (carry {0:0.0}/{1:0.0})",
                                currentWeight + ManaPotionWeight,
                                capacity));
                    }

                    return new ShopPrompt(
                        true,
                        offerKind,
                        id,
                        ItemActionResult.Ok,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Mana potion: [E] Buy ({0}) {1:0.0} kg (+{2:0} mana)",
                            ManaPotionPrice,
                            ManaPotionWeight,
                            ManaPotionRestore));

                case ShopOfferKind.BagUpgrade:
                    if (bagLevel >= maxBagLevel)
                    {
                        return new ShopPrompt(true, offerKind, id, ItemActionResult.MaxBagLevel, "Bag: Max level");
                    }

                    if (money < BagUpgradePrice)
                    {
                        return new ShopPrompt(
                            true,
                            offerKind,
                            id,
                            ItemActionResult.InsufficientFunds,
                            string.Format(CultureInfo.InvariantCulture, "Bag upgrade: Not enough money (need {0})", BagUpgradePrice));
                    }

                    return new ShopPrompt(
                        true,
                        offerKind,
                        id,
                        ItemActionResult.Ok,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Bag upgrade Lv {0} -> {1}: [E] Buy ({2}) (+{3:0.0} kg)",
                            bagLevel,
                            bagLevel + 1,
                            BagUpgradePrice,
                            BagUpgradeCapacity));
            }

            return ShopPrompt.None;
        }

        public static string FormatManaLine(float mana, float maxMana)
        {
            return string.Format(CultureInfo.InvariantCulture, "Mana: {0}/{1}", RoundToInt(mana), RoundToInt(maxMana));
        }

        public static string FormatStaminaLine(float stamina, float maxStamina)
        {
            return string.Format(CultureInfo.InvariantCulture, "Stamina: {0}/{1}", RoundToInt(stamina), RoundToInt(maxStamina));
        }

        public static string FormatWeightLine(float weight, float capacity)
        {
            return string.Format(CultureInfo.InvariantCulture, "Weight: {0:0.0}/{1:0.0}", weight, capacity);
        }

        public static string FormatHandLine(ItemDefinition selected)
        {
            return selected == null ? "Hand: " + NoHandText : "Hand: " + selected.DisplayName;
        }

        public static string FormatPotionsLine(int potions)
        {
            return string.Format(CultureInfo.InvariantCulture, "Potions: {0}", Math.Max(0, potions));
        }

        public static string FormatActionHint(ItemDefinition selected, float mana, int potions)
        {
            string hint;
            if (selected == null)
            {
                hint = "No items";
            }
            else if (selected.Type == ItemType.Passive)
            {
                hint = string.Format(CultureInfo.InvariantCulture, "{0} (passive)  [Q] Next  [T] Drop", selected.DisplayName);
            }
            else if (mana + WeightEpsilon < selected.ManaCost)
            {
                hint = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: Not enough mana (need {1})  [Q] Next  [T] Drop",
                    selected.DisplayName,
                    RoundToInt(selected.ManaCost));
            }
            else
            {
                hint = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: [F] Use ({1} mana)  [Q] Next  [T] Drop",
                    selected.DisplayName,
                    RoundToInt(selected.ManaCost));
            }

            if (potions > 0)
            {
                hint += "  [G] Drink potion";
            }

            return hint;
        }
    }
}
