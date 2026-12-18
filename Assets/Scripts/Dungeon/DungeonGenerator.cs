using System.Collections.Generic;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Deterministic floor layout of a dungeon run (Plan 6). Every peer derives the same rooms,
    /// kinds and open door sides from the replicated run seed; floor 5 is the handmade finale.
    /// </summary>
    public sealed class DungeonFloorLayout
    {
        private readonly DungeonCell[] _cells;
        private readonly int[] _distances;

        public DungeonFloorLayout(int floor, DungeonCell[] cells, int startCellIndex, int stairsCellIndex, int[] distances)
        {
            Floor = floor;
            _cells = cells ?? new DungeonCell[0];
            _distances = distances ?? new int[0];
            StartCellIndex = startCellIndex;
            StairsCellIndex = stairsCellIndex;
        }

        public int Floor { get; }

        public IReadOnlyList<DungeonCell> Cells => _cells;

        public int CellCount => _cells.Length;

        public int StartCellIndex { get; }

        public int StairsCellIndex { get; }

        public bool HasStairs => StairsCellIndex >= 0;

        public DungeonCell GetCell(int index)
        {
            return index >= 0 && index < _cells.Length ? _cells[index] : default(DungeonCell);
        }

        public int GetDistance(int cellIndex)
        {
            return cellIndex >= 0 && cellIndex < _distances.Length ? _distances[cellIndex] : -1;
        }

        public int IndexOf(int x, int y)
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i].X == x && _cells[i].Y == y)
                {
                    return i;
                }
            }

            return -1;
        }

        public bool AreConnected(int a, int b)
        {
            if (a == b || a < 0 || b < 0 || a >= _cells.Length || b >= _cells.Length)
            {
                return false;
            }

            DungeonCell cellA = _cells[a];
            DungeonCell cellB = _cells[b];
            int dx = cellB.X - cellA.X;
            int dy = cellB.Y - cellA.Y;
            DungeonSides sideAB;
            DungeonSides sideBA;
            if (dx == 0 && dy == 1)
            {
                sideAB = DungeonSides.North;
                sideBA = DungeonSides.South;
            }
            else if (dx == 1 && dy == 0)
            {
                sideAB = DungeonSides.East;
                sideBA = DungeonSides.West;
            }
            else if (dx == 0 && dy == -1)
            {
                sideAB = DungeonSides.South;
                sideBA = DungeonSides.North;
            }
            else if (dx == -1 && dy == 0)
            {
                sideAB = DungeonSides.West;
                sideBA = DungeonSides.East;
            }
            else
            {
                return false;
            }

            return (cellA.OpenSides & sideAB) != 0 && (cellB.OpenSides & sideBA) != 0;
        }

        public int CountKind(DungeonRoomKind kind)
        {
            int count = 0;
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i].Kind == kind)
                {
                    count++;
                }
            }

            return count;
        }

        public bool IsConnectedFromStart()
        {
            if (_cells.Length == 0 || StartCellIndex < 0 || StartCellIndex >= _cells.Length)
            {
                return false;
            }

            bool[] visited = new bool[_cells.Length];
            var queue = new Queue<int>();
            visited[StartCellIndex] = true;
            queue.Enqueue(StartCellIndex);
            int reached = 1;
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                for (int next = 0; next < _cells.Length; next++)
                {
                    if (visited[next] || !AreConnected(current, next))
                    {
                        continue;
                    }

                    visited[next] = true;
                    queue.Enqueue(next);
                    reached++;
                }
            }

            return reached == _cells.Length;
        }
    }

    public sealed class DungeonRunLayout
    {
        private readonly DungeonFloorLayout[] _floors;

        public DungeonRunLayout(int seed, DungeonFloorLayout[] floors)
        {
            Seed = seed;
            _floors = floors ?? new DungeonFloorLayout[0];
        }

        public int Seed { get; }

        public IReadOnlyList<DungeonFloorLayout> Floors => _floors;

        public int FloorCount => _floors.Length;

        public DungeonFloorLayout GetFloor(int floor)
        {
            if (_floors.Length == 0)
            {
                return null;
            }

            return _floors[Mathf.Clamp(floor, 1, _floors.Length) - 1];
        }
    }

    /// <summary>
    /// Builds deterministic five-floor layouts from a run seed using an internal xorshift32 RNG
    /// (independent of UnityEngine.Random / System.Random so every peer agrees).
    /// </summary>
    public static class DungeonGenerator
    {
        private static readonly int[] DirX = { 0, 1, 0, -1 };
        private static readonly int[] DirY = { 1, 0, -1, 0 };
        private static readonly DungeonSides[] DirSide =
        {
            DungeonSides.North, DungeonSides.East, DungeonSides.South, DungeonSides.West,
        };
        private static readonly DungeonSides[] DirOpposite =
        {
            DungeonSides.South, DungeonSides.West, DungeonSides.North, DungeonSides.East,
        };

        private struct Node
        {
            public int X;
            public int Y;
            public DungeonSides Sides;
            public int Distance;
        }

        private struct Rng
        {
            private uint _state;

            public Rng(uint state)
            {
                _state = state == 0u ? 0x9E3779B9u : state;
            }

            public uint NextUInt()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return _state;
            }

            public int Next(int maxExclusive)
            {
                if (maxExclusive <= 1)
                {
                    return 0;
                }

                return (int)(NextUInt() % (uint)maxExclusive);
            }
        }

        public static DungeonRunLayout GenerateRun(int seed)
        {
            var floors = new DungeonFloorLayout[DungeonRules.FloorCount];
            for (int floor = 1; floor <= DungeonRules.FloorCount; floor++)
            {
                floors[floor - 1] = GenerateFloor(seed, floor);
            }

            return new DungeonRunLayout(seed, floors);
        }

        public static DungeonFloorLayout GenerateFloor(int seed, int floor)
        {
            int f = Mathf.Clamp(floor, 1, DungeonRules.FloorCount);
            if (f == DungeonRules.FinaleFloor)
            {
                return Finale(f);
            }

            uint state = unchecked((uint)seed) ^ unchecked((uint)(f * 977 + 0x9E3779B9));
            var rng = new Rng(state);
            int grid = DungeonRules.GridSize;
            int target = Mathf.Clamp(DungeonRules.RoomCountForFloor(f), 2, DungeonRules.MaxCells);
            var indexByCoord = new int[grid, grid];
            for (int y = 0; y < grid; y++)
            {
                for (int x = 0; x < grid; x++)
                {
                    indexByCoord[x, y] = -1;
                }
            }

            var nodes = new List<Node>(target);
            nodes.Add(new Node { X = 0, Y = 0, Sides = DungeonSides.None, Distance = 0 });
            indexByCoord[0, 0] = 0;

            var frontier = new List<Vector2Int>(DungeonRules.MaxCells);
            var neighborIndices = new List<int>(4);
            while (nodes.Count < target)
            {
                frontier.Clear();
                for (int y = 0; y < grid; y++)
                {
                    for (int x = 0; x < grid; x++)
                    {
                        if (indexByCoord[x, y] >= 0)
                        {
                            continue;
                        }

                        bool adjacent = false;
                        for (int d = 0; d < 4; d++)
                        {
                            int nx = x + DirX[d];
                            int ny = y + DirY[d];
                            if (nx >= 0 && nx < grid && ny >= 0 && ny < grid && indexByCoord[nx, ny] >= 0)
                            {
                                adjacent = true;
                                break;
                            }
                        }

                        if (adjacent)
                        {
                            frontier.Add(new Vector2Int(x, y));
                        }
                    }
                }

                if (frontier.Count == 0)
                {
                    break;
                }

                Vector2Int pick = frontier[rng.Next(frontier.Count)];
                neighborIndices.Clear();
                for (int d = 0; d < 4; d++)
                {
                    int nx = pick.x + DirX[d];
                    int ny = pick.y + DirY[d];
                    if (nx >= 0 && nx < grid && ny >= 0 && ny < grid && indexByCoord[nx, ny] >= 0)
                    {
                        neighborIndices.Add(indexByCoord[nx, ny]);
                    }
                }

                neighborIndices.Sort();
                int neighborIndex = neighborIndices[rng.Next(neighborIndices.Count)];
                Vector2Int neighborPos = new Vector2Int(nodes[neighborIndex].X, nodes[neighborIndex].Y);
                int dx = pick.x - neighborPos.x;
                int dy = pick.y - neighborPos.y;
                int dir = -1;
                for (int d = 0; d < 4; d++)
                {
                    if (DirX[d] == dx && DirY[d] == dy)
                    {
                        dir = d;
                        break;
                    }
                }

                Node neighbor = nodes[neighborIndex];
                neighbor.Sides |= DirSide[dir];
                nodes[neighborIndex] = neighbor;

                int newIndex = nodes.Count;
                nodes.Add(new Node { X = pick.x, Y = pick.y, Sides = DirOpposite[dir], Distance = neighbor.Distance + 1 });
                indexByCoord[pick.x, pick.y] = newIndex;
            }

            int stairsIndex = 0;
            int bestDistance = -1;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].Distance > bestDistance)
                {
                    bestDistance = nodes[i].Distance;
                    stairsIndex = i;
                }
            }

            var candidates = new List<int>();
            for (int i = 1; i < nodes.Count; i++)
            {
                if (i != stairsIndex)
                {
                    candidates.Add(i);
                }
            }

            int treasureIndex = candidates.Count > 0 ? candidates[rng.Next(candidates.Count)] : -1;

            var cells = new DungeonCell[nodes.Count];
            var distances = new int[nodes.Count];
            DungeonRoomKind startKind = f == 1 ? DungeonRoomKind.Entrance : DungeonRoomKind.Start;
            for (int i = 0; i < nodes.Count; i++)
            {
                DungeonRoomKind kind;
                if (i == 0)
                {
                    kind = startKind;
                }
                else if (i == stairsIndex)
                {
                    kind = DungeonRoomKind.Stairs;
                }
                else if (i == treasureIndex)
                {
                    kind = DungeonRoomKind.Treasure;
                }
                else
                {
                    kind = DungeonRoomKind.Combat;
                }

                cells[i] = new DungeonCell(nodes[i].X, nodes[i].Y, kind, nodes[i].Sides);
                distances[i] = nodes[i].Distance;
            }

            return new DungeonFloorLayout(f, cells, 0, stairsIndex, distances);
        }

        private static DungeonFloorLayout Finale(int floor)
        {
            return new DungeonFloorLayout(
                floor,
                new[] { new DungeonCell(0, 0, DungeonRoomKind.Finale, DungeonSides.None) },
                0,
                -1,
                new[] { 0 });
        }
    }
}
