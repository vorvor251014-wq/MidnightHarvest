using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class MonsterRulesTests
    {
        private static MonsterDefinition Def(MonsterKind kind)
        {
            MonsterDefinition def = MonsterDatabase.Find(kind);
            Assert.IsNotNull(def, "Missing MonsterDefinition for " + kind + " in Resources/Monsters.");
            return def;
        }

        [Test]
        public void Catalog_Definitions_MatchPinnedStats()
        {
            MonsterDatabase.Reload();
            Assert.AreEqual(4, MonsterDatabase.Count);
            Assert.AreEqual(0, MonsterDatabase.IndexOf("mana_slime"));
            Assert.AreEqual(1, MonsterDatabase.IndexOf("royal_warden"));
            Assert.AreEqual(2, MonsterDatabase.IndexOf("storm_bird"));
            Assert.AreEqual(3, MonsterDatabase.IndexOf("water_crab"));
            Assert.AreSame(MonsterDatabase.Find(MonsterKind.ManaSlime), MonsterDatabase.FindById("mana_slime"));
            Assert.AreEqual("Mana Slime Gel", MonsterRules.PartDisplayName(MonsterDatabase.Find(MonsterKind.ManaSlime).DropPart));

            MonsterDefinition slime = Def(MonsterKind.ManaSlime);
            Assert.AreEqual("mana_slime", slime.Id);
            Assert.AreEqual("Mana Slime", slime.DisplayName);
            Assert.AreEqual(MonsterKind.ManaSlime, slime.Kind);
            Assert.AreEqual(MonsterSkillKind.ManaBite, slime.Skill);
            Assert.AreEqual(10f, slime.BaseHp, 0.001f);
            Assert.AreEqual(2f, slime.HpPerLevel, 0.001f);
            Assert.AreEqual(6f, slime.BaseDamage, 0.001f);
            Assert.AreEqual(1f, slime.DamagePerLevel, 0.001f);
            Assert.AreEqual(1.8f, slime.MoveSpeed, 0.001f);
            Assert.AreEqual(1.8f, slime.AttackRange, 0.001f);
            Assert.AreEqual(1.4f, slime.AttackIntervalSeconds, 0.001f);
            Assert.AreEqual(0.25f, slime.WindupSeconds, 0.001f);
            Assert.AreEqual(6f, slime.AggroRange, 0.001f);
            Assert.AreEqual(5.5f, slime.LeashRange, 0.001f);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, slime.DropPart);
            Assert.AreEqual(1, slime.DropMin);
            Assert.AreEqual(2, slime.DropMax);
            Assert.AreEqual(1f, slime.DropChance, 0.001f);

            MonsterDefinition bird = Def(MonsterKind.StormBird);
            Assert.AreEqual("storm_bird", bird.Id);
            Assert.AreEqual("Storm Bird", bird.DisplayName);
            Assert.AreEqual(MonsterSkillKind.GustBolt, bird.Skill);
            Assert.AreEqual(8f, bird.BaseHp, 0.001f);
            Assert.AreEqual(2f, bird.HpPerLevel, 0.001f);
            Assert.AreEqual(5f, bird.BaseDamage, 0.001f);
            Assert.AreEqual(1f, bird.DamagePerLevel, 0.001f);
            Assert.AreEqual(3.6f, bird.MoveSpeed, 0.001f);
            Assert.AreEqual(7f, bird.AttackRange, 0.001f);
            Assert.AreEqual(2f, bird.AttackIntervalSeconds, 0.001f);
            Assert.AreEqual(0.45f, bird.WindupSeconds, 0.001f);
            Assert.AreEqual(6.5f, bird.AggroRange, 0.001f);
            Assert.AreEqual(5.5f, bird.LeashRange, 0.001f);
            Assert.AreEqual(MonsterPartKind.StormFeather, bird.DropPart);
            Assert.AreEqual(1, bird.DropMin);
            Assert.AreEqual(1, bird.DropMax);
            Assert.AreEqual(0.75f, bird.DropChance, 0.001f);

            MonsterDefinition crab = Def(MonsterKind.WaterCrab);
            Assert.AreEqual("water_crab", crab.Id);
            Assert.AreEqual("Water Crab", crab.DisplayName);
            Assert.AreEqual(MonsterSkillKind.WaterJet, crab.Skill);
            Assert.AreEqual(14f, crab.BaseHp, 0.001f);
            Assert.AreEqual(3f, crab.HpPerLevel, 0.001f);
            Assert.AreEqual(7f, crab.BaseDamage, 0.001f);
            Assert.AreEqual(1f, crab.DamagePerLevel, 0.001f);
            Assert.AreEqual(1.6f, crab.MoveSpeed, 0.001f);
            Assert.AreEqual(5f, crab.AttackRange, 0.001f);
            Assert.AreEqual(2.4f, crab.AttackIntervalSeconds, 0.001f);
            Assert.AreEqual(0.6f, crab.WindupSeconds, 0.001f);
            Assert.AreEqual(6f, crab.AggroRange, 0.001f);
            Assert.AreEqual(5.5f, crab.LeashRange, 0.001f);
            Assert.AreEqual(MonsterPartKind.WaterCrabShell, crab.DropPart);
            Assert.AreEqual(1, crab.DropMin);
            Assert.AreEqual(2, crab.DropMax);
            Assert.AreEqual(0.75f, crab.DropChance, 0.001f);

            MonsterDefinition boss = Def(MonsterKind.RoyalWarden);
            Assert.AreEqual("royal_warden", boss.Id);
            Assert.AreEqual("Royal Warden", boss.DisplayName);
            Assert.AreEqual(MonsterKind.RoyalWarden, boss.Kind);
            Assert.AreEqual(MonsterSkillKind.RoyalSlam, boss.Skill);
            Assert.AreEqual(120f, boss.BaseHp, 0.001f);
            Assert.AreEqual(0f, boss.HpPerLevel, 0.001f);
            Assert.AreEqual(10f, boss.BaseDamage, 0.001f);
            Assert.AreEqual(1f, boss.DamagePerLevel, 0.001f);
            Assert.AreEqual(2.2f, boss.MoveSpeed, 0.001f);
            Assert.AreEqual(2.8f, boss.AttackRange, 0.001f);
            Assert.AreEqual(2.2f, boss.AttackIntervalSeconds, 0.001f);
            Assert.AreEqual(0.5f, boss.WindupSeconds, 0.001f);
            Assert.AreEqual(8f, boss.AggroRange, 0.001f);
            Assert.AreEqual(6.5f, boss.LeashRange, 0.001f);
            Assert.AreEqual(MonsterPartKind.WardenCrownShard, boss.DropPart);
            Assert.AreEqual(1, boss.DropMin);
            Assert.AreEqual(2, boss.DropMax);
            Assert.AreEqual(1f, boss.DropChance, 0.001f);
            Assert.AreEqual(10, MonsterRules.MaxLevel);
            Assert.AreEqual(5, System.Enum.GetValues(typeof(MonsterKind)).Length);
        }

        [Test]
        public void Scaling_ByFloorLevel_MatchesPinnedStats()
        {
            MonsterDefinition slime = Def(MonsterKind.ManaSlime);
            Assert.AreEqual(12f, MonsterRules.MaxHp(slime, 2), 0.001f);
            Assert.AreEqual(16f, MonsterRules.MaxHp(slime, 4), 0.001f);
            Assert.AreEqual(20f, MonsterRules.MaxHp(slime, 6), 0.001f);
            Assert.AreEqual(24f, MonsterRules.MaxHp(slime, 8), 0.001f);
            Assert.AreEqual(28f, MonsterRules.MaxHp(slime, 10), 0.001f);
            Assert.AreEqual(MonsterRules.MaxHp(slime, 1), MonsterRules.MaxHp(slime, 0), 0.001f, "Level clamps to 1.");
            Assert.AreEqual(MonsterRules.MaxHp(slime, 10), MonsterRules.MaxHp(slime, 99), 0.001f, "Level clamps to 10.");
            Assert.AreEqual(7f, MonsterRules.Damage(slime, 2), 0.001f);
            Assert.AreEqual(9f, MonsterRules.Damage(slime, 4), 0.001f);
            Assert.AreEqual(11f, MonsterRules.Damage(slime, 6), 0.001f);
            Assert.AreEqual(13f, MonsterRules.Damage(slime, 8), 0.001f);

            MonsterDefinition bird = Def(MonsterKind.StormBird);
            Assert.AreEqual(18f, MonsterRules.MaxHp(bird, 6), 0.001f);
            Assert.AreEqual(22f, MonsterRules.MaxHp(bird, 8), 0.001f);
            Assert.AreEqual(10f, MonsterRules.Damage(bird, 6), 0.001f);
            Assert.AreEqual(12f, MonsterRules.Damage(bird, 8), 0.001f);

            MonsterDefinition crab = Def(MonsterKind.WaterCrab);
            Assert.AreEqual(35f, MonsterRules.MaxHp(crab, 8), 0.001f);
            Assert.AreEqual(14f, MonsterRules.Damage(crab, 8), 0.001f);

            MonsterDefinition boss = Def(MonsterKind.RoyalWarden);
            Assert.AreEqual(120f, MonsterRules.MaxHp(boss, 10), 0.001f);
            Assert.AreEqual(19f, MonsterRules.Damage(boss, 10), 0.001f);
            Assert.AreEqual(1f, MonsterRules.SkillDamageMultiplier(MonsterSkillKind.RoyalSlam), 0.001f);
            Assert.AreEqual(1.5f, MonsterRules.SkillDamageMultiplier(MonsterSkillKind.BloodNova), 0.001f);
            Assert.AreEqual(28.5f, MonsterRules.SkillDamage(boss, 10, MonsterSkillKind.BloodNova), 0.001f);
            Assert.AreEqual(19f, MonsterRules.SkillDamage(boss, 10, MonsterSkillKind.RoyalSlam), 0.001f);

            Assert.AreEqual(2, MonsterRules.LightHitsToKill(slime, 2));
            Assert.AreEqual(3, MonsterRules.LightHitsToKill(slime, 4));
            Assert.AreEqual(3, MonsterRules.LightHitsToKill(bird, 6));
            Assert.AreEqual(4, MonsterRules.LightHitsToKill(bird, 8));
            Assert.AreEqual(6, MonsterRules.LightHitsToKill(crab, 8));
            Assert.AreEqual(20, MonsterRules.LightHitsToKill(boss, 10));
            Assert.AreEqual(0f, MonsterRules.MaxHp(null, 5));
            Assert.AreEqual(0, MonsterRules.LightHitsToKill(null, 5));
        }

        [Test]
        public void SpawnDistribution_KindsAndCounts()
        {
            Assert.AreEqual(2, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Combat));
            Assert.AreEqual(1, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Finale));
            Assert.AreEqual(0, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Entrance));
            Assert.AreEqual(0, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Start));
            Assert.AreEqual(0, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Treasure));
            Assert.AreEqual(0, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Stairs));

            Assert.AreEqual(MonsterKind.ManaSlime, MonsterRules.MonsterKindForSpawn(1, 0));
            Assert.AreEqual(MonsterKind.ManaSlime, MonsterRules.MonsterKindForSpawn(1, 1));
            Assert.AreEqual(MonsterKind.ManaSlime, MonsterRules.MonsterKindForSpawn(2, 1));
            Assert.AreEqual(MonsterKind.ManaSlime, MonsterRules.MonsterKindForSpawn(3, 0));
            Assert.AreEqual(MonsterKind.StormBird, MonsterRules.MonsterKindForSpawn(3, 1));
            Assert.AreEqual(MonsterKind.StormBird, MonsterRules.MonsterKindForSpawn(4, 0));
            Assert.AreEqual(MonsterKind.WaterCrab, MonsterRules.MonsterKindForSpawn(4, 1));
            Assert.AreEqual(MonsterKind.RoyalWarden, MonsterRules.MonsterKindForSpawn(5, 0));

            Assert.AreEqual("Monster_ManaSlime", MonsterRules.MonsterPrefabNameFor(MonsterKind.ManaSlime));
            Assert.AreEqual("Monster_StormBird", MonsterRules.MonsterPrefabNameFor(MonsterKind.StormBird));
            Assert.AreEqual("Monster_WaterCrab", MonsterRules.MonsterPrefabNameFor(MonsterKind.WaterCrab));
            Assert.AreEqual("Monster_RoyalWarden", MonsterRules.MonsterPrefabNameFor(MonsterKind.RoyalWarden));
            Assert.AreEqual("Network/Monsters/Monster_ManaSlime", MonsterRules.MonsterPrefabResourcePath(MonsterKind.ManaSlime));
            Assert.AreEqual("Network/Monsters/Monster_RoyalWarden", MonsterRules.MonsterPrefabResourcePath(MonsterKind.RoyalWarden));
            Assert.AreEqual("Dungeon/Rooms/MonsterPartPickup", MonsterRules.PartPickupPrefabPath);

            Assert.AreEqual(0.5f, MonsterRules.HitRadius(MonsterKind.ManaSlime), 0.001f);
            Assert.AreEqual(0.5f, MonsterRules.HitRadius(MonsterKind.StormBird), 0.001f);
            Assert.AreEqual(0.7f, MonsterRules.HitRadius(MonsterKind.WaterCrab), 0.001f);
            Assert.AreEqual(1.2f, MonsterRules.HitRadius(MonsterKind.RoyalWarden), 0.001f);
            Assert.AreEqual(0f, MonsterRules.HitRadius(MonsterKind.None), 0.001f);

            Vector3 patrol = MonsterRules.PatrolTarget(MonsterKind.ManaSlime, new Vector3(-2f, 0f, 2f), Vector3.zero);
            Assert.AreEqual(-1f, patrol.x, 0.001f);
            Assert.AreEqual(0f, patrol.y, 0.001f);
            Assert.AreEqual(1f, patrol.z, 0.001f);
            Vector3 bossPatrol = MonsterRules.PatrolTarget(MonsterKind.RoyalWarden, new Vector3(-2f, 0f, 2f), Vector3.zero);
            Assert.AreEqual(-1.3f, bossPatrol.x, 0.001f);
            Assert.AreEqual(1.3f, bossPatrol.z, 0.001f);
        }

        [Test]
        public void SkillSelection_And_HitChecks()
        {
            MonsterDefinition slime = Def(MonsterKind.ManaSlime);
            MonsterDefinition bird = Def(MonsterKind.StormBird);
            MonsterDefinition crab = Def(MonsterKind.WaterCrab);
            MonsterDefinition boss = Def(MonsterKind.RoyalWarden);

            Assert.AreEqual(1.8f, MonsterRules.AttackTriggerRange(slime), 0.001f);
            Assert.AreEqual(7f, MonsterRules.AttackTriggerRange(bird), 0.001f);
            Assert.AreEqual(5f, MonsterRules.AttackTriggerRange(crab), 0.001f);
            Assert.AreEqual(5.5f, MonsterRules.AttackTriggerRange(boss), 0.001f);
            Assert.AreEqual(0f, MonsterRules.AttackTriggerRange(null), 0.001f);

            Assert.AreEqual(MonsterSkillKind.ManaBite, MonsterRules.ChooseSkill(slime, 1.8f));
            Assert.AreEqual(MonsterSkillKind.None, MonsterRules.ChooseSkill(slime, 1.81f));
            Assert.AreEqual(MonsterSkillKind.GustBolt, MonsterRules.ChooseSkill(bird, 7f));
            Assert.AreEqual(MonsterSkillKind.None, MonsterRules.ChooseSkill(bird, 7.01f));
            Assert.AreEqual(MonsterSkillKind.WaterJet, MonsterRules.ChooseSkill(crab, 5f));
            Assert.AreEqual(MonsterSkillKind.None, MonsterRules.ChooseSkill(crab, 5.01f));
            Assert.AreEqual(MonsterSkillKind.RoyalSlam, MonsterRules.ChooseSkill(boss, 2.8f));
            Assert.AreEqual(MonsterSkillKind.BloodNova, MonsterRules.ChooseSkill(boss, 2.81f));
            Assert.AreEqual(MonsterSkillKind.BloodNova, MonsterRules.ChooseSkill(boss, 5.5f));
            Assert.AreEqual(MonsterSkillKind.None, MonsterRules.ChooseSkill(boss, 5.51f));
            Assert.AreEqual(MonsterSkillKind.None, MonsterRules.ChooseSkill(null, 1f));

            Vector3 pos = new Vector3(10f, 0f, 0f);
            Vector3 fwd = Vector3.forward;
            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.ManaBite, pos, fwd, pos + new Vector3(0f, 0f, 1.8f), slime));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.ManaBite, pos, fwd, pos + new Vector3(0f, 0f, 1.81f), slime));
            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.GustBolt, pos, fwd, pos + new Vector3(0f, 0f, 7f), bird));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.GustBolt, pos, fwd, pos + new Vector3(0f, 0f, 7.01f), bird));

            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.WaterJet, pos, fwd, pos + new Vector3(1f, 0f, 4f), crab));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.WaterJet, pos, fwd, pos + new Vector3(0f, 0f, -2f), crab), "Behind the crab misses.");
            float angle20 = 20f * Mathf.Deg2Rad;
            float angle40 = 40f * Mathf.Deg2Rad;
            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.WaterJet, pos, fwd, pos + new Vector3(Mathf.Sin(angle20), 0f, Mathf.Cos(angle20)) * 3f, crab));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.WaterJet, pos, fwd, pos + new Vector3(Mathf.Sin(angle40), 0f, Mathf.Cos(angle40)) * 3f, crab));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.WaterJet, pos, fwd, pos + new Vector3(0f, 0f, 5.01f), crab));

            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.RoyalSlam, pos, fwd, pos + new Vector3(0f, 0f, 2.8f), boss));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.RoyalSlam, pos, fwd, pos + new Vector3(0f, 0f, 2.81f), boss));
            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.BloodNova, pos, fwd, pos + new Vector3(0f, 0f, -5.5f), boss));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.BloodNova, pos, fwd, pos + new Vector3(0f, 0f, -5.51f), boss));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.None, pos, fwd, pos, slime));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.ManaBite, pos, fwd, pos, null));

            Assert.AreEqual(5f, MonsterRules.HorizontalDistance(new Vector3(1f, 0f, 1f), new Vector3(4f, 9f, 5f)), 0.001f);
            Assert.AreEqual(0f, MonsterRules.HorizontalAngleDegrees(Vector3.zero, Vector3.forward), 0.001f);
            Assert.AreEqual(90f, MonsterRules.HorizontalAngleDegrees(Vector3.forward, Vector3.right), 0.01f);
        }

        [Test]
        public void Drops_AreDeterministic_AndBounded()
        {
            MonsterDefinition slime = Def(MonsterKind.ManaSlime);
            MonsterDefinition bird = Def(MonsterKind.StormBird);

            int first = MonsterRules.RollDropCount(slime, 7936, 0);
            Assert.That(first, Is.InRange(1, 2));
            Assert.AreEqual(first, MonsterRules.RollDropCount(slime, 7936, 0));
            Assert.AreEqual(first, MonsterRules.RollDropCount(Def(MonsterKind.ManaSlime), 7936, 0));

            bool sawOne = false;
            bool sawTwo = false;
            for (int id = 0; id < 200; id++)
            {
                int count = MonsterRules.RollDropCount(slime, 7936, id);
                Assert.That(count, Is.InRange(1, 2));
                if (count == 1) sawOne = true;
                if (count == 2) sawTwo = true;
            }
            Assert.IsTrue(sawOne && sawTwo, "Slime drops 1 and 2 across 200 ids.");

            bool birdZero = false;
            bool birdOne = false;
            for (int id = 0; id < 200; id++)
            {
                int count = MonsterRules.RollDropCount(bird, 7936, id);
                Assert.That(count, Is.InRange(0, 1));
                if (count == 0) birdZero = true;
                if (count == 1) birdOne = true;
            }
            Assert.IsTrue(birdZero && birdOne, "Storm Bird has a real 75% chance.");

            var zeroChance = ScriptableObject.CreateInstance<MonsterDefinition>();
            zeroChance.Configure("x", "X", "", MonsterKind.ManaSlime, MonsterSkillKind.ManaBite, 10f, 0f, 1f, 0f, 1f, 1f, 1f, 0.2f, 5f, 5f, MonsterPartKind.ManaSlimeGel, 1, 2, 0f);
            var noPart = ScriptableObject.CreateInstance<MonsterDefinition>();
            noPart.Configure("y", "Y", "", MonsterKind.ManaSlime, MonsterSkillKind.ManaBite, 10f, 0f, 1f, 0f, 1f, 1f, 1f, 0.2f, 5f, 5f, MonsterPartKind.None, 1, 2, 1f);
            for (int id = 0; id < 50; id++)
            {
                Assert.AreEqual(0, MonsterRules.RollDropCount(zeroChance, 7936, id));
                Assert.AreEqual(0, MonsterRules.RollDropCount(noPart, 7936, id));
            }
            Assert.AreEqual(0, MonsterRules.RollDropCount(null, 7936, 0));
            Object.DestroyImmediate(zeroChance);
            Object.DestroyImmediate(noPart);

            bool differs = false;
            for (int id = 0; id < 50 && !differs; id++)
            {
                if (MonsterRules.RollDropCount(slime, 7936, id) != MonsterRules.RollDropCount(slime, 15855, id)) differs = true;
            }
            Assert.IsTrue(differs, "Different run seeds change the drop sequence.");

            uint state = 0u;
            uint a = MonsterRules.NextRandom(ref state);
            uint b = MonsterRules.NextRandom(ref state);
            Assert.AreNotEqual(0u, a);
            Assert.AreNotEqual(a, b);
        }

        [Test]
        public void MonsterHpLine_Formatting()
        {
            Assert.AreEqual("Mana Slime Lv 2: HP 7/12", MonsterRules.FormatMonsterHpLine("Mana Slime", 2, 7f, 12f));
            Assert.AreEqual("Mana Slime Lv 2: HP 0/12", MonsterRules.FormatMonsterHpLine("Mana Slime", 2, 0f, 12f));
            Assert.AreEqual("Royal Warden Lv 10: HP 120/120", MonsterRules.FormatMonsterHpLine("Royal Warden", 10, 120f, 120f));
            Assert.AreEqual("Storm Bird Lv 8: HP 7/22", MonsterRules.FormatMonsterHpLine("Storm Bird", 8, 6.5f, 22f));
            Assert.AreEqual("Water Crab Lv 8: HP 0/35", MonsterRules.FormatMonsterHpLine("Water Crab", 8, -4f, 35f));
        }
    }
}
