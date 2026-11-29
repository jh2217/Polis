using System;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;
using Polis.Sim.Water;

namespace Polis.Sim.Tests.Water
{
    public class SurfaceWaterTests
    {
        private static readonly GridScale Scale = new GridScale(10f, 2f);
        private const float SecondsPerYear = 365.25f * 24f * 3600f;

        // At 0 C open water evaporates 300 mm a year (Runoff.EvaporatingPower), so with 300 mm of rain a lake's surface
        // gains and loses nothing, and only the sources move water.
        private const float BalancedRain = 300f;
        private const float BalancedTemperature = 0f;

        // Water on the ground with every vertex flowing east (GridFixtures.EastwardFlow), the given sources in m3/s,
        // and the same rain and warmth everywhere.
        private static SurfaceWater FlowingEast(HeightMap ground, FloatMap sources, float rain = BalancedRain, float temperature = BalancedTemperature, GridScale? scale = null) =>
            new SurfaceWater(ground, PitFilling.Filled(ground), GridFixtures.EastwardFlow(ground.Size), sources,
                GridFixtures.Level(ground.Size, rain), GridFixtures.Level(ground.Size, temperature), scale ?? Scale);

        // Level ground 3 steps high with a hollow 3 steps (6 m) deep at each given vertex: one tile each, 600 m3.
        private static HeightMap Hollows(int tiles, params (int x, int y)[] hollows)
        {
            var ground = GridFixtures.Level(tiles, 3);
            foreach (var (x, y) in hollows) ground[x, y] = 0;
            return ground;
        }

        private static FloatMap Source(MapSize size, int x, int y, float cubicMetresPerSecond)
        {
            var sources = new FloatMap(size);
            sources[x, y] = cubicMetresPerSecond;
            return sources;
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        public void Tick_WithoutWaterBodies_DischargeIsTheFlowAccumulationOfTheSources(ulong seed)
        {
            // Filled ground has no hollows left.
            var ground = PitFilling.Filled(GridFixtures.Rough(12, seed));
            var flow = FlowDirectionGenerator.Generate(ground);
            var sources = new FloatMap(ground.Size);
            var rng = new SimRng(seed);
            for (int i = 0; i < sources.Data.Length; i++) sources.Data[i] = rng.NextInt(1000) / 1000f;
            var water = new SurfaceWater(ground, ground, flow, sources, GridFixtures.Level(ground.Size, 800f), GridFixtures.Level(ground.Size, 15f), Scale);

            water.Tick();

            Assert.IsEmpty(water.Bodies.All);
            CollectionAssert.AreEqual(FlowAccumulation.Accumulated(flow, sources).Data, water.Discharge.Data);
            double total = 0;
            foreach (float q in sources.Data) total += q;
            Assert.AreEqual(total, water.OutflowLastTick, total * 1e-5);
        }

        [Test]
        public void Tick_AnEmptyBody_TakesInItsInflow_AndPassesNothingOn_UntilItIsFull()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, Source(ground.Size, 2, 4, 0.01f));
            var body = water.Bodies.All[0];

            // 0.01 m3/s for an hour is 36 m3 a tick; the hollow holds 600 m3.
            for (int tick = 0; tick < 10; tick++) water.Tick();

            Assert.AreEqual(600.0, body.Capacity, 1e-6);
            Assert.AreEqual(360.0, water.VolumeOf(body), 1e-3);
            Assert.AreEqual(0f, water.SpillOf(body));
            Assert.AreEqual(0f, water.OutflowLastTick);
            Assert.AreEqual(0f, water.Discharge[5, 4]);
            Assert.AreEqual(0.01f, water.Discharge[3, 4], 1e-7f);

            for (int tick = 0; tick < 10; tick++) water.Tick();

            Assert.AreEqual(body.Capacity, water.VolumeOf(body), 1e-6);
            Assert.AreEqual(body.SpillLevelMeters, water.LevelOf(body), 1e-5f);
            Assert.AreEqual(0.01f, water.SpillOf(body), 1e-6f);
            Assert.AreEqual(0.01f, water.Discharge[5, 4], 1e-6f);
            Assert.AreEqual(0.01f, water.OutflowLastTick, 1e-6f);
        }

