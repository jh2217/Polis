using System;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class FlowDirectionGeneratorTests
    {
        private static HeightMap Uniform(int tiles, int height)
        {
            var map = new HeightMap(tiles, tiles);
            for (int i = 0; i < map.Data.Length; i++) map.Data[i] = height;
            return map;
        }

        // Random heights from 0 to 9 with every depression filled: rough terrain full of slopes and flats of every shape.
        private static HeightMap RoughFilled(int tiles, ulong seed)
        {
            var rng = new SimRng(seed);
            var map = new HeightMap(tiles, tiles);
            for (int i = 0; i < map.Data.Length; i++) map.Data[i] = rng.NextInt(10);
            return PitFilling.Filled(map);
        }

        private static readonly (int dx, int dy)[] WaterNeighbours = { (1, 0), (0, 1), (-1, 0), (0, -1) };

        private static bool OnEdge(MapSize vertices, int x, int y) =>
            x == 0 || y == 0 || x == vertices.X - 1 || y == vertices.Y - 1;

        // Steps water takes from (x, y) until it leaves the map; fails on a loop.
        private static int StepsToLeave(FlowDirections flow, int x, int y)
        {
            int steps = 0;
            var next = flow.Downstream(x, y);
            while (next.HasValue)
            {
                if (++steps > flow.VertexSize.Count) Assert.Fail($"Water from ({x}, {y}) flows in a loop.");
                next = flow.Downstream(next.Value.x, next.Value.y);
            }
            return steps;
        }

        [Test]
        public void Generate_WaterFromEveryVertexLeavesTheMap()
        {
            var flow = FlowDirectionGenerator.Generate(RoughFilled(24, 3));

            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
                StepsToLeave(flow, x, y);
        }

        [Test]
        public void Generate_WaterNeverFlowsUphill()
        {
            var heights = RoughFilled(24, 5);

            var flow = FlowDirectionGenerator.Generate(heights);

            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
            {
                var next = flow.Downstream(x, y);
                if (next.HasValue) Assert.LessOrEqual(heights[next.Value.x, next.Value.y], heights[x, y], $"at ({x}, {y})");
            }
        }

        [Test]
        public void Generate_WaterLeavesTheMapOnlyAtItsEdge()
        {
            var flow = FlowDirectionGenerator.Generate(RoughFilled(24, 7));

            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
                if (!OnEdge(flow.VertexSize, x, y)) Assert.IsNotNull(flow[x, y], $"at ({x}, {y})");
        }

        [Test]
        public void Generate_WaterFlowsDownhillWhereverItCan()
        {
            var heights = RoughFilled(24, 9);

            var flow = FlowDirectionGenerator.Generate(heights);

            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
            {
                bool hasLowerNeighbour = false;
                foreach (var (dx, dy) in WaterNeighbours)
                    if (heights.InBounds(x + dx, y + dy) && heights[x + dx, y + dy] < heights[x, y]) hasLowerNeighbour = true;
                if (!hasLowerNeighbour) continue;
                var next = flow.Downstream(x, y);
                Assert.IsTrue(next.HasValue, $"at ({x}, {y})");
                Assert.Less(heights[next.Value.x, next.Value.y], heights[x, y], $"at ({x}, {y})");
            }
        }

        [Test]
        public void Generate_WaterNeverFlowsDiagonally()
        {
            var flow = FlowDirectionGenerator.Generate(RoughFilled(24, 13));

            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
                if (flow[x, y].HasValue) Assert.IsTrue(flow[x, y].Value.IsCardinal(), $"at ({x}, {y})");
        }

        [TestCase(1, 2, CompassDirection.West)]
        [TestCase(3, 2, CompassDirection.North)]
        public void Generate_WaterFlowsToTheLowestNeighbour(int dropNorth, int dropWest, CompassDirection expected)
        {
            // The centre of 3 x 3 vertices, with a much lower diagonal neighbour it cannot flow to; its lowered
            // neighbours are on the edge, where water leaves the map.
            var heights = Uniform(2, 10);
            heights[1, 2] = 10 - dropNorth;
            heights[0, 1] = 10 - dropWest;
            heights[2, 2] = 0;

            var flow = FlowDirectionGenerator.Generate(heights);

            Assert.AreEqual(expected, flow[1, 1]);
        }

        [Test]
        public void Generate_EquallyLowNeighboursFavourNoDirection()
        {
            // Ground falling to the north-east, one step per tile in each direction: every vertex not on the north or
            // east edge has an east and a north neighbour equally far below it.
            const int tiles = 20;
            var heights = new HeightMap(tiles, tiles);
            for (int y = 0; y <= tiles; y++)
            for (int x = 0; x <= tiles; x++)
                heights[x, y] = 2 * tiles - x - y;

            var flow = FlowDirectionGenerator.Generate(heights);

            int east = 0;
            for (int y = 0; y < tiles; y++)
            for (int x = 0; x < tiles; x++)
                if (flow[x, y] == CompassDirection.East) east++;
                else Assert.AreEqual(CompassDirection.North, flow[x, y], $"at ({x}, {y})");
            float eastShare = east / (float)(tiles * tiles);
            Assert.That(eastShare, Is.InRange(0.35f, 0.65f));
        }

        [Test]
        public void Generate_EquallyShortWaysAcrossAFlatFavourNoDirection()
        {
            // A flat at 3 walled in by an edge at 5, with one gap in the west wall at (0, 20). North of the gap's row,
            // every flat vertex away from the west wall can go west or south: two equally short ways to the gap.
            const int tiles = 40;
            var heights = Uniform(tiles, 5);
            for (int y = 1; y < tiles; y++)
            for (int x = 1; x < tiles; x++)
                heights[x, y] = 3;
            heights[0, 20] = 1;

            var flow = FlowDirectionGenerator.Generate(heights);

            int west = 0, total = 0;
            for (int y = 21; y < tiles; y++)
            for (int x = 2; x < tiles; x++)
            {
                total++;
                if (flow[x, y] == CompassDirection.West) west++;
                else Assert.AreEqual(CompassDirection.South, flow[x, y], $"at ({x}, {y})");
            }
            Assert.That(west / (float)total, Is.InRange(0.35f, 0.65f));
        }

        [Test]
        public void Generate_WaterCrossesAFlatTheShortestWayToItsOutlet()
        {
            // A flat at 3 walled in by an edge at 5, with one gap in the wall at (0, 4) at 1, where water leaves.
            const int tiles = 8;
            var heights = Uniform(tiles, 5);
            for (int y = 1; y < tiles; y++)
            for (int x = 1; x < tiles; x++)
                heights[x, y] = 3;
            heights[0, 4] = 1;
            int DistanceToOutlet(int x, int y) => Math.Abs(x - 0) + Math.Abs(y - 4);

            var flow = FlowDirectionGenerator.Generate(heights);

            Assert.IsNull(flow[0, 4]);
            for (int y = 1; y < tiles; y++)
            for (int x = 1; x < tiles; x++)
            {
                var next = flow.Downstream(x, y).Value;
                Assert.AreEqual(DistanceToOutlet(x, y) - 1, DistanceToOutlet(next.x, next.y), $"at ({x}, {y})");
            }
        }

        [Test]
        public void Generate_OnLevelGroundWaterTakesTheShortestWayOffTheMap()
        {
            var flow = FlowDirectionGenerator.Generate(Uniform(6, 5));

            var size = flow.VertexSize;
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                int toNearestEdge = Math.Min(Math.Min(x, y), Math.Min(size.X - 1 - x, size.Y - 1 - y));
                Assert.AreEqual(toNearestEdge, StepsToLeave(flow, x, y), $"at ({x}, {y})");
            }
        }

        [Test]
        public void Generate_AnEdgeOnASlopeDownIntoTheMapSendsItsWaterInward()
        {
            // Ground rising to the east: water runs west, and leaves only at the low western edge.
            var heights = new HeightMap(4, 4);
            for (int y = 0; y <= 4; y++)
            for (int x = 0; x <= 4; x++)
                heights[x, y] = x;

            var flow = FlowDirectionGenerator.Generate(heights);

            for (int y = 0; y <= 4; y++)
            {
                Assert.IsNull(flow[0, y]);
                Assert.AreEqual(CompassDirection.West, flow[4, y]);
            }
        }

        [Test]
        public void Generate_RejectsADepressionThatIsNotFilled()
        {
            var heights = Uniform(4, 5);
            heights[2, 2] = 0;

            Assert.Throws<ArgumentException>(() => FlowDirectionGenerator.Generate(heights));
        }
    }
}
