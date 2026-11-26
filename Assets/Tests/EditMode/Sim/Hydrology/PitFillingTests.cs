using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class PitFillingTests
    {
        private static HeightMap Uniform(int tiles, int height)
        {
            var map = new HeightMap(tiles, tiles);
            for (int i = 0; i < map.Data.Length; i++) map.Data[i] = height;
            return map;
        }

        // Random heights from 0 to 9: rough terrain full of pits of every shape.
        private static HeightMap Rough(int tiles, ulong seed)
        {
            var rng = new SimRng(seed);
            var map = new HeightMap(tiles, tiles);
            for (int i = 0; i < map.Data.Length; i++) map.Data[i] = rng.NextInt(10);
            return map;
        }

        // Every vertex from which water can reach the edge without going uphill: flood inward from the edge,
        // stepping only onto neighbours at least as high (east, north, west and south, as water flows).
        private static readonly (int dx, int dy)[] WaterNeighbours = { (1, 0), (0, 1), (-1, 0), (0, -1) };

        private static bool[] DrainsToEdge(HeightMap map)
        {
            var size = map.VertexSize;
            var drains = new bool[map.Data.Length];
            var open = new Stack<(int x, int y)>();
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
                if (x == 0 || y == 0 || x == size.X - 1 || y == size.Y - 1)
                {
                    drains[map.Index(x, y)] = true;
                    open.Push((x, y));
                }
            while (open.Count > 0)
            {
                var (x, y) = open.Pop();
                foreach (var (dx, dy) in WaterNeighbours)
                {
                    int nx = x + dx, ny = y + dy;
                    if (!map.InBounds(nx, ny) || drains[map.Index(nx, ny)] || map[nx, ny] < map[x, y]) continue;
                    drains[map.Index(nx, ny)] = true;
                    open.Push((nx, ny));
                }
            }
            return drains;
        }

        [Test]
        public void Filled_LetsWaterReachTheEdgeFromEveryVertex()
        {
            var filled = PitFilling.Filled(Rough(24, 3));

            foreach (bool drains in DrainsToEdge(filled)) Assert.IsTrue(drains);
        }

        [Test]
        public void Filled_NeverLowersTheGround()
        {
            var heights = Rough(24, 5);

            var filled = PitFilling.Filled(heights);

            for (int i = 0; i < heights.Data.Length; i++) Assert.GreaterOrEqual(filled.Data[i], heights.Data[i]);
        }

        [Test]
        public void Filled_LeavesGroundThatAlreadyDrainsUnchanged()
        {
            var heights = Rough(24, 7);
            var drains = DrainsToEdge(heights);

            var filled = PitFilling.Filled(heights);

            for (int i = 0; i < heights.Data.Length; i++)
                if (drains[i]) Assert.AreEqual(heights.Data[i], filled.Data[i]);
        }

        [Test]
        public void Filled_IsAlreadyFilled()
        {
            var filled = PitFilling.Filled(Rough(24, 9));

            CollectionAssert.AreEqual(filled.Data, PitFilling.Filled(filled).Data);
        }

        [Test]
        public void Filled_RaisesAPitToTheLowestPointOfItsRim()
        {
            // A basin in ground at height 5: its floor (3 x 3 vertices) is at 0, and its rim has one low saddle at 2,
            // which leads down to the edge at 1.
            var heights = Uniform(6, 5);
            for (int y = 2; y <= 4; y++)
            for (int x = 2; x <= 4; x++)
                heights[x, y] = 0;
            heights[1, 3] = 2;
            heights[0, 3] = 1;

            var filled = PitFilling.Filled(heights);

            for (int y = 2; y <= 4; y++)
            for (int x = 2; x <= 4; x++)
                Assert.AreEqual(2, filled[x, y], $"floor at ({x}, {y})");
            Assert.AreEqual(2, filled[1, 3]);
            Assert.AreEqual(5, filled[1, 1]);
        }

        [Test]
        public void Filled_FillsAPitWhoseOnlyGapIsDiagonal()
        {
            // A channel at 0 running diagonally to the corner: water cannot pass between two high vertices on a diagonal.
            var heights = Uniform(4, 5);
            heights[2, 2] = 0;
            heights[1, 1] = 0;
            heights[0, 0] = 0;

            var filled = PitFilling.Filled(heights);

            Assert.AreEqual(5, filled[2, 2]);
            Assert.AreEqual(5, filled[1, 1]);
        }

        [Test]
        public void Filled_LetsWaterLeaveThroughAStraightGap()
        {
            // The same channel with a straight step at each turn drains to the corner.
            var heights = Uniform(4, 5);
            heights[2, 2] = 0;
            heights[1, 2] = 0;
            heights[1, 1] = 0;
            heights[0, 1] = 0;

            var filled = PitFilling.Filled(heights);

            Assert.AreEqual(0, filled[2, 2]);
            Assert.AreEqual(0, filled[1, 2]);
            Assert.AreEqual(0, filled[1, 1]);
        }

        [Test]
        public void Filled_KeepsTheEdgeAsItIs()
        {
            var heights = Rough(16, 11);

            var filled = PitFilling.Filled(heights);

            var size = heights.VertexSize;
            for (int x = 0; x < size.X; x++)
            {
                Assert.AreEqual(heights[x, 0], filled[x, 0]);
                Assert.AreEqual(heights[x, size.Y - 1], filled[x, size.Y - 1]);
            }
            for (int y = 0; y < size.Y; y++)
            {
                Assert.AreEqual(heights[0, y], filled[0, y]);
                Assert.AreEqual(heights[size.X - 1, y], filled[size.X - 1, y]);
            }
        }

        [Test]
        public void Filled_ReturnsANewMap()
        {
            var heights = Rough(8, 1);
            var before = (int[])heights.Data.Clone();

            var filled = PitFilling.Filled(heights);

            Assert.AreNotSame(heights, filled);
            CollectionAssert.AreEqual(before, heights.Data);
        }
    }
}
