using System;
using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class FlowDirectionGeneratorTests
    {
        // Random heights from 0 to 9 with every depression filled: rough terrain full of slopes and flats of every shape.
        private static HeightMap RoughFilled(int tiles, ulong seed) => PitFilling.Filled(GridFixtures.Rough(tiles, seed));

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
                if (!flow.VertexSize.OnEdge(x, y)) Assert.IsNotNull(flow[x, y], $"at ({x}, {y})");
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
                foreach (var direction in CardinalDirections.All)
                {
                    var (dx, dy) = direction.Step();
                    if (heights.InBounds(x + dx, y + dy) && heights[x + dx, y + dy] < heights[x, y]) hasLowerNeighbour = true;
                }
                if (!hasLowerNeighbour) continue;
                var next = flow.Downstream(x, y);
                Assert.IsTrue(next.HasValue, $"at ({x}, {y})");
                Assert.Less(heights[next.Value.x, next.Value.y], heights[x, y], $"at ({x}, {y})");
            }
        }

        [TestCase(1, 2, CardinalDirection.West)]
        [TestCase(3, 2, CardinalDirection.North)]
        public void Generate_WaterFlowsToTheLowestNeighbour(int dropNorth, int dropWest, CardinalDirection expected)
        {
            // The centre of 3 x 3 vertices, with a much lower diagonal neighbour it cannot flow to; its lowered
            // neighbours are on the edge, where water leaves the map.
            var heights = GridFixtures.Level(2, 10);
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
                if (flow[x, y] == CardinalDirection.East) east++;
                else Assert.AreEqual(CardinalDirection.North, flow[x, y], $"at ({x}, {y})");
            float eastShare = east / (float)(tiles * tiles);
            Assert.That(eastShare, Is.InRange(0.35f, 0.65f));
        }

        [Test]
        public void Generate_EquallyShortWaysAcrossAFlatFavourNoDirection()
        {
            // A flat at 3 walled in by an edge at 5, with one gap in the west wall at (0, 20). North of the gap's row,
            // every flat vertex away from the west wall can go west or south: two equally short ways to the gap.
            const int tiles = 40;
            var heights = GridFixtures.Level(tiles, 5);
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
                if (flow[x, y] == CardinalDirection.West) west++;
                else Assert.AreEqual(CardinalDirection.South, flow[x, y], $"at ({x}, {y})");
            }
            Assert.That(west / (float)total, Is.InRange(0.35f, 0.65f));
        }

        [Test]
        public void Generate_WaterCrossesAFlatTheShortestWayToItsOutlet()
        {
            // A flat at 3 walled in by an edge at 5, with one gap in the wall at (0, 4) at 1, where water leaves.
            const int tiles = 8;
            var heights = GridFixtures.Level(tiles, 5);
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
            var flow = FlowDirectionGenerator.Generate(GridFixtures.Level(6, 5));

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
                Assert.AreEqual(CardinalDirection.West, flow[4, y]);
            }
        }

        [Test]
        public void Generate_WaterOnAMajorRiverFollowsItsCourseOffTheMap()
        {
            // A river laid across rough ground regardless of the terrain: its water follows it anyway.
            var rng = new SimRng(21);
            var heights = new HeightMap(30, 30);
            for (int i = 0; i < heights.Data.Length; i++) heights.Data[i] = rng.NextInt(10);
            var river = RiverPath.Generate(heights.ToFloatMap(), GridFixtures.EvenRock(heights.ToFloatMap()), CardinalDirection.South, CardinalDirection.West, 30f, 21, new GridScale(10f, 2f));
            heights = RiverBed.Enforced(heights, river.Vertices);

            var flow = FlowDirectionGenerator.Generate(PitFilling.Filled(heights, river.Vertices), river.Vertices);

            for (int k = 0; k + 1 < river.Vertices.Count; k++)
                Assert.AreEqual(river.Vertices[k + 1], flow.Downstream(river.Vertices[k].x, river.Vertices[k].y), $"vertex {k}");
            Assert.IsNull(flow[river.Exit.x, river.Exit.y]);
        }

        [Test]
        public void Generate_AFlatChannelBesideAMajorRiverDrainsIntoIt()
        {
            // A level channel at 3, rows 7 to 13, in ground at 5, with a river along row 10 from the west edge to the east.
            const int tiles = 20;
            var heights = GridFixtures.Level(tiles, 5);
            var river = new List<(int x, int y)>();
            for (int x = 0; x <= tiles; x++)
            {
                for (int y = 7; y <= 13; y++) heights[x, y] = 3;
                river.Add((x, 10));
            }

            var flow = FlowDirectionGenerator.Generate(PitFilling.Filled(heights, river), river);

            // Away from the map's edge, the channel floor drains sideways straight to the river.
            for (int x = 5; x <= 15; x++)
            {
                for (int y = 7; y < 10; y++) Assert.AreEqual(CardinalDirection.North, flow[x, y], $"at ({x}, {y})");
                for (int y = 11; y <= 13; y++) Assert.AreEqual(CardinalDirection.South, flow[x, y], $"at ({x}, {y})");
            }
        }

        [Test]
        public void Generate_RejectsADepressionThatIsNotFilled()
        {
            var heights = GridFixtures.Level(4, 5);
            heights[2, 2] = 0;

            Assert.Throws<ArgumentException>(() => FlowDirectionGenerator.Generate(heights));
        }

        [Test]
        public void Generate_RejectsARiverThatSkipsAVertex()
        {
            var river = new[] { (0, 2), (1, 2), (3, 2), (4, 2) };

            var e = Assert.Throws<ArgumentException>(() => FlowDirectionGenerator.Generate(GridFixtures.Level(4, 5), river));
            Assert.AreEqual("river", e.ParamName);
        }

        [Test]
        public void Generate_WaterNeverLeavesTheMapFromAClosedEdgeVertex()
        {
            // Level ground with its whole west edge closed: water there goes inland, to another edge.
            var heights = GridFixtures.Level(6, 2);
            var closed = new List<(int x, int y)>();
            for (int y = 0; y <= 6; y++) closed.Add((0, y));

            var flow = FlowDirectionGenerator.Generate(heights, null, closed);

            foreach (var (x, y) in closed)
                if (y > 0 && y < 6) Assert.IsTrue(flow[x, y].HasValue, $"water leaves the map at closed ({x}, {y})");
            for (int y = 0; y <= 6; y++) StepsToLeave(flow, 0, y);
        }
    }
}
