using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;
using Polis.Sim.Terrain;

namespace Polis.Sim.Tests.Hydrology
{
    public class ValleyCarvingTests
    {
        private const int Tiles = 40;
        private const int RiverRow = 20;
        // One tile wide, so the channel covers only the centreline's own row of vertices.
        private const float ChannelWidth = 10f;
        private static readonly GridScale Scale = new GridScale(10f, 2f);

        // How far a meandering river of this width would swing: with it, the floodplain reaches 35 m from the middle
        // of the valley, 3.5 tiles.
        private const float MeanderSwing = 20f;

        // A straight river from the west edge to the east edge along RiverRow, in a valley sized for meanders.
        private static RiverPath StraightRiver()
        {
            var points = new List<(float x, float y)>();
            for (int i = 0; i <= 2 * Tiles; i++) points.Add((i / 2f, RiverRow));
            return new RiverPath(points, meanderSwing: MeanderSwing);
        }

        private static FloatMap Level(float elevation) => GridFixtures.Level(new MapSize(Tiles, Tiles), elevation);

        // Ground rising 1 m per tile toward the east, where the river leaves: the river has to cut through it.
        private static FloatMap RisingEast()
        {
            var map = new FloatMap(Tiles, Tiles);
            for (int y = 0; y <= Tiles; y++)
            for (int x = 0; x <= Tiles; x++)
                map[x, y] = 30f + x;
            return map;
        }

        [Test]
        public void Carved_NeverRaisesTheGround()
        {
            var rng = new SimRng(3);
            var ground = new FloatMap(Tiles, Tiles);
            for (int i = 0; i < ground.Data.Length; i++) ground.Data[i] = 50f * rng.NextFloat();
            var river = RiverPath.Generate(ground, GridFixtures.EvenRock(ground), CardinalDirection.South, CardinalDirection.East, 30f, 3, Scale);

            var carved = ValleyCarving.Carved(ground, river, 30f, 0f, Scale);

            for (int i = 0; i < ground.Data.Length; i++) Assert.LessOrEqual(carved.Data[i], ground.Data[i]);
        }

        [Test]
        public void Carved_EveryVertexTheRiverRunsThroughLiesInTheChannel_EvenForANarrowRiver()
        {
            // A 2 m river, far narrower than a tile: its winding course passes between vertices.
            var river = RiverPath.Generate(Level(50f), GridFixtures.EvenRock(Level(50f)), CardinalDirection.West, CardinalDirection.North, 2f, 7, Scale);

            var carved = ValleyCarving.Carved(Level(50f), river, 2f, 0f, Scale);

            foreach (var (x, y) in river.Vertices)
                Assert.GreaterOrEqual(50f - carved[x, y], Scale.MetersPerHeightStep - 1e-3f, $"at ({x}, {y})");
        }

        // Straight river along RiverRow, open or confined along its whole length.
        private static RiverPath StraightRiver(float confinement)
        {
            var straight = StraightRiver();
            var everywhere = new float[straight.Valley.Count];
            for (int i = 0; i < everywhere.Length; i++) everywhere[i] = confinement;
            return new RiverPath(straight.Centreline, meanderSwing: MeanderSwing, confinement: everywhere);
        }

        // Vertices in column x carved down to the floodplain or the channel.
        private static int FloodplainWidthAt(FloatMap carved, int x)
        {
            float floodplain = carved[x, RiverRow] + Scale.MetersPerHeightStep + 1e-3f;
            int count = 0;
            for (int y = 0; y <= Tiles; y++)
                if (carved[x, y] <= floodplain) count++;
            return count;
        }

        [Test]
        public void Carved_AnOpenValleysFloodplainHoldsTheWholeMeanderBelt()
        {
            // Ground rising toward the exit, so the valley is cut well below it: everywhere the channel could swing to,
            // the ground is cut down to the floodplain or the channel.
            var ground = RisingEast();

            var carved = ValleyCarving.Carved(ground, StraightRiver(0f), ChannelWidth, 0f, Scale);

            int belt = (int)((MeanderSwing + ChannelWidth / 2f) / Scale.MetersPerTile);
            for (int x = 0; x <= Tiles; x++)
            for (int y = RiverRow - belt; y <= RiverRow + belt; y++)
                Assert.LessOrEqual(carved[x, y], carved[x, RiverRow] + Scale.MetersPerHeightStep + 1e-3f, $"at ({x}, {y})");
        }

