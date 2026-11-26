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

        [Test]
        public void UpstreamArea_CountsEveryVertexAlongAStraightChannel()
        {
            // One row of 5 vertices, all flowing west; water leaves at the west end.
            var flow = new FlowDirections(new MapSize(4, 0));
            for (int x = 1; x <= 4; x++) flow[x, 0] = CompassDirection.West;

            var area = FlowAccumulation.UpstreamArea(flow);

            for (int x = 0; x <= 4; x++) Assert.AreEqual(5 - x, area[x, 0], $"at {x}");
        }

        [Test]
        public void UpstreamArea_AddsUpWhereStreamsJoin()
        {
            // 3 x 3 vertices: streams from the east, north (fed by the north-east corner) and south join at the centre,
            // which flows west off the map. The other corners drain off the map on their own.
            var flow = new FlowDirections(new MapSize(2, 2));
            flow[2, 1] = CompassDirection.West;
            flow[2, 2] = CompassDirection.West;
            flow[1, 2] = CompassDirection.South;
            flow[1, 0] = CompassDirection.North;
            flow[1, 1] = CompassDirection.West;

            var area = FlowAccumulation.UpstreamArea(flow);

            Assert.AreEqual(2, area[1, 2]);
            Assert.AreEqual(5, area[1, 1]);
            Assert.AreEqual(6, area[0, 1]);
            Assert.AreEqual(1, area[0, 0]);
            Assert.AreEqual(1, area[0, 2]);
            Assert.AreEqual(1, area[2, 0]);
        }

        [Test]
        public void UpstreamArea_AllTheLandDrainsOffTheMap()
        {
            var flow = RoughFlow(32, 3);

            var area = FlowAccumulation.UpstreamArea(flow);

            float leaving = 0f;
            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
                if (!flow[x, y].HasValue) leaving += area[x, y];
            Assert.AreEqual(flow.VertexSize.Count, leaving);
        }

        [Test]
        public void UpstreamArea_IsTheVertexItselfPlusEverythingFlowingIntoIt()
        {
            var flow = RoughFlow(32, 5);

            var area = FlowAccumulation.UpstreamArea(flow);

            var inflow = new float[area.Data.Length];
            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
            {
                var next = flow.Downstream(x, y);
                if (next.HasValue) inflow[flow.Index(next.Value.x, next.Value.y)] += area[x, y];
            }
            for (int i = 0; i < inflow.Length; i++) Assert.AreEqual(1f + inflow[i], area.Data[i], $"at vertex {i}");
        }

        [Test]
        public void UpstreamArea_GrowsDownstream()
        {
            var flow = RoughFlow(32, 7);

            var area = FlowAccumulation.UpstreamArea(flow);

            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
            {
                var next = flow.Downstream(x, y);
                if (next.HasValue) Assert.Greater(area[next.Value.x, next.Value.y], area[x, y], $"at ({x}, {y})");
            }
        }

        [Test]
        public void UpstreamArea_IsOneWhereNothingFlowsIn()
        {
            var flow = new FlowDirections(new MapSize(3, 3));

            var area = FlowAccumulation.UpstreamArea(flow);

            foreach (float a in area.Data) Assert.AreEqual(1f, a);
        }
    }
}