        [Test]
        public void Tick_AChainOfBodies_FillsFromTheTop()
        {
            var ground = Hollows(10, (3, 4), (6, 4));
            var water = FlowingEast(ground, Source(ground.Size, 1, 4, 0.01f));
            var upper = water.Bodies.At(3, 4);
            var lower = water.Bodies.At(6, 4);

            // 600 m3 each at 36 m3 a tick: the upper fills in under 17 ticks, the lower in under 17 more.
            for (int tick = 0; tick < 16; tick++) water.Tick();
            Assert.AreEqual(0.0, water.VolumeOf(lower));
            for (int tick = 0; tick < 20; tick++) water.Tick();

            Assert.AreEqual(upper.Capacity, water.VolumeOf(upper), 1e-6);
            Assert.Greater(water.VolumeOf(lower), 0.0);
            for (int tick = 0; tick < 20; tick++) water.Tick();
            Assert.AreEqual(lower.Capacity, water.VolumeOf(lower), 1e-6);
            Assert.AreEqual(0.01f, water.OutflowLastTick, 1e-6f);
        }

        [Test]
        public void Tick_AFlowThatLeavesABodyAndComesBack_StillFillsItThenSpills()
        {
            var ground = WaterBodiesTests.UAroundItsRim();
            var water = FlowingEast(ground, Source(ground.Size, 1, 4, 0.01f));
            var body = water.Bodies.All[0];

            // Five tiles 6 m deep hold 3000 m3, filled during the 84th tick at 36 m3 a tick.
            for (int tick = 0; tick < 83; tick++) water.Tick();
            Assert.AreEqual(0f, water.OutflowLastTick);
            water.Tick();
            water.Tick();

            Assert.AreEqual(body.Capacity, water.VolumeOf(body), 1e-6);
            Assert.AreEqual(0.01f, water.OutflowLastTick, 1e-6f);
        }

        [TestCase(1UL)]
        [TestCase(4UL)]
        public void Tick_OnRoughGround_EveryTickBalances(ulong seed)
        {
            var ground = GridFixtures.Rough(12, seed);
            var filled = PitFilling.Filled(ground);
            var flow = FlowDirectionGenerator.Generate(filled);
            var sources = new FloatMap(ground.Size);
            var rng = new SimRng(seed);
            // Sources only on land outside the hollows, so lakes rising over them change nothing.
            for (int i = 0; i < sources.Data.Length; i++)
                if (filled.Data[i] == ground.Data[i]) sources.Data[i] = rng.NextInt(100) / 1000f;
            double total = 0;
            foreach (float q in sources.Data) total += q;
            var water = new SurfaceWater(ground, filled, flow, sources,
                GridFixtures.Level(ground.Size, BalancedRain), GridFixtures.Level(ground.Size, BalancedTemperature), Scale);
            Assert.IsNotEmpty(water.Bodies.All);

            for (int tick = 0; tick < 500; tick++)
            {
                double before = water.StoredVolume;
                water.Tick();
                double stored = (water.StoredVolume - before) / SurfaceWater.TickSeconds;
                Assert.AreEqual(total, water.OutflowLastTick + stored, total * 1e-4, $"tick {tick}");
            }
        }