        [Test]
        public void Carved_TheFloodplainNarrowsWhereTheValleyIsConfined()
        {
            var ground = RisingEast();

            var open = ValleyCarving.Carved(ground, StraightRiver(0f), ChannelWidth, 0f, Scale);
            var confined = ValleyCarving.Carved(ground, StraightRiver(1f), ChannelWidth, 0f, Scale);

            for (int x = 10; x <= Tiles; x += 10)
            {
                Assert.Less(FloodplainWidthAt(confined, x), FloodplainWidthAt(open, x), $"at {x}");
                Assert.GreaterOrEqual(FloodplainWidthAt(confined, x), 1, $"the channel itself at {x}");
            }
        }

        [Test]
        public void Carved_AGeneratedRiversValleyIsCutWhereverItRuns()
        {
            // A meandering river through ground rising toward its exit: every vertex the water runs through lies at
            // least a height step below the ground there was.
            var ground = RisingEast();
            var river = RiverPath.Generate(ground, GridFixtures.EvenRock(ground), CardinalDirection.West, CardinalDirection.East, ChannelWidth, 5, Scale);

            var carved = ValleyCarving.Carved(ground, river, ChannelWidth, 0f, Scale);

            foreach (var (x, y) in river.Vertices)
                Assert.LessOrEqual(carved[x, y], ground[x, y] - Scale.MetersPerHeightStep + 1e-3f, $"at ({x}, {y})");
        }

        [Test]
        public void Carved_TheChannelLiesOneHeightStepBelowItsFloodplain()
        {
            var carved = ValleyCarving.Carved(Level(50f), StraightRiver(), ChannelWidth, 0f, Scale);

            for (int x = 1; x < Tiles; x++)
            {
                Assert.AreEqual(Scale.MetersPerHeightStep, carved[x, RiverRow + 1] - carved[x, RiverRow], 1e-3f, $"north bank at {x}");
                Assert.AreEqual(Scale.MetersPerHeightStep, carved[x, RiverRow - 1] - carved[x, RiverRow], 1e-3f, $"south bank at {x}");
            }
        }

        [Test]
        public void Carved_TheFloodplainIsFlatAcrossTheRiver()
        {
            var carved = ValleyCarving.Carved(Level(50f), StraightRiver(), ChannelWidth, 0f, Scale);

            for (int x = 1; x < Tiles; x++)
                Assert.AreEqual(carved[x, RiverRow + 1], carved[x, RiverRow + 3], 1e-3f, $"at {x}");
        }

        [Test]
        public void Carved_LeavesGroundAwayFromTheRiverAsItIs()
        {
            var carved = ValleyCarving.Carved(Level(50f), StraightRiver(), ChannelWidth, 0f, Scale);

            for (int x = 0; x <= Tiles; x++)
            {
                Assert.AreEqual(50f, carved[x, RiverRow - 10], $"south at {x}");
                Assert.AreEqual(50f, carved[x, RiverRow + 10], $"north at {x}");
            }
        }

        [Test]
        public void Carved_TheBedFallsTowardTheExitEvenThroughRisingGround()
        {
            var carved = ValleyCarving.Carved(RisingEast(), StraightRiver(), ChannelWidth, 0f, Scale);

            for (int x = 1; x <= Tiles; x++)
                Assert.Less(carved[x, RiverRow], carved[x - 1, RiverRow], $"at {x}");
            // A lowland river: the fall across the whole map is less than one height step.
            Assert.Less(carved[0, RiverRow] - carved[Tiles, RiverRow], Scale.MetersPerHeightStep);
        }

        [Test]
        public void Carved_TheFloodplainIsNowhereAboveTheGroundAlongTheRiver()
        {
            var ground = RisingEast();

            var carved = ValleyCarving.Carved(ground, StraightRiver(), ChannelWidth, 0f, Scale);

            for (int x = 0; x <= Tiles; x++)
                Assert.LessOrEqual(carved[x, RiverRow] + Scale.MetersPerHeightStep, ground[x, RiverRow] + 1e-3f, $"at {x}");
        }

        // The steepest rise per metre across the vertices north of the river in column x.
        private static float SteepestSideAt(FloatMap carved, int x)
        {
            float steepest = 0f;
            for (int y = RiverRow + 1; y < Tiles; y++)
                steepest = Math.Max(steepest, (carved[x, y + 1] - carved[x, y]) / Scale.MetersPerTile);
            return steepest;
        }

