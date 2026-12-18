using System;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Data-driven definition of one gear item (Midnight Harvest — Plan 5). All stats, pros and
    /// cons live in the asset (Assets/Resources/Items/*.asset) so balance and new items are data
    /// changes, not code changes. Rules stay in ItemRules.
    /// </summary>
    [CreateAssetMenu(menuName = "ChromaDemo/Item Definition", fileName = "Item")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [SerializeField] private string id = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private string description = string.Empty;
        [SerializeField] private ItemRarity rarity = ItemRarity.Common;
        [SerializeField] private ItemType type = ItemType.Passive;
        [SerializeField] private ItemEffectKind effect = ItemEffectKind.None;
        [SerializeField] private float weight = 1f;
        [SerializeField] private float manaCost = 0f;
        [SerializeField] private float radius = 0f;
        [SerializeField] private float interval = 0f;
        [SerializeField] private float manaRegenBonus = 0f;
        [SerializeField] private int price = 0;
        [SerializeField] private string pros = string.Empty;
        [SerializeField] private string cons = string.Empty;

        public string Id => id;

        public string DisplayName => displayName;

        public string Description => description;

        public ItemRarity Rarity => rarity;

        public ItemType Type => type;

        public ItemEffectKind Effect => effect;

        public float Weight => weight;

        public float ManaCost => manaCost;

        public float Radius => radius;

        public float Interval => interval;

        public float ManaRegenBonus => manaRegenBonus;

        public int Price => price;

        public string Pros => pros;

        public string Cons => cons;

        public void Configure(
            string id,
            string displayName,
            string description,
            ItemRarity rarity,
            ItemType type,
            ItemEffectKind effect,
            float weight,
            float manaCost,
            float radius,
            float interval,
            float manaRegenBonus,
            int price,
            string pros,
            string cons)
        {
            this.id = id ?? string.Empty;
            this.displayName = displayName ?? string.Empty;
            this.description = description ?? string.Empty;
            this.rarity = rarity;
            this.type = type;
            this.effect = effect;
            this.weight = Math.Max(0f, weight);
            this.manaCost = Math.Max(0f, manaCost);
            this.radius = Math.Max(0f, radius);
            this.interval = Math.Max(0f, interval);
            this.manaRegenBonus = Math.Max(0f, manaRegenBonus);
            this.price = Math.Max(0, price);
            this.pros = pros ?? string.Empty;
            this.cons = cons ?? string.Empty;
        }
    }
}
