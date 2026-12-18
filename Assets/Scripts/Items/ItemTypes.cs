using System;
using Unity.Netcode;

namespace ChromaDemo
{
    // Item data types shared by ItemDefinition, ItemRules, ItemDatabase and PlayerInventory (Plan 5).
    public enum ItemRarity : byte
    {
        Common = 0,
        Legendary = 1,
        Mythic = 2,
    }

    public enum ItemType : byte
    {
        Passive = 0,
        Active = 1,
    }

    public enum ItemEffectKind : byte
    {
        None = 0,
        HarvestAll = 1,
        WaterAll = 2,
        WaterNearbyPulse = 3,
        ManaSiphon = 4,
        GustBurst = 5,
        CompostParts = 6,
    }

    public enum ShopOfferKind : byte
    {
        None = 0,
        Gear = 1,
        ManaPotion = 2,
        BagUpgrade = 3,
    }

    public enum ItemActionResult
    {
        Ok = 0,
        NotServer = 1,
        InvalidOffer = 2,
        InvalidItem = 3,
        AlreadyOwned = 4,
        Overweight = 5,
        InsufficientFunds = 6,
        NoEconomy = 7,
        GameOver = 8,
        NotInDungeon = 9,
        MaxBagLevel = 10,
        NoSelection = 11,
        NotActive = 12,
        NoMana = 13,
        NothingToDo = 14,
        NoFarm = 15,
        FarmClosed = 16,
        NoPotion = 17,
        ManaFull = 18,
        UnknownRecipe = 19,
        MissingIngredients = 20,
    }

    /// <summary>
    /// One carried gear item on the wire. Stores the item's index in ItemDatabase (sorted by Id)
    /// so the struct stays unmanaged without depending on Unity.Collections.
    /// </summary>
    public struct CarriedItem : INetworkSerializeByMemcpy, IEquatable<CarriedItem>
    {
        public ushort ItemIndex;

        public CarriedItem(int itemIndex)
        {
            ItemIndex = (ushort)(itemIndex < 0 ? 0 : itemIndex);
        }

        public bool Equals(CarriedItem other)
        {
            return ItemIndex == other.ItemIndex;
        }

        public override bool Equals(object obj)
        {
            return obj is CarriedItem other && Equals(other);
        }

        public override int GetHashCode()
        {
            return ItemIndex;
        }
    }

    /// <summary>
    /// What the HUD should show for the item shop station the local player is looking at.
    /// </summary>
    public readonly struct ShopPrompt
    {
        public static readonly ShopPrompt None = new ShopPrompt(false, ShopOfferKind.None, string.Empty, ItemActionResult.Ok, string.Empty);

        public readonly bool HasTarget;
        public readonly ShopOfferKind OfferKind;
        public readonly string ItemId;
        public readonly ItemActionResult Status;
        public readonly string Text;

        public bool IsActionable => HasTarget && Status == ItemActionResult.Ok;

        public ShopPrompt(bool hasTarget, ShopOfferKind offerKind, string itemId, ItemActionResult status, string text)
        {
            HasTarget = hasTarget;
            OfferKind = offerKind;
            ItemId = itemId ?? string.Empty;
            Status = status;
            Text = text ?? string.Empty;
        }
    }
}
