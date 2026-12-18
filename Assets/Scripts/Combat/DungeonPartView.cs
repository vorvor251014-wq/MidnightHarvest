using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Marker for a monster-part pickup in the dungeon (Plan 7). Bound to one replicated
    /// DungeonPartEntry by DungeonRunView; DungeonInteractor raycasts its BoxCollider.
    /// </summary>
    public sealed class DungeonPartView : MonoBehaviour
    {
        [SerializeField] private ushort dropId = 0;
        [SerializeField] private MonsterPartKind partKind = MonsterPartKind.None;
        [SerializeField] private int count = 0;

        public ushort DropId => dropId;

        public MonsterPartKind PartKind => partKind;

        public int Count => count;

        public void Configure(int id, MonsterPartKind kind, int amount)
        {
            dropId = (ushort)Mathf.Clamp(id, 0, ushort.MaxValue);
            partKind = kind;
            count = Mathf.Max(0, amount);
        }
    }
}
