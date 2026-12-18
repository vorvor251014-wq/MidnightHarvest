using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Per-room greybox presenter (Plan 6). Lives on each dungeon room prefab root and toggles the
    /// closed walls / doorway frames for the four sides according to the generated layout.
    /// Door frames are only shown for North and East open sides so shared boundaries never
    /// z-fight (each open edge is rendered by the south/west cell of the pair).
    /// </summary>
    public sealed class DungeonRoomView : MonoBehaviour
    {
        [SerializeField] private GameObject[] walls = new GameObject[0];
        [SerializeField] private GameObject[] frames = new GameObject[0];

        public DungeonSides OpenSides { get; private set; }

        public void Configure(GameObject[] wallObjects, GameObject[] frameObjects)
        {
            walls = CopyFour(wallObjects);
            frames = CopyFour(frameObjects);
        }

        public void ApplyOpenSides(DungeonSides openSides)
        {
            OpenSides = openSides;
            for (int i = 0; i < 4; i++)
            {
                DungeonSides side = (DungeonSides)(1 << i);
                bool open = (openSides & side) != 0;
                if (walls != null && i < walls.Length && walls[i] != null)
                {
                    walls[i].SetActive(!open);
                }

                bool showFrame = open && (side == DungeonSides.North || side == DungeonSides.East);
                if (frames != null && i < frames.Length && frames[i] != null)
                {
                    frames[i].SetActive(showFrame);
                }
            }
        }

        public bool IsWallActive(DungeonSides side)
        {
            int index = SideIndex(side);
            return walls != null && index >= 0 && index < walls.Length && walls[index] != null && walls[index].activeSelf;
        }

        public bool IsFrameActive(DungeonSides side)
        {
            int index = SideIndex(side);
            return frames != null && index >= 0 && index < frames.Length && frames[index] != null && frames[index].activeSelf;
        }

        private static GameObject[] CopyFour(GameObject[] source)
        {
            var copy = new GameObject[4];
            if (source != null)
            {
                for (int i = 0; i < 4 && i < source.Length; i++)
                {
                    copy[i] = source[i];
                }
            }

            return copy;
        }

        private static int SideIndex(DungeonSides side)
        {
            switch (side)
            {
                case DungeonSides.North:
                    return 0;
                case DungeonSides.East:
                    return 1;
                case DungeonSides.South:
                    return 2;
                case DungeonSides.West:
                    return 3;
                default:
                    return -1;
            }
        }
    }
}
