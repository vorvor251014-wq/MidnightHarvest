using System;
using Unity.Netcode;

namespace ChromaDemo
{
    // Data types shared by the dungeon system (Midnight Harvest — Plan 6).
    // Pure C# + NGO serialization; no Unity scene state lives here.
    public enum DungeonPlayerStatus : byte
    {
        None = 0,
        InDungeon = 1,
        Extracted = 2,
        Dead = 3,
        Body = 4,
    }

    public enum DungeonRoomKind : byte
    {
        Entrance = 0,
        Start = 1,
        Combat = 2,
        Treasure = 3,
        Stairs = 4,
        Finale = 5,
    }

    [Flags]
    public enum DungeonSides : byte
    {
        None = 0,
        North = 1,
        East = 2,
        South = 4,
        West = 8,
    }

    public enum DungeonStairsDirection : byte
    {
        Down = 0,
        Up = 1,
    }

    public enum DungeonVendorKind : byte
    {
        None = 0,
        SellRelics = 1,
        Shop = 2,
    }

    public enum DungeonActionResult
    {
        Ok = 0,
        NotServer = 1,
        NotActive = 2,
        NotInDungeon = 3,
        NotOnFloor = 4,
        AlreadyOut = 5,
        AtTop = 6,
        AtBottom = 7,
        InvalidRelic = 8,
        RelicTaken = 9,
        TooHeavy = 10,
        NoParticipant = 11,
        NoRelics = 12,
        GameOver = 13,
        NoInventory = 14,
        NoEconomy = 15,
        InvalidOffer = 16,
        InvalidItem = 17,
        AlreadyOwned = 18,
        InsufficientFunds = 19,
        Overweight = 20,
        MaxBagLevel = 21,
        InvalidBody = 22,
        BodyTaken = 23,
        AlreadyCarrying = 24,
        NotCarrying = 25,
        CarryingBody = 26,
        InvalidPart = 27,
        PartTaken = 28,
        EndingAlreadyClaimed = 29,
        AltarSealed = 30,
    }

    public enum DungeonPromptKind : byte
    {
        None = 0,
        Exit = 1,
        Stairs = 2,
        Relic = 3,
        VendorSell = 4,
        VendorShop = 5,
        FinaleAltar = 6,
        Body = 7,
        Part = 8,
        Revive = 9,
    }

    /// <summary>
    /// What the dungeon HUD should show for the interactable the local player is looking at.
    /// </summary>
    public readonly struct DungeonPrompt
    {
        public static readonly DungeonPrompt None = new DungeonPrompt(false, DungeonPromptKind.None, DungeonActionResult.Ok, string.Empty);

        public readonly bool HasTarget;
        public readonly DungeonPromptKind Kind;
        public readonly DungeonActionResult Status;
        public readonly string Text;

        public bool IsActionable => HasTarget && Status == DungeonActionResult.Ok;

        public DungeonPrompt(bool hasTarget, DungeonPromptKind kind, DungeonActionResult status, string text)
        {
            HasTarget = hasTarget;
            Kind = kind;
            Status = status;
            Text = text ?? string.Empty;
        }
    }

    /// <summary>
    /// One room cell inside a floor layout (grid coordinate 0..2, kind and open door sides).
    /// </summary>
    public readonly struct DungeonCell : IEquatable<DungeonCell>
    {
        public readonly byte X;
        public readonly byte Y;
        public readonly DungeonRoomKind Kind;
        public readonly DungeonSides OpenSides;

        public DungeonCell(int x, int y, DungeonRoomKind kind, DungeonSides openSides)
        {
            X = (byte)Math.Max(0, Math.Min(255, x));
            Y = (byte)Math.Max(0, Math.Min(255, y));
            Kind = kind;
            OpenSides = openSides;
        }

        public bool Equals(DungeonCell other)
        {
            return X == other.X && Y == other.Y && Kind == other.Kind && OpenSides == other.OpenSides;
        }

        public override bool Equals(object obj)
        {
            return obj is DungeonCell other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X * 397 ^ Y;
                hash = hash * 397 ^ (int)Kind;
                hash = hash * 397 ^ (int)OpenSides;
                return hash;
            }
        }

