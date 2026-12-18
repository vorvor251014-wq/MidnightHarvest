using System.Globalization;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Pure player-side combat and downed/revive rules for Midnight Harvest (Plan 7): HP, melee
    /// weapon numbers, revive/carry constants, HUD strings and body-carry prompts. All balance
    /// values live here.
    /// </summary>
    public static class CombatRules
    {
        public const float MaxHp = 100f;
        public const float StartingHp = 100f;
        public const float MeleeDamage = 6f;
        public const float MeleeRange = 2.6f;
        public const float MeleeConeDegrees = 70f;
        public const float AttackCooldownSeconds = 0.45f;
        public const float ReviveHp = 50f;
        public const float CarrySpeedMultiplier = 0.65f;
        public const float ManaSlimeManaDrain = 10f;
        public const float BodyFollowDistance = 0.9f;
        public const float TargetLookRange = 10f;
        public const float TargetLookConeDegrees = 25f;

        public const string AlreadyCarryingText = "Already carrying a body";
        public const string DownedText = "You are down - a teammate must carry you to the Floor 1 exit";

        public static string FormatHpLine(float hp, float maxHp)
        {
            int current = Mathf.CeilToInt(Mathf.Max(0f, hp));
            int max = Mathf.CeilToInt(Mathf.Max(0f, maxHp));
            return string.Format(CultureInfo.InvariantCulture, "HP: {0}/{1}", current, max);
        }

        public static string CarryHintText(int bodyPlayerNumber)
        {
            return string.Format(CultureInfo.InvariantCulture, "Carrying Player {0}'s body - [E] Drop", bodyPlayerNumber);
        }

        public static DungeonPrompt ResolveBodyPrompt(
            bool inDungeon,
            int localFloor,
            int bodyFloor,
            bool bodyExists,
            bool bodyIsBody,
            int bodyPlayerNumber,
            bool carrierAlreadyCarrying)
        {
            if (!bodyExists || !bodyIsBody || bodyPlayerNumber <= 0)
            {
                return DungeonPrompt.None;
            }

            if (!inDungeon || localFloor != bodyFloor)
            {
                return DungeonPrompt.None;
            }

            if (carrierAlreadyCarrying)
            {
                return new DungeonPrompt(true, DungeonPromptKind.Body, DungeonActionResult.AlreadyCarrying, AlreadyCarryingText);
            }

            return new DungeonPrompt(
                true,
                DungeonPromptKind.Body,
                DungeonActionResult.Ok,
                string.Format(CultureInfo.InvariantCulture, "Carry Player {0}'s body: [E]", bodyPlayerNumber));
        }
    }
}