        [Test]
        public void Carved_ValleySidesClimbNoSteeperThanAConfinedValleysUntilTheyMeetTheGround()
        {
            // Ground rising toward the exit, so in the middle of the map the valley is cut about 20 m deep.
            var ground = RisingEast();

            var carved = ValleyCarving.Carved(ground, StraightRiver(1f), ChannelWidth, 0f, Scale);

            int x = Tiles / 2;
            float steepest = SteepestSideAt(carved, x);
            Assert.Greater(steepest, 0f);
            // Under 31 degrees, the angle loose ground can stand at.
            Assert.LessOrEqual(steepest, 0.6f, "valley side too steep");
            Assert.AreEqual(ground[x, Tiles], carved[x, Tiles], "the valley side should meet the ground");
        }

        [Test]
        public void Carved_ValleySidesAreSteeperWhereTheValleyIsConfined()
        {
            var ground = RisingEast();

            var open = ValleyCarving.Carved(ground, StraightRiver(0f), ChannelWidth, 0f, Scale);
            var confined = ValleyCarving.Carved(ground, StraightRiver(1f), ChannelWidth, 0f, Scale);

            for (int x = 10; x <= Tiles - 5; x += 5)
                Assert.Greater(SteepestSideAt(confined, x), SteepestSideAt(open, x), $"at {x}");
        }

        [Test]
        public void Carved_ValleySidesKeepTheShapeOfTheGround()
        {
            // A 6 m mound on the valley side, 4 tiles (40 m) north of the river: cut down, it is still a mound.
            var plain = RisingEast();
            var mounded = RisingEast();
            for (int x = 18; x <= 22; x++)
            for (int y = RiverRow + 3; y <= RiverRow + 5; y++)
                mounded[x, y] += 6f;

            var withoutMound = ValleyCarving.Carved(plain, StraightRiver(1f), ChannelWidth, 0f, Scale);
            var withMound = ValleyCarving.Carved(mounded, StraightRiver(1f), ChannelWidth, 0f, Scale);

            float left = withMound[20, RiverRow + 4] - withoutMound[20, RiverRow + 4];
            Assert.Greater(left, 0.5f, "the mound was flattened away");
            Assert.LessOrEqual(left, 6f + 1e-3f);
            Assert.Less(withMound[20, RiverRow + 4], mounded[20, RiverRow + 4], "the mound was not cut down with the side");
        }

        [Test]
        public void Carved_IsTheSameValleyInMetresWhateverTheTileSize()
        {
            // 400 m square, ground rising 1 m per 10 m toward the east, a straight river along y = 200 m: on 10 m tiles
            // and on 5 m tiles, every vertex of the coarse map lies where every other vertex of the fine map does.
            FloatMap Ground(float metersPerTile)
            {
                int tiles = (int)(400f / metersPerTile);
                var ground = new FloatMap(tiles, tiles);
                for (int y = 0; y <= tiles; y++)
                for (int x = 0; x <= tiles; x++)
                    ground[x, y] = 30f + x * metersPerTile / 10f;
                return ground;
            }

            RiverPath River(float metersPerTile)
            {
                int tiles = (int)(400f / metersPerTile);
                var points = new List<(float x, float y)>();
                for (int i = 0; i <= 2 * tiles; i++) points.Add((i / 2f, 200f / metersPerTile));
                return new RiverPath(points, meanderSwing: MeanderSwing);
            }

            var coarse = ValleyCarving.Carved(Ground(10f), River(10f), ChannelWidth, 0f, new GridScale(10f, 2f));
            var fine = ValleyCarving.Carved(Ground(5f), River(5f), ChannelWidth, 0f, new GridScale(5f, 2f));

            for (int y = 0; y <= 40; y++)
            for (int x = 0; x <= 40; x++)
                // Within 10 cm, far below a height step and far below what a unit mixed up would give: the lie of the
                // land, which sets how wide the valley sides are, is the ground smoothed over 50 m, sampled 10 m or 5 m
                // apart, which differs a little near the map's edges.
                Assert.AreEqual(coarse[x, y], fine[2 * x, 2 * y], 0.1f, $"at ({x * 10} m, {y * 10} m)");
        }