        public override string ToString()
        {
            return "(" + X + "," + Y + ") " + Kind + " " + OpenSides;
        }
    }

    /// <summary>
    /// One carried dungeon relic on the wire. Only the floor it was found on is needed to
    /// derive its carry weight and special-money value through DungeonRules.
    /// </summary>
    public struct CarriedRelic : INetworkSerializable, IEquatable<CarriedRelic>
    {
        public byte Floor;

        public CarriedRelic(int floor)
        {
            Floor = (byte)Math.Max(1, Math.Min(DungeonRules.FloorCount, floor));
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Floor);
        }

        public bool Equals(CarriedRelic other)
        {
            return Floor == other.Floor;
        }

        public override bool Equals(object obj)
        {
            return obj is CarriedRelic other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Floor;
        }
    }

    /// <summary>
    /// Replicated state of one player during a dungeon run.
    /// </summary>
    public struct DungeonPlayerEntry : INetworkSerializable, IEquatable<DungeonPlayerEntry>
    {
        public const ulong NoCarrier = ulong.MaxValue;

        public ulong ClientId;
        public byte Floor;
        public DungeonPlayerStatus Status;
        public ulong CarrierClientId;

        public DungeonPlayerEntry(ulong clientId, int floor, DungeonPlayerStatus status, ulong carrierClientId = NoCarrier)
        {
            ClientId = clientId;
            Floor = (byte)Math.Max(0, Math.Min(255, floor));
            Status = status;
            CarrierClientId = carrierClientId;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Floor);
            serializer.SerializeValue(ref Status);
            serializer.SerializeValue(ref CarrierClientId);
        }

        public bool Equals(DungeonPlayerEntry other)
        {
            return ClientId == other.ClientId && Floor == other.Floor && Status == other.Status && CarrierClientId == other.CarrierClientId;
        }

        public override bool Equals(object obj)
        {
            return obj is DungeonPlayerEntry other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = ClientId.GetHashCode();
                hash = hash * 397 ^ Floor;
                hash = hash * 397 ^ (int)Status;
                hash = hash * 397 ^ CarrierClientId.GetHashCode();
                return hash;
            }
        }
    }

    /// <summary>
    /// Replicated state of one relic pickup spawned by the current run.
    /// </summary>
    public struct DungeonRelicEntry : INetworkSerializable, IEquatable<DungeonRelicEntry>
    {
        public ushort RelicId;
        public byte Floor;
        public byte CellIndex;
        public byte Slot;
        public bool Taken;

        public DungeonRelicEntry(int relicId, int floor, int cellIndex, int slot, bool taken = false)
        {
            RelicId = (ushort)Math.Max(0, Math.Min(ushort.MaxValue, relicId));
            Floor = (byte)Math.Max(0, Math.Min(255, floor));
            CellIndex = (byte)Math.Max(0, Math.Min(255, cellIndex));
            Slot = (byte)Math.Max(0, Math.Min(255, slot));
            Taken = taken;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref RelicId);
            serializer.SerializeValue(ref Floor);
            serializer.SerializeValue(ref CellIndex);
            serializer.SerializeValue(ref Slot);
            serializer.SerializeValue(ref Taken);
        }

        public bool Equals(DungeonRelicEntry other)
        {
            return RelicId == other.RelicId && Floor == other.Floor && CellIndex == other.CellIndex
                && Slot == other.Slot && Taken == other.Taken;
        }

        public override bool Equals(object obj)
        {
            return obj is DungeonRelicEntry other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = RelicId;
                hash = hash * 397 ^ Floor;
                hash = hash * 397 ^ CellIndex;
                hash = hash * 397 ^ Slot;
                hash = hash * 397 ^ (Taken ? 1 : 0);
                return hash;
            }
        }
    }
}
