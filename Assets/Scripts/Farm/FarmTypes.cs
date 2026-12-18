using System;
using Unity.Netcode;

namespace ChromaDemo
{
    /// <summary>
    /// Data types shared by the farming system (Midnight Harvest — Plan 3).
    /// Pure C# + NGO serialization; no Unity scene state lives here.
    /// </summary>
    public enum FarmPlotStage : byte
    {
        Empty = 0,
        Seeded = 1,
        Watered = 2,
        Grown = 3,
    }

    public enum FarmAction
    {
        None = 0,
        Sow = 1,
        Water = 2,
        Fertilize = 3,
        Harvest = 4,
    }

    public enum FarmActionResult
    {
        Ok = 0,
        NotServer = 1,
        InvalidPlot = 2,
        FarmClosed = 3,
        WrongStage = 4,
        NoSeeds = 5,
        NoFertilizer = 6,
        PlotLocked = 7,
        AllPlotsUnlocked = 8,
        NotEnoughMoney = 9,
        NoEconomy = 10,
    }

    /// <summary>
    /// Replicated state of one farm plot. Unmanaged so it can live inside an NGO NetworkList.
    /// </summary>
    public struct FarmPlotState : INetworkSerializable, IEquatable<FarmPlotState>
    {
        public FarmPlotStage Stage;
        public bool Fertilized;

        public static readonly FarmPlotState Empty = new FarmPlotState(FarmPlotStage.Empty, false);

        public FarmPlotState(FarmPlotStage stage, bool fertilized)
        {
            Stage = stage;
            Fertilized = fertilized;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Stage);
            serializer.SerializeValue(ref Fertilized);
        }

        public bool Equals(FarmPlotState other)
        {
            return Stage == other.Stage && Fertilized == other.Fertilized;
        }

        public override bool Equals(object obj)
        {
            return obj is FarmPlotState other && Equals(other);
        }

        public override int GetHashCode()
        {
            return ((int)Stage * 397) ^ (Fertilized ? 1 : 0);
        }
    }

    /// <summary>
    /// What the HUD should show for the plot the local player is looking at.
    /// </summary>
    public readonly struct FarmPrompt
    {
        public static readonly FarmPrompt None = new FarmPrompt(false, -1, FarmAction.None, FarmActionResult.Ok, string.Empty);

        public readonly bool HasTarget;
        public readonly int PlotIndex;
        public readonly FarmAction Action;
        public readonly FarmActionResult Status;
        public readonly string Text;

        public bool IsActionable => HasTarget && Status == FarmActionResult.Ok;

        public FarmPrompt(bool hasTarget, int plotIndex, FarmAction action, FarmActionResult status, string text)
        {
            HasTarget = hasTarget;
            PlotIndex = plotIndex;
            Action = action;
            Status = status;
            Text = text;
        }
    }

    /// <summary>
    /// Server-side notification fired whenever a plot changes (overnight growth uses Action.None
    /// and EnvironmentActor as the actor).
    /// </summary>
    public readonly struct FarmPlotChange
    {
        public const ulong EnvironmentActor = ulong.MaxValue;

        public readonly int PlotIndex;
        public readonly FarmAction Action;
        public readonly FarmPlotState Previous;
        public readonly FarmPlotState Current;
        public readonly ulong ActorClientId;

        public FarmPlotChange(int plotIndex, FarmAction action, FarmPlotState previous, FarmPlotState current, ulong actorClientId)
        {
            PlotIndex = plotIndex;
            Action = action;
            Previous = previous;
            Current = current;
            ActorClientId = actorClientId;
        }
    }

    /// <summary>
    /// Server-side notification for a completed harvest; Plan 4/5 can hook this for selling or
    /// per-player inventory without touching the plot rules.
    /// </summary>
    public readonly struct FarmHarvest
    {
        public readonly int PlotIndex;
        public readonly ulong ActorClientId;
        public readonly int Amount;
        public readonly bool Fertilized;

        public FarmHarvest(int plotIndex, ulong actorClientId, int amount, bool fertilized)
        {
            PlotIndex = plotIndex;
            ActorClientId = actorClientId;
            Amount = amount;
            Fertilized = fertilized;
        }
    }
}
