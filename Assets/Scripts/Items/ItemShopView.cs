using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Marker component for an item shop station in the greybox world (Plan 5). Sits on the
    /// station's collider object; ItemInteractor reads OfferKind/ItemId to resolve the prompt.
    /// </summary>
    public sealed class ItemShopView : MonoBehaviour
    {
        [SerializeField] private ShopOfferKind offerKind = ShopOfferKind.None;
        [SerializeField] private string itemId = string.Empty;

        public ShopOfferKind OfferKind => offerKind;

        public string ItemId => itemId;

        public void Configure(ShopOfferKind kind, string id = "")
        {
            offerKind = kind;
            itemId = id ?? string.Empty;
        }
    }
}
