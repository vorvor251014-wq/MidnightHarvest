using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Marker for a dungeon stair pad (Plan 6). Direction tells DungeonInteractor whether E
    /// descends to the next floor or ascends to the previous one.
    /// </summary>
    public sealed class DungeonStairsView : MonoBehaviour
    {
        [SerializeField] private DungeonStairsDirection direction = DungeonStairsDirection.Down;

        public DungeonStairsDirection Direction => direction;

        public void Configure(DungeonStairsDirection value)
        {
            direction = value;
        }
    }
}
