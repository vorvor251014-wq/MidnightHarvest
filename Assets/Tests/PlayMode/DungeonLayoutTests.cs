using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class DungeonLayoutTests
    {
        private static readonly int[] Seeds = { 1, 2, 3, 7, 17, 42, 99, 12345 };

        private static string Signature(DungeonFloorLayout layout)
        {
            var parts = new List<string>();
            for (int i = 0; i < layout.CellCount; i++)
            {
                DungeonCell cell = layout.GetCell(i);
                parts.Add(cell.X + "," + cell.Y + "," + (int)cell.Kind + "," + (int)cell.OpenSides);
            }
            return string.Join("|", parts);
        }

        [Test]
        public void GenerateFloor_IsDeterministic_AndVariesWithSeed()
        {
            for (int i = 0; i < Seeds.Length; i++)
            {
                int seed = Seeds[i];
                for (int floor = 1; floor <= 5; floor++)
                {
                    DungeonFloorLayout a = DungeonGenerator.GenerateFloor(seed, floor);
                    DungeonFloorLayout b = DungeonGenerator.GenerateFloor(seed, floor);
                    Assert.AreEqual(floor, a.Floor);
                    Assert.AreEqual(Signature(a), Signature(b), "Same seed and floor must produce the same layout.");
                    Assert.AreEqual(a.StartCellIndex, b.StartCellIndex);
                    Assert.AreEqual(a.StairsCellIndex, b.StairsCellIndex);
                }
            }

            var floor1Signatures = new HashSet<string>();
            for (int seed = 1; seed <= 20; seed++)
            {
                floor1Signatures.Add(Signature(DungeonGenerator.GenerateFloor(seed, 1)));
            }
            Assert.GreaterOrEqual(floor1Signatures.Count, 2, "Different seeds must vary the layout.");
        }

        [Test]
        public void GeneratedFloors_AreConnectedSpanningTrees_WithMatchingDoorsAndKinds()
        {
            for (int i = 0; i < Seeds.Length; i++)
            {
                int seed = Seeds[i];
                for (int floor = 1; floor <= 4; floor++)
                {
                    DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(seed, floor);
                    int expectedRooms = DungeonRules.RoomCountForFloor(floor);
                    Assert.AreEqual(expectedRooms, layout.CellCount, "seed " + seed + " floor " + floor);
                    Assert.AreEqual(0, layout.StartCellIndex);
                    DungeonCell start = layout.GetCell(0);
                    Assert.AreEqual(0, start.X);
                    Assert.AreEqual(0, start.Y);
                    Assert.AreEqual(floor == 1 ? DungeonRoomKind.Entrance : DungeonRoomKind.Start, start.Kind);
                    Assert.AreEqual(1, layout.CountKind(DungeonRoomKind.Stairs));
                    Assert.AreEqual(1, layout.CountKind(DungeonRoomKind.Treasure));
                    Assert.IsTrue(layout.HasStairs);
                    Assert.GreaterOrEqual(layout.StairsCellIndex, 1, "Stairs cannot be on the start cell.");
                    Assert.IsTrue(layout.IsConnectedFromStart(), "Every room must be reachable from the start.");
                    Assert.AreEqual(expectedRooms - 3, layout.CountKind(DungeonRoomKind.Combat), "Only start, stairs and one treasure cell are special; all remaining cells are Combat.");

                    DungeonCell stairs = layout.GetCell(layout.StairsCellIndex);
                    DungeonCell treasure = default(DungeonCell);
                    int treasureIndex = -1;
                    for (int c = 0; c < layout.CellCount; c++)
                    {
                        DungeonCell cell = layout.GetCell(c);
                        Assert.That(cell.X, Is.InRange(0, 2));
                        Assert.That(cell.Y, Is.InRange(0, 2));
                        Assert.AreEqual(c, layout.IndexOf(cell.X, cell.Y));
                        if (cell.Kind == DungeonRoomKind.Treasure)
                        {
                            treasure = cell;
                            treasureIndex = c;
                        }
                    }
                    Assert.GreaterOrEqual(treasureIndex, 1);
                    Assert.AreNotEqual(layout.StairsCellIndex, treasureIndex);
                    Assert.AreNotEqual((treasure.X, treasure.Y), (stairs.X, stairs.Y));
                }
            }
        }

        [Test]
        public void GeneratedFloors_OpenSides_AreSymmetric_EdgesFormTree_AndStairsIsFarthest()
        {
            (int dx, int dy, DungeonSides side, DungeonSides opposite)[] dirs =
            {
                (0, 1, DungeonSides.North, DungeonSides.South),
                (1, 0, DungeonSides.East, DungeonSides.West),
                (0, -1, DungeonSides.South, DungeonSides.North),
                (-1, 0, DungeonSides.West, DungeonSides.East),
            };

            for (int i = 0; i < Seeds.Length; i++)
            {
                int seed = Seeds[i];
                for (int floor = 1; floor <= 4; floor++)
                {
                    DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(seed, floor);
                    int edges = 0;
                    for (int c = 0; c < layout.CellCount; c++)
                    {
                        DungeonCell cell = layout.GetCell(c);
                        for (int d = 0; d < dirs.Length; d++)
                        {
                            if ((cell.OpenSides & dirs[d].side) == 0) continue;
                            int nx = cell.X + dirs[d].dx;
                            int ny = cell.Y + dirs[d].dy;
                            int other = layout.IndexOf(nx, ny);
                            Assert.GreaterOrEqual(other, 0, "An open door must lead to an existing room.");
                            Assert.AreNotEqual(c, other);
                            Assert.AreNotEqual(0, layout.GetCell(other).OpenSides & dirs[d].opposite, "Doors must match on both sides.");
                            Assert.IsTrue(layout.AreConnected(c, other));
                            if (c < other) edges++;
                        }
                    }
                    Assert.AreEqual(layout.CellCount - 1, edges, "Open doors must form a spanning tree (no loops).");
                    Assert.AreEqual(0, layout.GetDistance(layout.StartCellIndex));

                    int maxDistance = 0;
                    for (int c = 0; c < layout.CellCount; c++)
                    {
                        int dist = layout.GetDistance(c);
                        Assert.GreaterOrEqual(dist, 0);
                        if (dist > maxDistance) maxDistance = dist;
                    }
                    Assert.AreEqual(maxDistance, layout.GetDistance(layout.StairsCellIndex), "Stairs must sit on the farthest cell.");
                    Assert.Greater(maxDistance, 0);
                    Assert.IsFalse(layout.AreConnected(0, 0));
                    Assert.IsFalse(layout.AreConnected(-1, 0));
                    Assert.AreEqual(-1, layout.GetDistance(99));
                    Assert.AreEqual(-1, layout.IndexOf(9, 9));
                }
            }
        }

        [Test]
        public void GenerateFloor_Finale_IsFixedHandmadeLayout_AndRunHasFiveFloors()
        {
            for (int i = 0; i < Seeds.Length; i++)
            {
                DungeonFloorLayout finale = DungeonGenerator.GenerateFloor(Seeds[i], 5);
                Assert.AreEqual(5, finale.Floor);
                Assert.AreEqual(1, finale.CellCount);
                DungeonCell cell = finale.GetCell(0);
                Assert.AreEqual(0, cell.X);
                Assert.AreEqual(0, cell.Y);
                Assert.AreEqual(DungeonRoomKind.Finale, cell.Kind);
                Assert.AreEqual(DungeonSides.None, cell.OpenSides);
                Assert.AreEqual(0, finale.StartCellIndex);
                Assert.AreEqual(-1, finale.StairsCellIndex);
                Assert.IsFalse(finale.HasStairs);
                Assert.IsTrue(finale.IsConnectedFromStart());
                Assert.AreEqual(0, finale.GetDistance(0));
            }

            Assert.AreEqual(5, DungeonGenerator.GenerateFloor(1, 99).Floor);
            Assert.AreEqual(1, DungeonGenerator.GenerateFloor(1, 0).Floor);

            DungeonRunLayout run = DungeonGenerator.GenerateRun(123);
            Assert.AreEqual(123, run.Seed);
            Assert.AreEqual(5, run.FloorCount);
            for (int floor = 1; floor <= 5; floor++)
            {
                Assert.AreEqual(floor, run.GetFloor(floor).Floor);
            }
            Assert.AreEqual(1, run.GetFloor(0).Floor);
            Assert.AreEqual(5, run.GetFloor(99).Floor);
            Assert.AreEqual(1, run.GetFloor(1).CountKind(DungeonRoomKind.Entrance));
            Assert.AreEqual(1, run.GetFloor(1).CountKind(DungeonRoomKind.Stairs));
            Assert.AreEqual(1, run.GetFloor(5).CountKind(DungeonRoomKind.Finale));

            int relics = 0;
            for (int floor = 1; floor <= 4; floor++)
            {
                DungeonFloorLayout layout = run.GetFloor(floor);
                for (int c = 0; c < layout.CellCount; c++)
                {
                    relics += DungeonRules.RelicSpotsForKind(layout.GetCell(c).Kind);
                }
            }
            Assert.AreEqual(24, relics, "5 + 6 + 6 + 7 relic slots across floors 1-4.");
        }
    }
}