        // Heights of the vertices carved down to the river's floodplain level or below, after rounding to steps
        // counted from lowestElevation: the channel and the floodplain.
        private static (HashSet<int> channel, HashSet<int> floodplain) RoundedValleyFloor(FloatMap ground, float lowestElevation)
        {
            var carved = ValleyCarving.Carved(ground, StraightRiver(), ChannelWidth, lowestElevation, Scale);
            var heights = HeightSteps.Of(carved, lowestElevation, Scale);
            var channel = new HashSet<int>();
            var floodplain = new HashSet<int>();
            for (int x = 0; x <= Tiles; x++)
            {
                channel.Add(heights[x, RiverRow]);
                for (int y = RiverRow - 3; y <= RiverRow + 3; y++)
                    if (y != RiverRow) floodplain.Add(heights[x, y]);
            }
            return (channel, floodplain);
        }

        [Test]
        public void Carved_AFloodplainFallingLessThanAStep_RoundsToOneLevel()
        {
            // Level ground at 51 m: along the 400 m valley the floodplain would fall from 51.0 m to 50.8 m, across the
            // 51 m boundary between two 2 m steps.
            var (channel, floodplain) = RoundedValleyFloor(Level(51f), 0f);

            Assert.AreEqual(1, channel.Count, "channel levels");
            Assert.AreEqual(1, floodplain.Count, "floodplain levels");
            Assert.AreEqual(channel.Single() + 1, floodplain.Single());
        }

        [TestCase(0f)]
        [TestCase(1f)]
        [TestCase(1000.7f)]
        public void Carved_AFloodplainFallingLessThanAStep_RoundsToOneLevel_WhereverStepsAreCountedFrom(float lowestElevation)
        {
            // Ground 51.05 m above height 0: unaligned, the floodplain would fall from 51.05 m to 50.85 m above it,
            // across a boundary between two 2 m steps, whatever elevation height 0 lies at.
            var (channel, floodplain) = RoundedValleyFloor(Level(lowestElevation + 51.05f), lowestElevation);

            Assert.AreEqual(1, channel.Count, "channel levels");
            Assert.AreEqual(1, floodplain.Count, "floodplain levels");
        }

        [Test]
        public void Carved_KeepsTheFloodplainLevelAtMostAStepLower()
        {
            // Lining the floodplain up with a step lowers it, but by less than one step.
            var carved = ValleyCarving.Carved(Level(51f), StraightRiver(), ChannelWidth, 0f, Scale);

            for (int x = 0; x <= Tiles; x++)
                Assert.Greater(carved[x, RiverRow + 1], 51f - 2f * Scale.MetersPerHeightStep, $"at {x}");
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        public void Carved_OnGeneratedTerrain_MakesNoSlopeSteeperThanACutSideCanStand(ulong seed)
        {
            // Hilly generated terrain, where hills beside the valley rise far above where it runs: wherever the carving
            // lowers the ground, it leaves no slope steeper than 0.6 m per metre that the ground did not already have.
            var size = new MapSize(64, 64);
            var ground = ElevationGenerator.Generate(size, new SimRng(seed), ElevationSettings.Default, 0f, Scale).Elevation;
            var river = RiverPath.Generate(ground, GridFixtures.EvenRock(ground), CardinalDirection.West, CardinalDirection.South, 20f, seed, Scale);

            var carved = ValleyCarving.Carved(ground, river, 20f, 0f, Scale);

            var vertices = carved.VertexSize;
            for (int y = 0; y < vertices.Y; y++)
            for (int x = 0; x < vertices.X; x++)
            foreach (CompassDirection direction in Enum.GetValues(typeof(CompassDirection)))
            {
                var (dx, dy) = direction.Step();
                if (!vertices.Contains(x + dx, y + dy)) continue;
                bool lowered = carved[x, y] < ground[x, y] || carved[x + dx, y + dy] < ground[x + dx, y + dy];
                if (!lowered) continue;
                float run = direction.StepLength() * Scale.MetersPerTile;
                float before = Math.Abs(ground[x + dx, y + dy] - ground[x, y]) / run;
                float after = Math.Abs(carved[x + dx, y + dy] - carved[x, y]) / run;
                Assert.LessOrEqual(after, Math.Max(0.6f, before) + 1e-3f, $"from ({x}, {y}) toward {direction}");
            }
        }
    }
}
