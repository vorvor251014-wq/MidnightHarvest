using System.Globalization;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Pure monster rules for Midnight Harvest (Plan 7): part table, level scaling, skill
    /// selection/hit checks, spawn distribution, deterministic drop rolls and HUD/prompt strings.
    /// No networking or scene state lives here.
    /// </summary>
    public static class MonsterRules
    {
        public const int MaxLevel = 10;
        public const float BloodNovaRange = 5.5f;
        public const float WaterJetHalfAngleDegrees = 30f;
        public const float PatrolSpeedFactor = 0.4f;
        public const float BossPatrolFraction = 0.35f;
        public const float PatrolFraction = 0.5f;
        public const float DropHeightOffset = 0.3f;
        public const string PartPickupPrefabPath = "Dungeon/Rooms/MonsterPartPickup";
        public const string MonsterPrefabResourceFolder = "Network/Monsters";

        public static string PartDisplayName(MonsterPartKind kind)
        {
            switch (kind)
            {
                case MonsterPartKind.ManaSlimeGel:
                    return "Mana Slime Gel";
                case MonsterPartKind.StormFeather:
                    return "Storm Feather";
                case MonsterPartKind.WaterCrabShell:
                    return "Water Crab Shell";
                case MonsterPartKind.WardenCrownShard:
                    return "Warden Crown Shard";
                default:
                    return string.Empty;
            }
        }

        public static float PartWeight(MonsterPartKind kind)
        {
            switch (kind)
            {
                case MonsterPartKind.ManaSlimeGel:
                    return 0.5f;
                case MonsterPartKind.StormFeather:
                    return 0.25f;
                case MonsterPartKind.WaterCrabShell:
                    return 0.8f;
                case MonsterPartKind.WardenCrownShard:
                    return 1.5f;
                default:
                    return 0f;
            }
        }

        public static float MaxHp(MonsterDefinition def, int level)
        {
            if (def == null)
            {
                return 0f;
            }

            int clamped = Mathf.Clamp(level, 1, MaxLevel);
            return def.BaseHp + def.HpPerLevel * (clamped - 1);
        }

        public static float Damage(MonsterDefinition def, int level)
        {
            if (def == null)
            {
                return 0f;
            }

            int clamped = Mathf.Clamp(level, 1, MaxLevel);
            return def.BaseDamage + def.DamagePerLevel * (clamped - 1);
        }

        public static float SkillDamageMultiplier(MonsterSkillKind skill)
        {
            return skill == MonsterSkillKind.BloodNova ? 1.5f : 1f;
        }

        public static float SkillDamage(MonsterDefinition def, int level, MonsterSkillKind skill)
        {
            return Damage(def, level) * SkillDamageMultiplier(skill);
        }

        public static int LightHitsToKill(MonsterDefinition def, int level)
        {
            if (def == null)
            {
                return 0;
            }

            return Mathf.CeilToInt(MaxHp(def, level) / CombatRules.MeleeDamage);
        }

        public static MonsterSkillKind ChooseSkill(MonsterDefinition def, float distance)
        {
            if (def == null || def.Kind == MonsterKind.None)
            {
                return MonsterSkillKind.None;
            }

            if (def.Kind == MonsterKind.RoyalWarden)
            {
                if (distance <= def.AttackRange)
                {
                    return MonsterSkillKind.RoyalSlam;
                }

                if (distance <= BloodNovaRange)
                {
                    return MonsterSkillKind.BloodNova;
                }

                return MonsterSkillKind.None;
            }

            return distance <= def.AttackRange ? def.Skill : MonsterSkillKind.None;
        }

        public static float AttackTriggerRange(MonsterDefinition def)
        {
            if (def == null)
            {
                return 0f;
            }

            if (def.Kind == MonsterKind.RoyalWarden)
            {
                return Mathf.Max(BloodNovaRange, def.AttackRange);
            }

            return def.AttackRange;
        }

        public static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        public static float HorizontalAngleDegrees(Vector3 forward, Vector3 direction)
        {
            Vector3 f = new Vector3(forward.x, 0f, forward.z);
            Vector3 d = new Vector3(direction.x, 0f, direction.z);
            if (f.sqrMagnitude < 1e-8f || d.sqrMagnitude < 1e-8f)
            {
                return 0f;
            }

            return Vector3.Angle(f, d);
        }

        public static bool SkillHits(MonsterSkillKind skill, Vector3 monsterPos, Vector3 monsterForward, Vector3 targetPos, MonsterDefinition def)
        {
            if (def == null || skill == MonsterSkillKind.None)
            {
                return false;
            }

            float distance = HorizontalDistance(monsterPos, targetPos);
            switch (skill)
            {
                case MonsterSkillKind.ManaBite:
                    return distance <= def.AttackRange;
                case MonsterSkillKind.GustBolt:
                    return distance <= def.AttackRange;
                case MonsterSkillKind.WaterJet:
                    return distance <= def.AttackRange
                        && HorizontalAngleDegrees(monsterForward, targetPos - monsterPos) <= WaterJetHalfAngleDegrees;
                case MonsterSkillKind.RoyalSlam:
                    return distance <= def.AttackRange;
                case MonsterSkillKind.BloodNova:
                    return distance <= BloodNovaRange;
                default:
                    return false;
            }
        }

        public static int MonsterCountForRoom(DungeonRoomKind kind)
        {
            if (kind == DungeonRoomKind.Combat)
            {
                return 2;
            }

            return kind == DungeonRoomKind.Finale ? 1 : 0;
        }

        public static MonsterKind MonsterKindForSpawn(int floor, int slot)
        {
            if (floor >= DungeonRules.FinaleFloor)
            {
                return MonsterKind.RoyalWarden;
            }

            if (floor <= 2)
            {
                return MonsterKind.ManaSlime;
            }

            if (floor == 3)
            {
                return slot == 0 ? MonsterKind.ManaSlime : MonsterKind.StormBird;
            }

            return slot == 0 ? MonsterKind.StormBird : MonsterKind.WaterCrab;
        }

        public static string MonsterPrefabNameFor(MonsterKind kind)
        {
            switch (kind)
            {
                case MonsterKind.ManaSlime:
                    return "Monster_ManaSlime";
                case MonsterKind.StormBird:
                    return "Monster_StormBird";
                case MonsterKind.WaterCrab:
                    return "Monster_WaterCrab";
                case MonsterKind.RoyalWarden:
                    return "Monster_RoyalWarden";
                default:
                    return string.Empty;
            }
        }

        public static string MonsterPrefabResourcePath(MonsterKind kind)
        {
            string name = MonsterPrefabNameFor(kind);
            return string.IsNullOrEmpty(name) ? string.Empty : MonsterPrefabResourceFolder + "/" + name;
        }

        public static float HitRadius(MonsterKind kind)
        {
            switch (kind)
            {
                case MonsterKind.ManaSlime:
                    return 0.5f;
                case MonsterKind.StormBird:
                    return 0.5f;
                case MonsterKind.WaterCrab:
                    return 0.7f;
                case MonsterKind.RoyalWarden:
                    return 1.2f;
                default:
                    return 0f;
            }
        }

        public static Vector3 PatrolTarget(MonsterKind kind, Vector3 spawn, Vector3 roomCenter)
        {
            float t = kind == MonsterKind.RoyalWarden ? BossPatrolFraction : PatrolFraction;
            Vector3 point = Vector3.Lerp(spawn, roomCenter, t);
            point.y = spawn.y;
            return point;
        }

        public static uint NextRandom(ref uint state)
        {
            if (state == 0u)
            {
                state = 0x9E3779B9u;
            }

            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }

        public static int RollDropCount(MonsterDefinition def, int runSeed, int monsterId)
        {
            if (def == null || def.DropPart == MonsterPartKind.None || def.DropMin <= 0)
            {
                return 0;
            }

            uint state = unchecked((uint)runSeed * 2654435761u + (uint)monsterId * 40503u + 0x9E3779B9u);
            uint a = NextRandom(ref state);
            uint b = NextRandom(ref state);
            int threshold = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(def.DropChance) * 100f), 0, 100);
            if ((int)(a % 100u) >= threshold)
            {
                return 0;
            }

            int min = def.DropMin;
            int max = Mathf.Max(min, def.DropMax);
            return min + (int)(b % (uint)(max - min + 1));
        }

        public static DungeonPrompt ResolvePartPrompt(
            bool taken,
            bool inDungeon,
            int partFloor,
            int playerFloor,
            MonsterPartKind kind,
            int count,
            float weight,
            float capacity)
        {
            if (taken || !inDungeon || kind == MonsterPartKind.None || count <= 0)
            {
                return DungeonPrompt.None;
            }

            if (partFloor != playerFloor)
            {
                return DungeonPrompt.None;
            }

            float total = PartWeight(kind) * count;
            float next = weight + total;
            if (next > capacity + ItemRules.WeightEpsilon)
            {
                return new DungeonPrompt(
                    true,
                    DungeonPromptKind.Part,
                    DungeonActionResult.TooHeavy,
                    string.Format(CultureInfo.InvariantCulture, "Monster part: Too heavy (carry {0:0.0}/{1:0.0})", next, capacity));
            }

            return new DungeonPrompt(
                true,
                DungeonPromptKind.Part,
                DungeonActionResult.Ok,
                string.Format(CultureInfo.InvariantCulture, "Take {0} x{1} ({2:0.0} kg): [E]", PartDisplayName(kind), count, total));
        }

        public static string FormatMonsterHpLine(string displayName, int level, float hp, float maxHp)
        {
            int current = Mathf.CeilToInt(Mathf.Max(0f, hp));
            int max = Mathf.CeilToInt(Mathf.Max(0f, maxHp));
            return string.Format(CultureInfo.InvariantCulture, "{0} Lv {1}: HP {2}/{3}", displayName, level, current, max);
        }
    }
}
