using System;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    // Combat/monster data types shared by CombatRules, MonsterRules, MonsterDefinition, MonsterDatabase,
    // PlayerCombat, MonsterAgent and MonsterDirector (Midnight Harvest — Plan 7).
    public enum MonsterKind : byte
    {
        None = 0,
        ManaSlime = 1,
        StormBird = 2,
        WaterCrab = 3,
        RoyalWarden = 4,
    }

    public enum MonsterSkillKind : byte
    {
        None = 0,
        ManaBite = 1,
        GustBolt = 2,
        WaterJet = 3,
        RoyalSlam = 4,
        BloodNova = 5,
    }

    public enum MonsterAiState : byte
    {
        Patrol = 0,
        Chase = 1,
        Attack = 2,
        Return = 3,
        Dead = 4,
    }

    public enum MonsterPartKind : byte
    {
        None = 0,
        ManaSlimeGel = 1,
        StormFeather = 2,
        WaterCrabShell = 3,
        WardenCrownShard = 4,
    }

    public enum AttackResult : byte
    {
        Ok = 0,
        NotServer = 1,
        NotActive = 2,
        NotAllowed = 3,
        OnCooldown = 4,
        CarryingBody = 5,
        Miss = 6,
    }

    /// <summary>
    /// One carried monster-part stack on the wire (Plan 7). Parts are stored as stacks per kind so
    /// the inventory list stays tiny while weight/count derive from MonsterRules.
    /// </summary>
    public struct CarriedMonsterPart : INetworkSerializable, IEquatable<CarriedMonsterPart>
    {
        public MonsterPartKind PartKind;
        public ushort Count;

        public CarriedMonsterPart(MonsterPartKind kind, int count)
        {
            PartKind = kind;
            Count = (ushort)Math.Max(0, Math.Min(ushort.MaxValue, count));
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref PartKind);
            serializer.SerializeValue(ref Count);
        }

        public bool Equals(CarriedMonsterPart other)
        {
            return PartKind == other.PartKind && Count == other.Count;
        }

        public override bool Equals(object obj)
        {
            return obj is CarriedMonsterPart other && Equals(other);
        }

        public override int GetHashCode()
        {
            return ((int)PartKind * 397) ^ Count;
        }
    }

    /// <summary>
    /// Replicated monster-part pickup spawned when a monster dies (Plan 7). Mode is a stack of one
    /// part kind dropped at the death position on a floor.
    /// </summary>
    public struct DungeonPartEntry : INetworkSerializable, IEquatable<DungeonPartEntry>
    {
        public ushort DropId;
        public MonsterPartKind PartKind;
        public byte Floor;
        public ushort Count;
        public Vector3 Position;
        public bool Taken;

        public DungeonPartEntry(int dropId, MonsterPartKind partKind, int floor, int count, Vector3 position, bool taken = false)
        {
            DropId = (ushort)Math.Max(0, Math.Min(ushort.MaxValue, dropId));
            PartKind = partKind;
            Floor = (byte)Math.Max(1, Math.Min(DungeonRules.FloorCount, floor));
            Count = (ushort)Math.Max(0, Math.Min(ushort.MaxValue, count));
            Position = position;
            Taken = taken;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref DropId);
            serializer.SerializeValue(ref PartKind);
            serializer.SerializeValue(ref Floor);
            serializer.SerializeValue(ref Count);
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Taken);
        }

        public bool Equals(DungeonPartEntry other)
        {
            return DropId == other.DropId && PartKind == other.PartKind && Floor == other.Floor
                && Count == other.Count && Position == other.Position && Taken == other.Taken;
        }

        public override bool Equals(object obj)
        {
            return obj is DungeonPartEntry other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = DropId;
                hash = hash * 397 ^ (int)PartKind;
                hash = hash * 397 ^ Floor;
                hash = hash * 397 ^ Count;
                hash = hash * 397 ^ Position.GetHashCode();
                hash = hash * 397 ^ (Taken ? 1 : 0);
                return hash;
            }
        }
    }
}
