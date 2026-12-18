using System;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Client-side poll-diff binder for dungeon ambience state (Plan 6 audio hook): DungeonManager
    /// raises RunStarted/RunEnded/PlayerStateChanged/RelicTaken on the server only, but IsActive and
    /// LocalFloor are replicated NetworkVariables readable on every client. The first complete
    /// snapshot after bind/spawn is adopted silently (late-join rule); later changes drive
    /// AudioDirector:
    ///   IsActive false -> true  = enter dungeon ambience + "Dungeon" snapshot
    ///   IsActive true  -> false = back to day/night ambience + snapshot for the current phase
    ///   LocalFloor change       = depth layer weight (floor 1..5, finale = 1.0)
    /// </summary>
    public sealed class DungeonAudioBinder
    {
        private DungeonManager _dungeon;
        private bool _adopted;
        private bool _inDungeon;
        private int _floor;

        public DungeonManager BoundDungeon => _dungeon;
        public bool HasAdopted => _adopted;
        public bool InDungeon => _inDungeon;
        public int Floor => _floor;

        public void Bind(DungeonManager dungeon)
        {
            if (_dungeon == dungeon)
            {
                return;
            }

            _dungeon = dungeon;
            Reset();
        }

        public void Unbind()
        {
            _dungeon = null;
            Reset();
        }

        private void Reset()
        {
            _adopted = false;
            _inDungeon = false;
            _floor = 0;
        }

        /// <summary>Depth layer weight by floor: 0 at floor 0/1, rising linearly to 1 at the finale floor (5).</summary>
        public static float DepthWeightForFloor(int floor)
        {
            if (floor <= 1)
            {
                return 0f;
            }

            if (floor >= DungeonRules.FinaleFloor)
            {
                return 1f;
            }

            return Mathf.Clamp01((floor - 1) / (float)(DungeonRules.FinaleFloor - 1));
        }

        /// <summary>
        /// Polls the replicated dungeon state once per frame. onAdopted fires on the first complete
        /// snapshot (must be applied silently); the other callbacks fire only for later changes.
        /// </summary>
        public void Tick(Action<bool, int> onAdopted, Action<bool> onActiveChanged, Action<int> onFloorChanged)
        {
            DungeonManager dungeon = _dungeon;
            if (dungeon == null || !dungeon.IsSpawned)
            {
                if (_adopted)
                {
                    Reset();
                }

                return;
            }

            bool active = dungeon.IsActive;
            int floor = dungeon.LocalFloor;
            if (!_adopted)
            {
                _adopted = true;
                _inDungeon = active;
                _floor = floor;
                if (onAdopted != null)
                {
                    onAdopted(active, floor);
                }

                return;
            }

            bool activeChanged = active != _inDungeon;
            bool floorChanged = floor != _floor;
            _inDungeon = active;
            _floor = floor;
            if (activeChanged && onActiveChanged != null)
            {
                onActiveChanged(active);
            }

            if (floorChanged && onFloorChanged != null)
            {
                onFloorChanged(floor);
            }
        }
    }
}
