using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class CombatRulesTests
    {
        [Test]
        public void PlayerHpAndMelee_Constants_ArePinned()
        {
            Assert.AreEqual(100f, CombatRules.MaxHp);
            Assert.AreEqual(100f, CombatRules.StartingHp);
            Assert.AreEqual(6f, CombatRules.MeleeDamage);
            Assert.AreEqual(2.6f, CombatRules.MeleeRange);
            Assert.AreEqual(70f, CombatRules.MeleeConeDegrees);
            Assert.AreEqual(0.45f, CombatRules.AttackCooldownSeconds);
            Assert.AreEqual(50f, CombatRules.ReviveHp);
            Assert.AreEqual(0.65f, CombatRules.CarrySpeedMultiplier);
            Assert.AreEqual(10f, CombatRules.ManaSlimeManaDrain);
            Assert.AreEqual(0.9f, CombatRules.BodyFollowDistance);
            Assert.AreEqual(10f, CombatRules.TargetLookRange);
            Assert.AreEqual(25f, CombatRules.TargetLookConeDegrees);
            Assert.AreEqual("You are down - a teammate must carry you to the Floor 1 exit", CombatRules.DownedText);
            Assert.AreEqual("HP: 100/100", CombatRules.FormatHpLine(100f, 100f));
            Assert.AreEqual("HP: 0/100", CombatRules.FormatHpLine(-3f, 100f));
            Assert.AreEqual("HP: 50/100", CombatRules.FormatHpLine(49.2f, 100f));
        }

        [Test]
        public void ResolveExitPrompt_CarryingBody_OnFloor1_UsesRevivePrompt()
        {
            Assert.IsFalse(DungeonRules.ResolveExitPrompt(false, 1, true, 2).HasTarget);
            DungeonPrompt revive = DungeonRules.ResolveExitPrompt(true, 1, true, 2);
            Assert.IsTrue(revive.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Revive, revive.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, revive.Status);
            Assert.AreEqual("Revive Player 2 at the shrine: [E]", revive.Text);

            DungeonPrompt wrongFloor = DungeonRules.ResolveExitPrompt(true, 2, true, 2);
            Assert.AreEqual(DungeonPromptKind.Exit, wrongFloor.Kind);
            Assert.AreEqual(DungeonActionResult.NotOnFloor, wrongFloor.Status);
            Assert.AreEqual("Exit: Only on Floor 1", wrongFloor.Text);

            DungeonPrompt normal = DungeonRules.ResolveExitPrompt(true, 1, false, 0);
            Assert.AreEqual(DungeonPromptKind.Exit, normal.Kind);
            Assert.AreEqual("Exit to home: [E] Extract", normal.Text);

            Assert.AreEqual("Exit to home: [E] Extract", DungeonRules.ResolveExitPrompt(true, 1, true, 0).Text, "Body number 0 falls back to extract.");
            Assert.AreEqual("Revive Player 3 at the shrine: [E]", DungeonRules.ResolveExitPrompt(true, 1, true, 3).Text);
        }

        [Test]
        public void ResolveBodyPrompt_RulesAndTexts()
        {
            Assert.IsFalse(CombatRules.ResolveBodyPrompt(false, 1, 1, true, true, 2, false).HasTarget);
            Assert.IsFalse(CombatRules.ResolveBodyPrompt(true, 2, 1, true, true, 2, false).HasTarget);
            Assert.IsFalse(CombatRules.ResolveBodyPrompt(true, 1, 1, true, false, 2, false).HasTarget);
            Assert.IsFalse(CombatRules.ResolveBodyPrompt(true, 1, 1, false, true, 2, false).HasTarget);
            Assert.IsFalse(CombatRules.ResolveBodyPrompt(true, 1, 1, true, true, 0, false).HasTarget);

            DungeonPrompt carry = CombatRules.ResolveBodyPrompt(true, 1, 1, true, true, 2, false);
            Assert.IsTrue(carry.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Body, carry.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, carry.Status);
            Assert.AreEqual("Carry Player 2's body: [E]", carry.Text);

            DungeonPrompt busy = CombatRules.ResolveBodyPrompt(true, 1, 1, true, true, 2, true);
            Assert.IsTrue(busy.HasTarget);
            Assert.IsFalse(busy.IsActionable);
            Assert.AreEqual(DungeonActionResult.AlreadyCarrying, busy.Status);
            Assert.AreEqual("Already carrying a body", busy.Text);

            Assert.AreEqual("Carrying Player 2's body - [E] Drop", CombatRules.CarryHintText(2));
            Assert.AreEqual("Carrying Player 1's body - [E] Drop", CombatRules.CarryHintText(1));
        }

        [Test]
        public void DungeonRules_BodyStatus_ReviveSpawn_AltarAwakened()
        {
            Assert.AreEqual(DungeonPlayerStatus.Body, (DungeonPlayerStatus)4);
            Assert.AreEqual("Down", DungeonRules.BodyStatusText);
            Assert.AreEqual("Down", DungeonRules.FormatStatusLine(DungeonPlayerStatus.Body));
            Assert.AreEqual("Floor: -", DungeonRules.FormatFloorLine(DungeonPlayerStatus.Body, 1));
            Assert.AreEqual("In dungeon", DungeonRules.FormatStatusLine(DungeonPlayerStatus.InDungeon));
            Assert.AreEqual("Dead", DungeonRules.FormatStatusLine(DungeonPlayerStatus.Dead));

            Assert.AreEqual(new Vector3(3.5f, 0.05f, 3.2f), DungeonRules.ReviveSpawnLocal);
            Assert.AreEqual(0f, DungeonRules.ReviveSpawnYaw);
            DungeonFloorLayout floor1 = DungeonGenerator.GenerateFloor(DungeonRules.SeedForDay(1), 1);
            DungeonCell entrance = floor1.GetCell(floor1.StartCellIndex);
            Vector3 expected = DungeonRules.CellCenter(1, entrance.X, entrance.Y) + new Vector3(3.5f, 0.05f, 3.2f);
            Vector3 actual = DungeonRules.ReviveSpawnPosition(floor1);
            Assert.AreEqual(expected.x, actual.x, 0.0001f);
            Assert.AreEqual(expected.y, actual.y, 0.0001f);
            Assert.AreEqual(expected.z, actual.z, 0.0001f);

            Assert.IsFalse(DungeonRules.ResolveFinaleAltarPrompt(false, 5, true).HasTarget);
            Assert.IsFalse(DungeonRules.ResolveFinaleAltarPrompt(true, 4, true).HasTarget);
            DungeonPrompt sealedPrompt = DungeonRules.ResolveFinaleAltarPrompt(true, 5);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, sealedPrompt.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, sealedPrompt.Status);
            Assert.AreEqual("The royal altar is silent.", sealedPrompt.Text);
            Assert.AreEqual(sealedPrompt.Text, DungeonRules.ResolveFinaleAltarPrompt(true, 5, false).Text);
            Assert.IsFalse(sealedPrompt.IsActionable);

            DungeonPrompt awake = DungeonRules.ResolveFinaleAltarPrompt(true, 5, true);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, awake.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, awake.Status);
            Assert.AreEqual("The royal altar hums, waiting for the royal blade.", awake.Text);
            Assert.AreEqual(DungeonRules.AltarAwakenedText, awake.Text);
            Assert.IsFalse(awake.IsActionable, "The royal blade ending belongs to Plan 8.");
        }

        [Test]
        public void MonsterPartPrompts_UseWeightAndCapacity()
        {
            Assert.AreEqual(0.5f, MonsterRules.PartWeight(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(0.25f, MonsterRules.PartWeight(MonsterPartKind.StormFeather));
            Assert.AreEqual(0.8f, MonsterRules.PartWeight(MonsterPartKind.WaterCrabShell));
            Assert.AreEqual(1.5f, MonsterRules.PartWeight(MonsterPartKind.WardenCrownShard));
            Assert.AreEqual(0f, MonsterRules.PartWeight(MonsterPartKind.None));
            Assert.AreEqual("Mana Slime Gel", MonsterRules.PartDisplayName(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual("Storm Feather", MonsterRules.PartDisplayName(MonsterPartKind.StormFeather));
            Assert.AreEqual("Water Crab Shell", MonsterRules.PartDisplayName(MonsterPartKind.WaterCrabShell));
            Assert.AreEqual("Warden Crown Shard", MonsterRules.PartDisplayName(MonsterPartKind.WardenCrownShard));

            Assert.IsFalse(MonsterRules.ResolvePartPrompt(true, true, 1, 1, MonsterPartKind.ManaSlimeGel, 2, 1f, 10f).HasTarget);
            Assert.IsFalse(MonsterRules.ResolvePartPrompt(false, false, 1, 1, MonsterPartKind.ManaSlimeGel, 2, 1f, 10f).HasTarget);
            Assert.IsFalse(MonsterRules.ResolvePartPrompt(false, true, 2, 1, MonsterPartKind.ManaSlimeGel, 2, 1f, 10f).HasTarget);
            Assert.IsFalse(MonsterRules.ResolvePartPrompt(false, true, 1, 1, MonsterPartKind.None, 2, 1f, 10f).HasTarget);

            DungeonPrompt take = MonsterRules.ResolvePartPrompt(false, true, 1, 1, MonsterPartKind.ManaSlimeGel, 2, 1f, 10f);
            Assert.IsTrue(take.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Part, take.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, take.Status);
            Assert.AreEqual("Take Mana Slime Gel x2 (1.0 kg): [E]", take.Text);

            DungeonPrompt heavy = MonsterRules.ResolvePartPrompt(false, true, 1, 1, MonsterPartKind.ManaSlimeGel, 2, 9.5f, 10f);
            Assert.IsFalse(heavy.IsActionable);
            Assert.AreEqual(DungeonActionResult.TooHeavy, heavy.Status);
            Assert.AreEqual("Monster part: Too heavy (carry 10.5/10.0)", heavy.Text);

            DungeonPrompt exact = MonsterRules.ResolvePartPrompt(false, true, 1, 1, MonsterPartKind.WardenCrownShard, 6, 1f, 10f);
            Assert.IsTrue(exact.IsActionable, "1.0 + 9.0 == capacity 10.0 fits.");
            Assert.AreEqual("Take Warden Crown Shard x6 (9.0 kg): [E]", exact.Text);
        }

        [Test]
        public void DungeonTypes_NewWireValues_AreAppended()
        {
            Assert.AreEqual(4, (int)DungeonPlayerStatus.Body);
            Assert.AreEqual(22, (int)DungeonActionResult.InvalidBody);
            Assert.AreEqual(23, (int)DungeonActionResult.BodyTaken);
            Assert.AreEqual(24, (int)DungeonActionResult.AlreadyCarrying);
            Assert.AreEqual(25, (int)DungeonActionResult.NotCarrying);
            Assert.AreEqual(26, (int)DungeonActionResult.CarryingBody);
            Assert.AreEqual(27, (int)DungeonActionResult.InvalidPart);
            Assert.AreEqual(28, (int)DungeonActionResult.PartTaken);
            Assert.AreEqual(7, (int)DungeonPromptKind.Body);
            Assert.AreEqual(8, (int)DungeonPromptKind.Part);
            Assert.AreEqual(9, (int)DungeonPromptKind.Revive);

            var three = new DungeonPlayerEntry(0UL, 2, DungeonPlayerStatus.Dead);
            Assert.AreEqual(ulong.MaxValue, DungeonPlayerEntry.NoCarrier);
            Assert.AreEqual(DungeonPlayerEntry.NoCarrier, three.CarrierClientId);
            var carried = new DungeonPlayerEntry(5UL, 1, DungeonPlayerStatus.Body, 3UL);
            Assert.AreEqual(3UL, carried.CarrierClientId);
            Assert.AreNotEqual(carried, three);
            Assert.AreEqual(new DungeonPlayerEntry(0UL, 2, DungeonPlayerStatus.Dead), three);

            Assert.IsFalse(DungeonRules.IsOut(DungeonPlayerStatus.Body));
            Assert.IsTrue(DungeonRules.IsOut(DungeonPlayerStatus.Dead));
            Assert.IsFalse(DungeonRules.AllPlayersOut(new[] { new DungeonPlayerEntry(0, 1, DungeonPlayerStatus.Body) }));
            Assert.IsFalse(DungeonRules.AllPlayersOut(new[] { new DungeonPlayerEntry(0, 1, DungeonPlayerStatus.Body), new DungeonPlayerEntry(1, 1, DungeonPlayerStatus.Extracted) }));
            Assert.IsTrue(DungeonRules.AllPlayersOut(new[] { new DungeonPlayerEntry(0, 1, DungeonPlayerStatus.Dead), new DungeonPlayerEntry(1, 1, DungeonPlayerStatus.Extracted) }));

            var part = new CarriedMonsterPart(MonsterPartKind.ManaSlimeGel, 2);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, part.PartKind);
            Assert.AreEqual((ushort)2, part.Count);
            Assert.AreEqual(new CarriedMonsterPart(MonsterPartKind.ManaSlimeGel, 2), part);

            var drop = new DungeonPartEntry(3, MonsterPartKind.StormFeather, 2, 1, new Vector3(1f, 2f, 3f));
            Assert.AreEqual((ushort)3, drop.DropId);
            Assert.AreEqual(MonsterPartKind.StormFeather, drop.PartKind);
            Assert.AreEqual((byte)2, drop.Floor);
            Assert.AreEqual((ushort)1, drop.Count);
            Assert.IsFalse(drop.Taken);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), drop.Position);
            Assert.AreEqual(new DungeonPartEntry(3, MonsterPartKind.StormFeather, 2, 1, new Vector3(1f, 2f, 3f)), drop);
        }
    }
}
