using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class FlowAccumulationTests
    {
        // Random heights from 0 to 9, filled and routed: rough terrain with many branching streams.
        private static FlowDirections RoughFlow(int tiles, ulong seed)
        {
            var rng = new SimRng(seed);
            var map = new HeightMap(tiles, tiles);
            for (int i = 0; i < map.Data.Length; i++) map.Data[i] = rng.NextInt(10);
            return FlowDirectionGenerator.Generate(PitFilling.Filled(map));
        }

        // A different value at every vertex, so a total that counted a vertex twice or missed one cannot come out right.
        private static FloatMap Distinct(MapSize size)
        {
            var map = new FloatMap(size);
            for (int i = 0; i < map.Data.Length; i++) map.Data[i] = 1f + (i % 7) * 0.25f;
            return map;
        }

        // Every vertex flows west, and along the west edge south, so all the water gathers at (0, 0) and leaves there.
        private static FlowDirections DrainingToTheCorner(MapSize size)
        {
            var flow = new FlowDirections(size);
            for (int y = 0; y <= size.Y; y++)
            for (int x = 0; x <= size.X; x++)
                if (x > 0) flow[x, y] = CardinalDirection.West;
                else if (y > 0) flow[x, y] = CardinalDirection.South;
            return flow;
        }

        // Discharge where water leaves the map, which all the water on the map must reach.
        private static float LeavingTheMap(FlowDirections flow, FloatMap total)
        {
            float leaving = 0f;
            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
                if (!flow[x, y].HasValue) leaving += total[x, y];
            return leaving;
        }

        [Test]
        public void Accumulated_AddsUpAlongAStraightChannel()
        {
            // One row of 5 vertices, all flowing west; water leaves at the west end.
            var flow = new FlowDirections(new MapSize(4, 0));
            for (int x = 1; x <= 4; x++) flow[x, 0] = CardinalDirection.West;

            var total = FlowAccumulation.Accumulated(flow, GridFixtures.Level(flow.Size, 1f));

            for (int x = 0; x <= 4; x++) Assert.AreEqual(5 - x, total[x, 0], $"at {x}");
        }

        [Test]
        public void Accumulated_AddsUpWhereStreamsJoin()
        {
            // 3 x 3 vertices: streams from the east, north (fed by the north-east corner) and south join at the centre,
            // which flows west off the map. The other corners drain off the map on their own.
            var flow = new FlowDirections(new MapSize(2, 2));
            flow[2, 1] = CardinalDirection.West;
            flow[2, 2] = CardinalDirection.West;
            flow[1, 2] = CardinalDirection.South;
            flow[1, 0] = CardinalDirection.North;
            flow[1, 1] = CardinalDirection.West;

            var total = FlowAccumulation.Accumulated(flow, GridFixtures.Level(flow.Size, 1f));

            Assert.AreEqual(2, total[1, 2]);
            Assert.AreEqual(5, total[1, 1]);
            Assert.AreEqual(6, total[0, 1]);
            Assert.AreEqual(1, total[0, 0]);
            Assert.AreEqual(1, total[0, 2]);
            Assert.AreEqual(1, total[2, 0]);
        }

        [Test]
        public void Accumulated_EverythingLeavesTheMap()
        {
            var flow = RoughFlow(32, 3);
            var own = Distinct(flow.Size);

            var total = FlowAccumulation.Accumulated(flow, own);

            float all = 0f;
            foreach (float v in own.Data) all += v;
            Assert.AreEqual(all, LeavingTheMap(flow, total), all * 1e-5f);
        }

        [Test]
        public void Accumulated_IsTheVertexsOwnPlusEverythingFlowingIntoIt()
        {
            var flow = RoughFlow(32, 5);
            var own = Distinct(flow.Size);

            var total = FlowAccumulation.Accumulated(flow, own);

            var inflow = new float[total.Data.Length];
            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
            {
                var next = flow.Downstream(x, y);
                if (next.HasValue) inflow[flow.Index(next.Value.x, next.Value.y)] += total[x, y];
            }
            for (int i = 0; i < inflow.Length; i++)
                Assert.AreEqual(own.Data[i] + inflow[i], total.Data[i], 1e-3f, $"at vertex {i}");
        }

        [Test]
        public void Accumulated_GrowsDownstream()
        {
            var flow = RoughFlow(32, 7);

            var total = FlowAccumulation.Accumulated(flow, GridFixtures.Level(flow.Size, 1f));

            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
            {
                var next = flow.Downstream(x, y);
                if (next.HasValue) Assert.Greater(total[next.Value.x, next.Value.y], total[x, y], $"at ({x}, {y})");
            }
        }

        [Test]
        public void Accumulated_IsTheVertexsOwnWhereNothingFlowsIn()
        {
            var flow = new FlowDirections(new MapSize(3, 3));
            var own = Distinct(flow.Size);

            var total = FlowAccumulation.Accumulated(flow, own);

            CollectionAssert.AreEqual(own.Data, total.Data);
        }

        [Test]
        public void LocalDischarge_OfOneSquareKilometreAtOneMetreOfRunoffAYear()
        {
            // A single vertex standing for 1 km x 1 km of land: 1000 mm a year over 1 km^2 is 10^6 m^3 a year,
            // which is 0.0317 m^3/s.
            var discharge = FlowAccumulation.LocalDischarge(GridFixtures.Level(new MapSize(0, 0), 1000f), new GridScale(1000f, 1f));

            Assert.AreEqual(1e6f / (365.25f * 24f * 3600f), discharge[0, 0], 1e-5f);
        }

        [Test]
        public void LocalDischarge_GathersTheSameWaterFromTheSameLandAtAnyCellSize()
        {
            // The same 100 m x 100 m of land, as 2 x 2 vertices 50 m apart and as 10 x 10 vertices 10 m apart, all
            // draining to the south-west corner, gathers the same water there.
            var coarse = DrainingToTheCorner(new MapSize(1, 1));
            var fine = DrainingToTheCorner(new MapSize(9, 9));

            var coarseDischarge = FlowAccumulation.Accumulated(coarse, FlowAccumulation.LocalDischarge(GridFixtures.Level(coarse.Size, 500f), new GridScale(50f, 1f)));
            var fineDischarge = FlowAccumulation.Accumulated(fine, FlowAccumulation.LocalDischarge(GridFixtures.Level(fine.Size, 500f), new GridScale(10f, 1f)));

            Assert.AreEqual(coarseDischarge[0, 0], fineDischarge[0, 0], coarseDischarge[0, 0] * 1e-5f);
        }

        [Test]
        public void LocalDischarge_IsZeroWithoutRunoff()
        {
            var discharge = FlowAccumulation.LocalDischarge(GridFixtures.Level(new MapSize(16, 16), 0f), new GridScale(10f, 2f));

            foreach (float q in discharge.Data) Assert.AreEqual(0f, q);
        }
    }
}
