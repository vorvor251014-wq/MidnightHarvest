using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Marker for a relic pickup object in the dungeon (Plan 6). Bound to one replicated relic
    /// entry (RelicId/Floor) by DungeonRunView.
    /// </summary>
    public sealed class DungeonRelicView : MonoBehaviour
    {
        [SerializeField] private ushort relicId = 0;
        [SerializeField] private byte floor = 1;

        public ushort RelicId => relicId;

        public int Floor => floor;

        public void Configure(int id, int floorNumber)
        {
            relicId = (ushort)Mathf.Clamp(id, 0, ushort.MaxValue);
            floor = (byte)Mathf.Clamp(floorNumber, 1, DungeonRules.FloorCount);
        }
    }
}
