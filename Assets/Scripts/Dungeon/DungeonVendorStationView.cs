using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Marker for a mysterious-vendor station in the floor-1 entrance room (Plan 6). SellRelics
    /// stations trade carried relics for special money; Shop stations sell gear/potions/bag
    /// upgrades for special money (same offers as the home ItemShop).
    /// </summary>
    public sealed class DungeonVendorStationView : MonoBehaviour
    {
        [SerializeField] private DungeonVendorKind kind = DungeonVendorKind.None;
        [SerializeField] private ShopOfferKind offerKind = ShopOfferKind.None;
        [SerializeField] private string itemId = string.Empty;

        public DungeonVendorKind Kind => kind;

        public ShopOfferKind OfferKind => offerKind;

        public string ItemId => itemId;

        public void Configure(DungeonVendorKind vendorKind, ShopOfferKind shopKind = ShopOfferKind.None, string id = "")
        {
            kind = vendorKind;
            offerKind = shopKind;
            itemId = id ?? string.Empty;
        }
    }
}
