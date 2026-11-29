using System;
using System.Linq;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;
using Polis.Sim.Water;

namespace Polis.Sim.Tests.Water
{
    public class WaterBodiesTests
    {
        private static readonly GridScale Scale = new GridScale(10f, 2f);

        // The bodies of the ground, with its depressions filled and its flow worked out as in map generation.
        private static WaterBodies BodiesOf(HeightMap ground)
        {
            var filled = PitFilling.Filled(ground);
            return WaterBodies.Find(ground, filled, FlowDirectionGenerator.Generate(filled), Scale);
        }

        [Test]
        public void Find_AHollowInLevelGround_IsOneBodyFillingToTheGroundAround()
        {
            var ground = GridFixtures.Level(6, 3);
            ground[3, 3] = 1;

            var bodies = BodiesOf(ground);

            Assert.AreEqual(1, bodies.All.Count);
            var body = bodies.All[0];
            Assert.AreEqual(0, body.Id);
            CollectionAssert.AreEqual(new[] { (3, 3) }, body.Vertices);
            Assert.AreEqual(3, body.SpillLevel);
            Assert.AreSame(body, bodies.At(3, 3));
            Assert.IsNull(bodies.At(0, 0));
            Assert.IsNull(bodies.At(3, 4));
        }

        [Test]
        public void Find_TwoSeparateHollows_AreTwoBodies()
        {
            var ground = GridFixtures.Level(8, 3);
            ground[2, 2] = 0;
            ground[5, 5] = 1;

            var bodies = BodiesOf(ground);

            Assert.AreEqual(2, bodies.All.Count);
            Assert.AreNotSame(bodies.At(2, 2), bodies.At(5, 5));
            for (int id = 0; id < 2; id++) Assert.AreEqual(id, bodies.All[id].Id);
        }

        [Test]
        public void Find_HollowsInsideALargerOne_AreOneBodyWithOneLevel()
        {
            // Two pits at 0 split by a saddle at 1, in a basin at 2, ringed by ground at 4.
            var ground = GridFixtures.Level(8, 4);
            for (int y = 2; y <= 4; y++)
            for (int x = 2; x <= 4; x++)
                ground[x, y] = 2;
            ground[2, 3] = 0;
            ground[3, 3] = 1;
            ground[4, 3] = 0;

            var bodies = BodiesOf(ground);

            Assert.AreEqual(1, bodies.All.Count);
            Assert.AreEqual(9, bodies.All[0].Vertices.Count);
            Assert.AreEqual(4, bodies.All[0].SpillLevel);
        }

        [Test]
        public void Find_GroundDrainingToAnOutlet_HasNoBody()
        {
            var ground = GridFixtures.Level(8, 3);
            ground[4, 4] = 0;
            var river = new[] { (4, 4) };

            var filled = PitFilling.Filled(ground, river);
            var bodies = WaterBodies.Find(ground, filled, FlowDirectionGenerator.Generate(filled, river), Scale);

            Assert.IsEmpty(bodies.All);
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        public void Find_OnRoughGround_EveryFilledVertexIsInABody_AndEveryBodyHoldsTogether(ulong seed)
        {
            var ground = GridFixtures.Rough(16, seed);
            var filled = PitFilling.Filled(ground);
            var flow = FlowDirectionGenerator.Generate(filled);

            var bodies = WaterBodies.Find(ground, filled, flow, Scale);

            Assert.IsNotEmpty(bodies.All);
            var vertices = ground.VertexSize;
            for (int y = 0; y < vertices.Y; y++)
            for (int x = 0; x < vertices.X; x++)
                Assert.AreEqual(filled[x, y] > ground[x, y], bodies.At(x, y) != null, $"at ({x}, {y})");
            foreach (var body in bodies.All)
            {
                foreach (var (x, y) in body.Vertices)
                {
                    Assert.IsFalse(vertices.OnEdge(x, y), $"({x}, {y}) is on the edge");
                    Assert.AreEqual(body.SpillLevel, filled[x, y], $"({x}, {y}) is filled to another level");
                    Assert.AreSame(body, bodies.At(x, y));
                }
                var (sx, sy) = body.SpillVertex;
                Assert.AreNotSame(body, bodies.At(sx, sy), "the spill vertex is inside its body");
                Assert.IsTrue(body.Vertices.Any(v => Math.Abs(v.x - sx) + Math.Abs(v.y - sy) == 1), "the spill vertex is not next to its body");
            }
        }

        [Test]
        public void Find_TheSpillVertex_IsWhereTheFlowLeavesTheBody()
        {
            var ground = GridFixtures.Level(8, 3);
            ground[3, 4] = 0;
            ground[4, 4] = 1;
            var filled = PitFilling.Filled(ground);

            var bodies = WaterBodies.Find(ground, filled, GridFixtures.EastwardFlow(ground.Size), Scale);

            Assert.AreEqual((5, 4), bodies.All[0].SpillVertex);
        }

        // A U-shaped hollow around a vertex of the ground at its rim: water flowing east from the U's west arm crosses the
        // rim vertex and comes back into the hollow through its east arm.
        internal static HeightMap UAroundItsRim()
        {
            var ground = GridFixtures.Level(8, 3);
            foreach (var (x, y) in new[] { (3, 4), (3, 5), (4, 5), (5, 5), (5, 4) }) ground[x, y] = 0;
            return ground;
        }

        [Test]
        public void Find_AFlowThatLeavesAHollowAndComesBack_SpillsWhereItLeavesForGood()
        {
            var ground = UAroundItsRim();

            var bodies = WaterBodies.Find(ground, PitFilling.Filled(ground), GridFixtures.EastwardFlow(ground.Size), Scale);

            Assert.AreEqual(1, bodies.All.Count);
            Assert.AreEqual(5, bodies.All[0].Vertices.Count);
            // Either vertex of the east arm is as near the east edge; past either, the flow never comes back.
            CollectionAssert.Contains(new[] { (6, 4), (6, 5) }, bodies.All[0].SpillVertex);
        }

        [Test]
        public void Find_RejectsMapsOfDifferentSizes_OrFilledHeightsBelowTheGround()
        {
            var ground = GridFixtures.Level(4, 2);
            var low = GridFixtures.Level(4, 1);

            Assert.Throws<ArgumentException>(() => WaterBodies.Find(ground, GridFixtures.Level(5, 2), GridFixtures.EastwardFlow(ground.Size), Scale));
            Assert.Throws<ArgumentException>(() => WaterBodies.Find(ground, ground, GridFixtures.EastwardFlow(new MapSize(5, 4)), Scale));
            Assert.Throws<ArgumentException>(() => WaterBodies.Find(ground, low, GridFixtures.EastwardFlow(ground.Size), Scale));
        }
    }
}
