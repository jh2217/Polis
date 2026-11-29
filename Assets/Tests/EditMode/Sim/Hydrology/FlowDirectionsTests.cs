using System;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class FlowDirectionsTests
    {
        [Test]
        public void FlowDirections_HasOneMoreVertexThanTilesInEachDirection()
        {
            var flow = new FlowDirections(new MapSize(5, 3));

            Assert.AreEqual(5, flow.Size.X);
            Assert.AreEqual(3, flow.Size.Y);
            Assert.AreEqual(6, flow.VertexSize.X);
            Assert.AreEqual(4, flow.VertexSize.Y);
            Assert.IsTrue(flow.InBounds(5, 3));
            Assert.IsFalse(flow.InBounds(6, 0));
            Assert.IsFalse(flow.InBounds(0, -1));
        }

        [Test]
        public void NewGrid_LeavesTheMapFromEveryVertex()
        {
            var flow = new FlowDirections(new MapSize(3, 3));

            for (int y = 0; y < flow.VertexSize.Y; y++)
            for (int x = 0; x < flow.VertexSize.X; x++)
                Assert.IsNull(flow[x, y]);
        }

        [Test]
        public void Indexer_KeepsEveryDirection()
        {
            var flow = new FlowDirections(new MapSize(3, 3));

            foreach (CardinalDirection direction in Enum.GetValues(typeof(CardinalDirection)))
            {
                flow[1, 2] = direction;
                Assert.AreEqual(direction, flow[1, 2]);
            }
            flow[1, 2] = null;
            Assert.IsNull(flow[1, 2]);
        }

        [Test]
        public void Indexer_SetsOnlyTheGivenVertex()
        {
            var flow = new FlowDirections(new MapSize(3, 3));

            flow[1, 2] = CardinalDirection.North;

            Assert.IsNull(flow[2, 1]);
            Assert.IsNull(flow[2, 2]);
            Assert.IsNull(flow[1, 1]);
        }

        [Test]
        public void Downstream_IsTheNeighbourInTheFlowDirection()
        {
            var flow = new FlowDirections(new MapSize(3, 3));

            flow[1, 1] = CardinalDirection.North;
            Assert.AreEqual((1, 2), flow.Downstream(1, 1));
            flow[1, 1] = CardinalDirection.West;
            Assert.AreEqual((0, 1), flow.Downstream(1, 1));
        }

        [Test]
        public void Downstream_IsNullWhereWaterLeavesTheMap()
        {
            var flow = new FlowDirections(new MapSize(3, 3));

            Assert.IsNull(flow.Downstream(0, 1));
        }

        [Test]
        public void DownstreamIndices_GivesEveryVertexItsDownstreamVertexInTheGridsLayout()
        {
            var flow = new FlowDirections(new MapSize(2, 1));
            flow[0, 0] = CardinalDirection.East;
            flow[1, 0] = CardinalDirection.North;
            flow[2, 1] = CardinalDirection.West;

            int[] downstream = flow.DownstreamIndices();

            Assert.AreEqual(flow.Index(1, 0), downstream[flow.Index(0, 0)]);
            Assert.AreEqual(flow.Index(1, 1), downstream[flow.Index(1, 0)]);
            Assert.AreEqual(flow.Index(1, 1), downstream[flow.Index(2, 1)]);
            foreach (var (x, y) in new[] { (2, 0), (0, 1), (1, 1) }) Assert.AreEqual(-1, downstream[flow.Index(x, y)], $"at ({x}, {y})");
        }
    }
}
