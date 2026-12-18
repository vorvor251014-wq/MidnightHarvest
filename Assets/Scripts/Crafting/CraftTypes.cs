using System;

namespace ChromaDemo
{
    // Crafting data types shared by RecipeDefinition, RecipeDatabase, CraftRules, CraftingHud
    // and PlayerInventory (Midnight Harvest — Plan 8). Pure C#; no scene state lives here.
    public enum CraftIngredientKind : byte
    {
        None = 0,
        MonsterPart = 1,
        Rice = 2,
    }

    public enum CraftOutputKind : byte
    {
        None = 0,
        Gear = 1,
        Fertilizer = 2,
        ManaPotion = 3,
    }

    /// <summary>One ingredient row of a recipe: a monster part stack or team rice.</summary>
    [Serializable]
    public struct CraftIngredient
    {
        public CraftIngredientKind Kind;
        public MonsterPartKind Part;
        public ushort Count;

        public CraftIngredient(CraftIngredientKind kind, MonsterPartKind part, int count)
        {
            Kind = kind;
            Part = kind == CraftIngredientKind.MonsterPart ? part : MonsterPartKind.None;
            Count = (ushort)Math.Max(0, Math.Min(ushort.MaxValue, count));
        }

        public static CraftIngredient OfPart(MonsterPartKind part, int count)
        {
            return new CraftIngredient(CraftIngredientKind.MonsterPart, part, count);
        }

        public static CraftIngredient OfRice(int count)
        {
            return new CraftIngredient(CraftIngredientKind.Rice, MonsterPartKind.None, count);
        }
    }

    /// <summary>
    /// Snapshot of the crafter's inputs for CraftRules.CheckCraft: carried monster-part counts
    /// (indexed by MonsterPartKind), team rice stock, current weight/capacity and game-over flag.
    /// Works on the server and on clients (replicated state) for the workbench preview.
    /// </summary>
    public struct CraftContext
    {
        public const int PartKindCount = 5;

        public int[] PartCounts;
        public int RiceStock;
        public float Weight;
        public float Capacity;
        public bool GameOver;
    }

    /// <summary>What the HUD should show for the workbench the local player is looking at.</summary>
    public readonly struct CraftPrompt
    {
        public static readonly CraftPrompt None = new CraftPrompt(false, ItemActionResult.Ok, string.Empty);

        public readonly bool HasTarget;
        public readonly ItemActionResult Status;
        public readonly string Text;

        public bool IsActionable => HasTarget && Status == ItemActionResult.Ok;

        public CraftPrompt(bool hasTarget, ItemActionResult status, string text)
        {
            HasTarget = hasTarget;
            Status = status;
            Text = text ?? string.Empty;
        }
    }
}
