using System;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Data-driven definition of one monster kind (Midnight Harvest — Plan 7). Stats, skill and
    /// drop table live in the asset (Assets/Resources/Monsters/*.asset) so balance and new monsters
    /// are data changes, not code changes.
    /// </summary>
    [CreateAssetMenu(menuName = "ChromaDemo/Monster Definition", fileName = "Monster")]
    public sealed class MonsterDefinition : ScriptableObject
    {
        [SerializeField] private string id = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private string description = string.Empty;
        [SerializeField] private MonsterKind kind = MonsterKind.None;
        [SerializeField] private MonsterSkillKind skill = MonsterSkillKind.None;
        [SerializeField] private float baseHp = 10f;
        [SerializeField] private float hpPerLevel = 0f;
        [SerializeField] private float baseDamage = 1f;
        [SerializeField] private float damagePerLevel = 0f;
        [SerializeField] private float moveSpeed = 2f;
        [SerializeField] private float attackRange = 2f;
        [SerializeField] private float attackIntervalSeconds = 1.5f;
        [SerializeField] private float windupSeconds = 0.3f;
        [SerializeField] private float aggroRange = 6f;
        [SerializeField] private float leashRange = 5.5f;
        [SerializeField] private MonsterPartKind dropPart = MonsterPartKind.None;
        [SerializeField] private int dropMin = 0;
        [SerializeField] private int dropMax = 0;
        [SerializeField] private float dropChance = 1f;

        public string Id => id;

        public string DisplayName => displayName;

        public string Description => description;

        public MonsterKind Kind => kind;

        public MonsterSkillKind Skill => skill;

        public float BaseHp => baseHp;

        public float HpPerLevel => hpPerLevel;

        public float BaseDamage => baseDamage;

        public float DamagePerLevel => damagePerLevel;

        public float MoveSpeed => moveSpeed;

        public float AttackRange => attackRange;

        public float AttackIntervalSeconds => attackIntervalSeconds;

        public float WindupSeconds => windupSeconds;

        public float AggroRange => aggroRange;

        public float LeashRange => leashRange;

        public MonsterPartKind DropPart => dropPart;

        public int DropMin => dropMin;

        public int DropMax => dropMax;

        public float DropChance => dropChance;

        public void Configure(
            string newId,
            string newDisplayName,
            string newDescription,
            MonsterKind newKind,
            MonsterSkillKind newSkill,
            float newBaseHp,
            float newHpPerLevel,
            float newBaseDamage,
            float newDamagePerLevel,
            float newMoveSpeed,
            float newAttackRange,
            float newAttackInterval,
            float newWindup,
            float newAggroRange,
            float newLeashRange,
            MonsterPartKind newDropPart,
            int newDropMin,
            int newDropMax,
            float newDropChance)
        {
            id = newId ?? string.Empty;
            displayName = newDisplayName ?? string.Empty;
            description = newDescription ?? string.Empty;
            kind = newKind;
            skill = newSkill;
            baseHp = Math.Max(0f, newBaseHp);
            hpPerLevel = Math.Max(0f, newHpPerLevel);
            baseDamage = Math.Max(0f, newBaseDamage);
            damagePerLevel = Math.Max(0f, newDamagePerLevel);
            moveSpeed = Math.Max(0f, newMoveSpeed);
            attackRange = Math.Max(0f, newAttackRange);
            attackIntervalSeconds = Math.Max(0f, newAttackInterval);
            windupSeconds = Math.Max(0f, newWindup);
            aggroRange = Math.Max(0f, newAggroRange);
            leashRange = Math.Max(0f, newLeashRange);
            dropPart = newDropPart;
            dropMin = Math.Max(0, newDropMin);
            dropMax = Math.Max(dropMin, newDropMax);
            dropChance = Mathf.Clamp01(newDropChance);
        }
    }
}