        [Test]
        public void Tick_AFullLake_LosesOpenWaterEvaporationFromItsSurface()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, new FloatMap(ground.Size), rain: 0f, temperature: 15f);
            var body = water.Bodies.All[0];
            water.SetVolume(body, body.Capacity);

            water.Tick();

            // 843.75 mm a year off one 10 m tile, for an hour.
            double lost = 0.84375 * 100 / SecondsPerYear * SurfaceWater.TickSeconds;
            Assert.AreEqual(body.Capacity - lost, water.VolumeOf(body), 1e-6);
            Assert.AreEqual(0f, water.SpillOf(body));
        }

        [Test]
        public void Tick_RainOnAFullLake_BeyondItsEvaporation_Spills()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, new FloatMap(ground.Size), rain: 1000f, temperature: 0f);
            var body = water.Bodies.All[0];
            water.SetVolume(body, body.Capacity);

            water.Tick();

            // 1000 mm of rain less 300 mm of evaporation, a year, over one 10 m tile.
            Assert.AreEqual(0.7f * 100f / SecondsPerYear, water.SpillOf(body), 1e-9f);
            Assert.AreEqual(water.SpillOf(body), water.OutflowLastTick, 1e-9f);
        }

        [Test]
        public void Tick_UnderWater_AVertexsRunoffGivesWayToRainMinusEvaporation()
        {
            // The hollow's own vertex sends 0.01 m3/s of runoff; once under water it gets rain and evaporation instead.
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, Source(ground.Size, 4, 4, 0.01f), rain: 0f, temperature: 15f);
            var body = water.Bodies.All[0];

            water.Tick();
            Assert.AreEqual(36.0, water.VolumeOf(body), 1e-4, "dry ground takes its runoff");

            water.Tick();
            double lost = 0.84375 * 100 / SecondsPerYear * SurfaceWater.TickSeconds;
            Assert.AreEqual(36.0 - lost, water.VolumeOf(body), 1e-4, "standing water takes rain and evaporation");
        }

        [Test]
        public void Tick_ALakeWithNoRain_DriesUp_ButNeverBelowEmpty()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, new FloatMap(ground.Size), rain: 0f, temperature: 30f);
            var body = water.Bodies.All[0];
            water.SetVolume(body, 0.5);

            for (int tick = 0; tick < 100; tick++) water.Tick();

            Assert.AreEqual(0.0, water.VolumeOf(body));
            Assert.AreEqual(0f, water.LevelOf(body));
        }

        [Test]
        public void Tick_IsDeterministic()
        {
            SurfaceWater Run()
            {
                var ground = GridFixtures.Rough(12, 9);
                var filled = PitFilling.Filled(ground);
                var sources = GridFixtures.Level(ground.Size, 0.002f);
                var water = new SurfaceWater(ground, filled, FlowDirectionGenerator.Generate(filled), sources,
                    GridFixtures.Level(ground.Size, 600f), GridFixtures.Level(ground.Size, 12f), Scale);
                for (int tick = 0; tick < 200; tick++) water.Tick();
                return water;
            }

            var first = Run();
            var second = Run();

            CollectionAssert.AreEqual(first.Discharge.Data, second.Discharge.Data);
            foreach (var body in first.Bodies.All)
                Assert.AreEqual(first.VolumeOf(body), second.VolumeOf(second.Bodies.All[body.Id]));
        }

        [Test]
        public void Tick_TheSameGroundInMetres_OnTilesOfTwoSizes_FillsAndSpillsAlike()
        {
            // A hollow 4 m deep and 20 m across: four 10 m tiles with 2 m steps, four with 1 m steps, or one 20 m tile.
            var fine = GridFixtures.Level(6, 2);
            foreach (var (x, y) in new[] { (2, 2), (3, 2), (2, 3), (3, 3) }) fine[x, y] = 0;
            var fineSteps = GridFixtures.Level(6, 4);
            foreach (var (x, y) in new[] { (2, 2), (3, 2), (2, 3), (3, 3) }) fineSteps[x, y] = 0;
            var coarse = GridFixtures.Level(3, 2);
            coarse[1, 1] = 0;

            var waters = new[]
            {
                FlowingEast(fine, Source(fine.Size, 1, 2, 0.1f), scale: new GridScale(10f, 2f)),
                FlowingEast(fineSteps, Source(fineSteps.Size, 1, 2, 0.1f), scale: new GridScale(10f, 1f)),
                FlowingEast(coarse, Source(coarse.Size, 0, 1, 0.1f), scale: new GridScale(20f, 2f)),
            };

            foreach (var water in waters)
            {
                var body = water.Bodies.All[0];
                Assert.AreEqual(1600.0, body.Capacity, 1e-6);
                for (int tick = 0; tick < 3; tick++) water.Tick();
                Assert.AreEqual(1080.0, water.VolumeOf(body), 1e-3);
                Assert.AreEqual(2.7f, water.LevelOf(body), 1e-4f);
                for (int tick = 0; tick < 3; tick++) water.Tick();
                Assert.AreEqual(0.1f, water.OutflowLastTick, 1e-5f);
            }
        }

        // Open-water evaporation at 15 C (843.75 mm a year) off one 10 m tile, in m3/s.
        private const double EvaporationPerTile = 0.84375 * 100 / SecondsPerYear;

        // Level ground 3 steps high with a stepped hollow: grounds of 0, 2, 2 and 4 m, filling to 6 m (1600 m3).
        private static HeightMap SteppedHollow()
        {
            var ground = GridFixtures.Level(6, 3);
            ground[2, 2] = 0;
            ground[3, 2] = 1;
            ground[2, 3] = 1;
            ground[3, 3] = 2;
            return ground;
        }

        [Test]
        public void StartAtBalance_ABodyTakingInMoreThanItCouldLose_StartsFullAndSpilling()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, Source(ground.Size, 2, 4, 0.01f), rain: 0f, temperature: 15f);
            var body = water.Bodies.All[0];

            water.StartAtBalance();

            Assert.AreEqual(body.Capacity, water.VolumeOf(body));
            Assert.AreEqual(0.01 - EvaporationPerTile, water.SpillOf(body), 1e-8);
            Assert.AreEqual(water.SpillOf(body), water.OutflowLastTick, 1e-8f);
            water.Tick();
            Assert.AreEqual(body.Capacity, water.VolumeOf(body), 1e-9);
            Assert.AreEqual(0.01 - EvaporationPerTile, water.SpillOf(body), 1e-8);
        }

        [Test]
        public void StartAtBalance_ALakeSpreadsUntilItsSurfaceLosesWhatReachesIt_AndStaysThere()
        {
            // Enough inflow for two and a half tiles of evaporation: the lake covers the vertex at 0 m and stops where
            // it would have to cover the two at 2 m as well, at 2 m.
            var ground = SteppedHollow();
            var water = FlowingEast(ground, Source(ground.Size, 0, 2, (float)(2.5 * EvaporationPerTile)), rain: 0f, temperature: 15f);
            var body = water.Bodies.All[0];

            water.StartAtBalance();

            Assert.AreEqual(2f, water.LevelOf(body), 1e-5f);
            Assert.AreEqual(200.0, water.VolumeOf(body), 1e-6);
            Assert.AreEqual(0f, water.SpillOf(body));
            Assert.AreEqual(0f, water.OutflowLastTick);
            for (int tick = 0; tick < 24 * 365; tick++) water.Tick();
            Assert.AreEqual(2f, water.LevelOf(body), 0.01f);
        }

        [Test]
        public void StartAtBalance_ABodyLosingMoreThanReachesIt_StartsEmpty()
        {
            var ground = SteppedHollow();
            var water = FlowingEast(ground, Source(ground.Size, 0, 2, (float)(0.5 * EvaporationPerTile)), rain: 0f, temperature: 15f);
            var body = water.Bodies.All[0];

            water.StartAtBalance();

            Assert.AreEqual(0.0, water.VolumeOf(body));
            Assert.AreEqual(0f, water.LevelOf(body));
        }

        [Test]
        public void StartAtBalance_AnUpperBodysOverflow_CountsTowardTheOneBelow()
        {
            var ground = Hollows(10, (3, 4), (6, 4));
            var water = FlowingEast(ground, Source(ground.Size, 1, 4, 0.01f), rain: 0f, temperature: 15f);
            var upper = water.Bodies.At(3, 4);
            var lower = water.Bodies.At(6, 4);

            water.StartAtBalance();

            Assert.AreEqual(0.01 - EvaporationPerTile, water.SpillOf(upper), 1e-8);
            Assert.AreEqual(0.01 - 2 * EvaporationPerTile, water.SpillOf(lower), 1e-8);
            Assert.AreEqual(0.01 - 2 * EvaporationPerTile, water.OutflowLastTick, 1e-8);
        }

        [TestCase(1UL)]
        [TestCase(6UL)]
        public void StartAtBalance_OnRoughGround_IsASteadyState(ulong seed)
        {
            var ground = GridFixtures.Rough(16, seed);
            var filled = PitFilling.Filled(ground);
            var sources = new FloatMap(ground.Size);
            var rng = new SimRng(seed);
            for (int i = 0; i < sources.Data.Length; i++) sources.Data[i] = rng.NextInt(100) * 2e-7f;
            var water = new SurfaceWater(ground, filled, FlowDirectionGenerator.Generate(filled), sources,
                GridFixtures.Level(ground.Size, 400f), GridFixtures.Level(ground.Size, 20f), Scale);

            water.StartAtBalance();
            var levels = new float[water.Bodies.All.Count];
            foreach (var body in water.Bodies.All) levels[body.Id] = water.LevelOf(body);
            for (int tick = 0; tick < 24 * 30; tick++) water.Tick();

            foreach (var body in water.Bodies.All)
                Assert.AreEqual(levels[body.Id], water.LevelOf(body), 0.01f, $"body {body.Id}");
        }

        [Test]
        public void Depth_InABody_IsItsLevelLessTheGround()
        {
            var ground = SteppedHollow();
            var water = FlowingEast(ground, new FloatMap(ground.Size));
            water.SetVolume(water.Bodies.All[0], 500);

            var depth = water.Depth();

            // 500 m3 stands 3 m up: over the grounds at 0, 2, 2 and 4 m.
            Assert.AreEqual(3f, depth[2, 2], 1e-5f);
            Assert.AreEqual(1f, depth[3, 2], 1e-5f);
            Assert.AreEqual(1f, depth[2, 3], 1e-5f);
            Assert.AreEqual(0f, depth[3, 3]);
            Assert.AreEqual(0f, depth[1, 2]);
        }

        [Test]
        public void Depth_OnAStream_IsItsDepthForItsDischarge_AcrossItsWidth_OnItsChannelsFloor()
        {
            // 20 m3/s along y = 4, about 22 m wide: it covers the vertices one tile either side, unless higher.
            var ground = GridFixtures.Level(8, 1);
            for (int x = 0; x <= 8; x++) ground[x, 5] = 2;
            var water = FlowingEast(ground, Source(ground.Size, 0, 4, 20f));
            water.Tick();

            var depth = water.Depth();

            for (int x = 0; x <= 8; x++)
            {
                Assert.AreEqual(StreamChannel.DepthAt(20f), depth[x, 4], 1e-6f, $"on the course at x = {x}");
                Assert.AreEqual(StreamChannel.DepthAt(20f), depth[x, 3], 1e-6f, $"beside it at x = {x}");
                Assert.AreEqual(0f, depth[x, 5], $"on the higher bank at x = {x}");
                Assert.AreEqual(0f, depth[x, 2], $"beyond its width at x = {x}");
            }
        }

        [Test]
        public void Depth_TheSameRiverInMetres_OnTilesOfTwoSizes_CoversTheSameWidth()
        {
            // 100 m3/s is 50 m wide: 25 m either side of its course, on 10 m or 20 m tiles.
            var fine = GridFixtures.Level(16, 1);
            var coarse = GridFixtures.Level(8, 1);
            var fineWater = FlowingEast(fine, Source(fine.Size, 0, 8, 100f), scale: new GridScale(10f, 2f));
            var coarseWater = FlowingEast(coarse, Source(coarse.Size, 0, 4, 100f), scale: new GridScale(20f, 2f));
            fineWater.Tick();
            coarseWater.Tick();

            var fineDepth = fineWater.Depth();
            var coarseDepth = coarseWater.Depth();

            // 80 m along the river, at 0, 20 and 40 m from its course.
            Assert.AreEqual(fineDepth[8, 8], coarseDepth[4, 4]);
            Assert.AreEqual(fineDepth[8, 10], coarseDepth[4, 5]);
            Assert.AreEqual(fineDepth[8, 12], coarseDepth[4, 6]);
            Assert.Greater(fineDepth[8, 10], 0f);
            Assert.AreEqual(0f, fineDepth[8, 11]);
            Assert.AreEqual(0f, coarseDepth[4, 6]);
        }

        [Test]
        public void SetVolume_SetsTheLevel_AndRejectsMoreThanTheBodyHolds()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, new FloatMap(ground.Size));
            var body = water.Bodies.All[0];

            water.SetVolume(body, 300);

            Assert.AreEqual(300.0, water.VolumeOf(body));
            Assert.AreEqual(3f, water.LevelOf(body), 1e-5f);
            Assert.Throws<ArgumentOutOfRangeException>(() => water.SetVolume(body, 601));
            Assert.Throws<ArgumentOutOfRangeException>(() => water.SetVolume(body, -1));
        }

        [Test]
        public void Constructor_RejectsSourceMapsOfAnotherSize()
        {
            var ground = Hollows(8, (4, 4));
            var filled = PitFilling.Filled(ground);
            var flow = GridFixtures.EastwardFlow(ground.Size);
            var right = new FloatMap(ground.Size);
            var wrong = new FloatMap(9, 8);

            Assert.Throws<ArgumentException>(() => new SurfaceWater(ground, filled, flow, wrong, right, right, Scale));
            Assert.Throws<ArgumentException>(() => new SurfaceWater(ground, filled, flow, right, wrong, right, Scale));
            Assert.Throws<ArgumentException>(() => new SurfaceWater(ground, filled, flow, right, right, wrong, Scale));
        }
    }
}
