using UnityEngine;
using UnityEngine.EventSystems;

namespace ChromaDemo
{
    /// <summary>
    /// uGUI drag handler for one Inventory gear slot: dragging an item out of the Inventory panel
    /// drops that item through the server-authoritative PlayerInventory.RequestDropItem intent.
    /// Releasing inside the panel cancels the drag. Attached to each GearSlot_i by InventoryWindow.
    /// </summary>
    public sealed class InventorySlotDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private InventoryWindow _window;
        private int _slotIndex;

        public void Configure(InventoryWindow window, int slotIndex)
        {
            _window = window;
            _slotIndex = slotIndex;
        }

        /// <summary>Clicking a filled slot selects that item as the held hand item (server-authoritative).</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (_window != null)
            {
                _window.ClickSlot(_slotIndex);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_window != null)
            {
                _window.BeginSlotDrag(_slotIndex, eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_window != null)
            {
                _window.UpdateSlotDrag(eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_window != null)
            {
                _window.EndSlotDrag(eventData);
            }
        }
    }
}
