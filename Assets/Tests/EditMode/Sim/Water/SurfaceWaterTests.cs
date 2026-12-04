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

        // 100 mm of rain at -20 C, where open water loses only 1 mm a year (Runoff.EvaporatingPower): nearly all the
        // rain runs off (Runoff.At), and under water rain less evaporation replaces almost the same, so a vertex going
        // under changes its water by about 5e-9 m3 a year. Only the sources move water.
        private const float BalancedRain = 100f;
        private const float BalancedTemperature = -20f;

        // A volume in cubic metres over one tick, as m3/s.
        private static float PerTick(double cubicMetres) => (float)(cubicMetres / SurfaceWater.TickSeconds);

        // Water on the ground with every vertex flowing east (GridFixtures.EastwardFlow), the given sources in m3/s,
        // and the same rain and warmth everywhere.
        private static SurfaceWater FlowingEast(HeightMap ground, FloatMap sources, float rain = BalancedRain, float temperature = BalancedTemperature,
            GridScale? scale = null, WaterTransfers transfers = null) =>
            new SurfaceWater(ground, PitFilling.Filled(ground), GridFixtures.EastwardFlow(ground.Size), sources,
                GridFixtures.Level(ground.Size, rain), GridFixtures.Level(ground.Size, temperature), scale ?? Scale, transfers);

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
            var water = FlowingEast(ground, Source(ground.Size, 2, 4, PerTick(36)));
            var body = water.Bodies.All[0];

            // 36 m3 a tick; the hollow holds 600 m3.
            for (int tick = 0; tick < 10; tick++) water.Tick();

            Assert.AreEqual(600.0, body.Capacity, 1e-6);
            Assert.AreEqual(360.0, water.VolumeOf(body), 1e-3);
            Assert.AreEqual(0f, water.SpillOf(body));
            Assert.AreEqual(0f, water.OutflowLastTick);
            Assert.AreEqual(0f, water.Discharge[5, 4]);
            Assert.AreEqual(PerTick(36), water.Discharge[3, 4], PerTick(1e-3));

            for (int tick = 0; tick < 10; tick++) water.Tick();

            Assert.AreEqual(body.Capacity, water.VolumeOf(body), 1e-6);
            Assert.AreEqual(body.SpillLevelMeters, water.LevelOf(body), 1e-5f);
            Assert.AreEqual(PerTick(36), water.SpillOf(body), PerTick(1e-3));
            Assert.AreEqual(PerTick(36), water.Discharge[5, 4], PerTick(1e-3));
            Assert.AreEqual(PerTick(36), water.OutflowLastTick, PerTick(1e-3));
        }

        [Test]
        public void Tick_AChainOfBodies_FillsFromTheTop()
        {
            var ground = Hollows(10, (3, 4), (6, 4));
            var water = FlowingEast(ground, Source(ground.Size, 1, 4, PerTick(36)));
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
            Assert.AreEqual(PerTick(36), water.OutflowLastTick, PerTick(1e-3));
        }

        [Test]
        public void Tick_AFlowThatLeavesABodyAndComesBack_StillFillsItThenSpills()
        {
            var ground = WaterBodiesTests.UAroundItsRim();
            var water = FlowingEast(ground, Source(ground.Size, 1, 4, PerTick(36)));
            var body = water.Bodies.All[0];

            // Five tiles 6 m deep hold 3000 m3, filled during the 84th tick at 36 m3 a tick.
            for (int tick = 0; tick < 83; tick++) water.Tick();
            Assert.AreEqual(0f, water.OutflowLastTick);
            water.Tick();
            water.Tick();

            Assert.AreEqual(body.Capacity, water.VolumeOf(body), 1e-6);
            Assert.AreEqual(PerTick(36), water.OutflowLastTick, PerTick(1e-3));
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

            // 843.75 mm a year off one 10 m tile, for a season.
            double lost = 0.84375 * 100 / SecondsPerYear * SurfaceWater.TickSeconds;
            Assert.AreEqual(body.Capacity - lost, water.VolumeOf(body), 1e-4);
            Assert.AreEqual(0f, water.SpillOf(body));
        }

        [Test]
        public void Tick_RainOnAFullLake_BeyondItsEvaporation_Spills()
        {
            // The hollow's vertex sends the runoff of its 1000 mm of rain at 0 C; under water, that gives way to the rain.
            var ground = Hollows(8, (4, 4));
            float runoff = (float)(Runoff.At(1000f, 0f) / 1000.0 * 100 / SecondsPerYear);
            var water = FlowingEast(ground, Source(ground.Size, 4, 4, runoff), rain: 1000f, temperature: 0f);
            var body = water.Bodies.All[0];
            water.SetVolume(body, body.Capacity);

            water.Tick();

            // 1000 mm of rain less 300 mm of evaporation, a year, over one 10 m tile.
            Assert.AreEqual(0.7f * 100f / SecondsPerYear, water.SpillOf(body), 1e-9f);
            Assert.AreEqual(water.SpillOf(body), water.OutflowLastTick, 1e-9f);
        }

        [Test]
        public void Tick_UnderWater_AVertexsRunoffGivesWayToRainMinusEvaporation_ButOtherInflowKeepsFlowing()
        {
            // 800 mm of rain at 15 C: the hollow's vertex sends its runoff, and a river coming in there adds 36 m3 a
            // tick. Under water, its runoff gives way to rain less open-water evaporation; the river keeps coming. The
            // water covers the vertex from the tick's start, so it does for the whole tick.
            var ground = Hollows(8, (4, 4));
            double runoff = Runoff.At(800f, 15f) / 1000.0 * 100 / SecondsPerYear;
            double river = PerTick(36);
            var water = FlowingEast(ground, Source(ground.Size, 4, 4, (float)(runoff + river)), rain: 800f, temperature: 15f);
            var body = water.Bodies.All[0];
            double lakeSurface = (0.8 - 0.84375) * 100 / SecondsPerYear;

            water.Tick();
            Assert.AreEqual((lakeSurface + river) * SurfaceWater.TickSeconds, water.VolumeOf(body), 1e-3);

            water.Tick();
            Assert.AreEqual(2 * (lakeSurface + river) * SurfaceWater.TickSeconds, water.VolumeOf(body), 1e-3);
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
                FlowingEast(fine, Source(fine.Size, 1, 2, PerTick(360)), scale: new GridScale(10f, 2f)),
                FlowingEast(fineSteps, Source(fineSteps.Size, 1, 2, PerTick(360)), scale: new GridScale(10f, 1f)),
                FlowingEast(coarse, Source(coarse.Size, 0, 1, PerTick(360)), scale: new GridScale(20f, 2f)),
            };

            foreach (var water in waters)
            {
                var body = water.Bodies.All[0];
                Assert.AreEqual(1600.0, body.Capacity, 1e-6);
                for (int tick = 0; tick < 3; tick++) water.Tick();
                Assert.AreEqual(1080.0, water.VolumeOf(body), 1e-3);
                Assert.AreEqual(2.7f, water.LevelOf(body), 1e-4f);
                for (int tick = 0; tick < 3; tick++) water.Tick();
                Assert.AreEqual(PerTick(360), water.OutflowLastTick, PerTick(0.1));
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
            for (int tick = 0; tick < 40; tick++) water.Tick();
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
            for (int tick = 0; tick < 40; tick++) water.Tick();

            foreach (var body in water.Bodies.All)
                Assert.AreEqual(levels[body.Id], water.LevelOf(body), 0.01f, $"body {body.Id}");
        }

        [Test]
        public void Tick_ALakeFillingOverSeveralSeasons_MatchesShortSteps_AndNeverOvershootsItsBalance()
        {
            // Inflow for two and a half tiles of evaporation: the lake over the vertex at 0 m gains about 32 m3 a
            // season, and settles at 2 m (200 m3), where covering the two at 2 m as well would lose more than reaches it.
            // A step forward from below 2 m would carry it past that.
            var ground = SteppedHollow();
            var sources = Source(ground.Size, 0, 2, (float)(2.5 * EvaporationPerTile));
            var seasonal = FlowingEast(ground, sources, rain: 0f, temperature: 15f);
            var fine = FlowingEast(ground, sources, rain: 0f, temperature: 15f);
            var body = seasonal.Bodies.All[0];
            float last = 0f;

            for (int season = 1; season <= 12; season++)
            {
                seasonal.Tick();
                for (int step = 0; step < 100; step++) fine.Advance(SurfaceWater.TickSeconds / 100.0);

                float level = seasonal.LevelOf(body);
                Assert.AreEqual(fine.LevelOf(fine.Bodies.All[0]), level, 0.01f, $"season {season}");
                Assert.GreaterOrEqual(level, last, $"season {season}");
                Assert.LessOrEqual(level, 2f + 1e-5f, $"season {season}");
                last = level;
            }
            Assert.AreEqual(2f, last, 1e-5f);
        }

        [Test]
        public void Advance_RejectsATimeNotMoreThanZeroOrNotFinite()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, new FloatMap(ground.Size));

            Assert.Throws<ArgumentOutOfRangeException>(() => water.Advance(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => water.Advance(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => water.Advance(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => water.Advance(double.PositiveInfinity));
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

        [Test]
        public void PourIn_BeyondTheBodysCapacity_SpillsTheRestInTheNextTick()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, new FloatMap(ground.Size));
            var body = water.Bodies.All[0];

            water.PourIn(body, body.Capacity + 360);

            Assert.AreEqual(body.Capacity + 360, water.VolumeOf(body), 1e-9);
            Assert.AreEqual(body.SpillLevelMeters, water.LevelOf(body), 1e-5f);
            water.Tick();
            Assert.AreEqual(body.Capacity, water.VolumeOf(body), 1e-3);
            // 360 m3 over the tick.
            Assert.AreEqual(PerTick(360), water.OutflowLastTick, PerTick(1e-3));
        }

        [Test]
        public void Release_FlowsOnInTheNextTick_AndOnlyThen()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, new FloatMap(ground.Size));
            water.Release(6, 2, 720);
            water.Release(6, 2, 180);

            Assert.AreEqual(900.0, water.ReleasedVolume, 1e-9);
            Assert.AreEqual(900.0, water.ReleasedAt(6, 2), 1e-9);
            water.Tick();
            Assert.AreEqual(PerTick(900), water.OutflowLastTick, PerTick(1e-3));
            Assert.AreEqual(0.0, water.ReleasedVolume);
            water.Tick();
            Assert.AreEqual(0f, water.OutflowLastTick, PerTick(1e-3));
        }

        [Test]
        public void Release_IntoABody_GoesIntoIt()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, new FloatMap(ground.Size));
            var body = water.Bodies.All[0];

            water.Release(4, 4, 100);
            water.Tick();

            Assert.AreEqual(100.0, water.VolumeOf(body), 1e-3);
            Assert.AreEqual(0f, water.OutflowLastTick, 1e-6f);
        }

        [Test]
        public void UpdateDischarge_ShowsTheFlowWithoutMovingAnyWater()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, Source(ground.Size, 2, 4, 0.01f));
            var body = water.Bodies.All[0];
            water.SetVolume(body, body.Capacity);
            water.Release(6, 6, 50);

            water.UpdateDischarge();

            // The released water shows flowing as it will in the next tick, but still waits for it.
            Assert.AreEqual(body.Capacity, water.VolumeOf(body));
            Assert.AreEqual(50.0, water.ReleasedVolume);
            Assert.AreEqual(0.01f, water.Discharge[3, 4], 1e-7f);
            Assert.AreEqual(0.01f, water.Discharge[5, 4], 1e-6f);
            Assert.AreEqual(PerTick(50), water.Discharge[7, 6], PerTick(1e-3));
            Assert.AreEqual(0.01f + PerTick(50), water.OutflowLastTick, 1e-8f);
        }

        [Test]
        public void PourInAndRelease_RejectAVolumeBelowZeroOrNotFinite()
        {
            var ground = Hollows(8, (4, 4));
            var water = FlowingEast(ground, new FloatMap(ground.Size));
            var body = water.Bodies.All[0];

            Assert.Throws<ArgumentOutOfRangeException>(() => water.PourIn(body, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => water.PourIn(body, double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => water.Release(1, 1, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => water.Release(1, 1, double.PositiveInfinity));
        }

        // Hollows(8, (4, 4)) with a trench 3 steps deep along row 6, draining east off the map: (4, 6) is a gate's
        // outlet below the hollow's water, two vertices from it. With `stepsPerThree` height steps for every 3 of
        // Hollows' (6 m), so the same ground can be built with steps of another size.
        private static HeightMap HollowBesideATrench(int stepsPerThree = 3)
        {
            var ground = GridFixtures.Level(8, stepsPerThree);
            ground[4, 4] = 0;
            for (int x = 0; x <= 8; x++) ground[x, 6] = 0;
            return ground;
        }

        // A gate from the hollow at (4, 4) to the trench at (4, 6), on a new WaterTransfers for the map.
        private static WaterTransfers OneGate(HeightMap ground, int sill, float maxDischarge, out Gate gate)
        {
            var transfers = new WaterTransfers(ground.Size);
            gate = new Gate((4, 4), (4, 6), sill, maxDischarge);
            transfers.Add(gate);
            return transfers;
        }

        [Test]
        public void Tick_ABottomOutlet_DrainsAFullBodyAtItsRate_DownToItsSill_AndNoLower()
        {
            var ground = HollowBesideATrench();
            var water = FlowingEast(ground, new FloatMap(ground.Size), transfers: OneGate(ground, 1, PerTick(36), out var gate));
            var body = water.Bodies.All[0];
            water.SetVolume(body, body.Capacity);

            water.Tick();

            // 36 m3 a tick, which flows on from the outlet and off the map within the same tick.
            Assert.AreEqual(564.0, water.VolumeOf(body), 1e-3);
            Assert.AreEqual(0.0, water.ReleasedAt(4, 6));
            Assert.AreEqual(PerTick(36), water.DischargeOf(gate), PerTick(1e-3));
            Assert.AreEqual(PerTick(36), water.OutflowLastTick, PerTick(1e-3));

            // Down to the sill, 2 m above the hollow's floor: 200 m3 left in its one 100 m2 tile.
            for (int tick = 0; tick < 20; tick++) water.Tick();
            Assert.AreEqual(200.0, water.VolumeOf(body), 1e-3);
            Assert.AreEqual(0f, water.DischargeOf(gate));
        }

        [Test]
        public void Tick_InflowBelowAGatesRate_PassesThroughIt_AndNothingSpills()
        {
            var ground = HollowBesideATrench();
            var water = FlowingEast(ground, Source(ground.Size, 2, 4, PerTick(18)), transfers: OneGate(ground, 2, PerTick(36), out var gate));
            var body = water.Bodies.All[0];
            water.SetVolume(body, body.Capacity);

            // From full, 18 m3 a tick net out, down to the sill at 4 m (400 m3) within 12 ticks.
            for (int tick = 0; tick < 30; tick++) water.Tick();

            Assert.AreEqual(400.0, water.VolumeOf(body), 1e-3);
            Assert.AreEqual(0f, water.SpillOf(body));
            Assert.AreEqual(PerTick(18), water.DischargeOf(gate), PerTick(1e-3));
            Assert.AreEqual(PerTick(18), water.OutflowLastTick, PerTick(1e-3));
        }

        [Test]
        public void Tick_InflowAboveAGatesRate_StillFillsTheBody_AndSpillsTheRest()
        {
            var ground = HollowBesideATrench();
            var water = FlowingEast(ground, Source(ground.Size, 2, 4, PerTick(72)), transfers: OneGate(ground, 0, PerTick(36), out var gate));
            var body = water.Bodies.All[0];

            // 36 m3 a tick net in: 600 m3 within 17 ticks.
            for (int tick = 0; tick < 30; tick++) water.Tick();

            Assert.AreEqual(body.Capacity, water.VolumeOf(body), 1e-6);
            Assert.AreEqual(PerTick(36), water.DischargeOf(gate), PerTick(1e-3));
            Assert.AreEqual(PerTick(36), water.SpillOf(body), PerTick(1e-3));
            Assert.AreEqual(PerTick(72), water.OutflowLastTick, PerTick(1e-3));
        }

        [Test]
        public void Tick_AClosedGate_ChangesNothing()
        {
            var ground = HollowBesideATrench();
            var gated = FlowingEast(ground, Source(ground.Size, 2, 4, PerTick(36)), transfers: OneGate(ground, 0, 0f, out _));
            var plain = FlowingEast(ground, Source(ground.Size, 2, 4, PerTick(36)));

            for (int tick = 0; tick < 30; tick++)
            {
                gated.Tick();
                plain.Tick();
            }

            Assert.AreEqual(plain.VolumeOf(plain.Bodies.All[0]), gated.VolumeOf(gated.Bodies.All[0]));
            Assert.AreEqual(0.0, gated.ReleasedVolume);
            CollectionAssert.AreEqual(plain.Discharge.Data, gated.Discharge.Data);
        }

        [Test]
        public void Tick_ChangesToAGateOrTheGates_TakeEffectInTheNextTick()
        {
            var ground = HollowBesideATrench();
            var transfers = OneGate(ground, 0, 0f, out var gate);
            var water = FlowingEast(ground, new FloatMap(ground.Size), transfers: transfers);
            water.SetVolume(water.Bodies.All[0], 600);
            water.Tick();
            Assert.AreEqual(0f, water.DischargeOf(gate));

            gate.MaxDischarge = PerTick(36);
            water.Tick();
            Assert.AreEqual(PerTick(36), water.DischargeOf(gate), PerTick(1e-3));

            var second = new Gate((4, 4), (5, 6), 0, PerTick(72));
            transfers.Add(second);
            water.Tick();
            Assert.AreEqual(PerTick(72), water.DischargeOf(second), PerTick(1e-3));

            transfers.Remove(gate);
            transfers.Remove(second);
            water.Tick();
            Assert.AreEqual(0f, water.DischargeOf(gate));
            Assert.AreEqual(0f, water.DischargeOf(second));
        }

        [Test]
        public void Tick_WithAGate_NoWaterIsLostOrMade()
        {
            var ground = HollowBesideATrench();
            float source = PerTick(14.4);
            var water = FlowingEast(ground, Source(ground.Size, 2, 4, source), transfers: OneGate(ground, 1, PerTick(36), out _));
            water.SetVolume(water.Bodies.All[0], 600);
            double start = water.StoredVolume + water.ReleasedVolume;
            double added = 0, left = 0;

            for (int tick = 0; tick < 40; tick++)
            {
                water.Tick();
                added += source * (double)SurfaceWater.TickSeconds;
                left += water.OutflowLastTick * (double)SurfaceWater.TickSeconds;
                Assert.AreEqual(start + added - left, water.StoredVolume + water.ReleasedVolume, 1e-2, $"after tick {tick}");
            }
        }

        [Test]
        public void Tick_AGateWithNoBodyAtItsInlet_OrItsOutletInTheSameBody_PassesNothing()
        {
            var ground = Hollows(8, (4, 4), (5, 4));
            var transfers = new WaterTransfers(ground.Size);
            var dry = new Gate((2, 2), (2, 6), 0, 1f);
            var within = new Gate((4, 4), (5, 4), 0, 1f);
            transfers.Add(dry);
            transfers.Add(within);
            var water = FlowingEast(ground, new FloatMap(ground.Size), transfers: transfers);
            var body = water.Bodies.All[0];
            water.SetVolume(body, body.Capacity);

            water.Tick();

            Assert.AreEqual(body.Capacity, water.VolumeOf(body), 1e-3);
            Assert.AreEqual(0f, water.DischargeOf(dry));
            Assert.AreEqual(0f, water.DischargeOf(within));
            Assert.AreEqual(0.0, water.ReleasedVolume);
        }

        [Test]
        public void Tick_AGateNeverLetsWaterOutBelowTheWaterAtItsOutlet()
        {
            // Two hollows of one tile: the gate from the west one, half full (3 m), to the east one, full (6 m), on
            // higher water; and to the ground beside it (6 m), on higher ground.
            var ground = Hollows(8, (2, 4), (6, 4));
            var transfers = new WaterTransfers(ground.Size);
            var toLake = new Gate((2, 4), (6, 4), 0, 1f);
            var toGround = new Gate((2, 4), (2, 2), 0, 1f);
            transfers.Add(toLake);
            transfers.Add(toGround);
            var water = FlowingEast(ground, new FloatMap(ground.Size), transfers: transfers);
            var west = water.Bodies.At(2, 4);
            var east = water.Bodies.At(6, 4);
            water.SetVolume(west, 300);
            water.SetVolume(east, east.Capacity);

            water.Tick();

            Assert.AreEqual(300.0, water.VolumeOf(west), 1e-3);
            Assert.AreEqual(0f, water.DischargeOf(toLake));
            Assert.AreEqual(0f, water.DischargeOf(toGround));
        }

        [Test]
        public void Tick_AGateToALowerLake_DrainsUntilTheirLevelsMeet()
        {
            // Two hollows of one tile, the west one full and the east one empty: 36 m3 a tick through the gate.
            var ground = Hollows(8, (2, 4), (6, 4));
            var transfers = new WaterTransfers(ground.Size);
            var gate = new Gate((2, 4), (6, 4), 0, PerTick(36));
            transfers.Add(gate);
            var water = FlowingEast(ground, new FloatMap(ground.Size), transfers: transfers);
            var west = water.Bodies.At(2, 4);
            var east = water.Bodies.At(6, 4);
            water.SetVolume(west, west.Capacity);

            for (int tick = 0; tick < 30; tick++) water.Tick();

            // Equal tiles, so equal levels at 300 m3 each. The gate stops when the west lake reaches the east one's
            // level as it stood at the tick's start, so the west one can end lower by up to one tick's flow (36 m3,
            // 0.36 m over one tile).
            Assert.AreEqual(600.0, water.VolumeOf(west) + water.VolumeOf(east), 1e-2);
            Assert.AreEqual(300.0, water.VolumeOf(west), 36.0 + 1e-3);
            Assert.AreEqual(water.LevelOf(west), water.LevelOf(east), 0.36f + 1e-3f);
            Assert.AreEqual(0f, water.DischargeOf(gate));
        }

        [Test]
        public void StartAtBalance_WithAGate_SpillsWhatItCannotPass_OrSettlesAtItsSill()
        {
            var ground = HollowBesideATrench();

            // More than the gate passes: full, spilling the rest less the hollow's evaporation.
            var high = FlowingEast(ground, Source(ground.Size, 2, 4, 0.02f), rain: 0f, temperature: 15f, transfers: OneGate(ground, 1, 0.01f, out var highGate));
            var highBody = high.Bodies.All[0];
            high.StartAtBalance();
            Assert.AreEqual(highBody.Capacity, high.VolumeOf(highBody));
            Assert.AreEqual(0.01f, high.DischargeOf(highGate), 1e-7f);
            Assert.AreEqual(0.01 - EvaporationPerTile, high.SpillOf(highBody), 1e-7);
            Assert.AreEqual(0.02 - EvaporationPerTile, high.OutflowLastTick, 1e-7);

            // Less: at the sill, 2 m up (200 m3), the gate passing all that reaches the lake less its evaporation.
            var low = FlowingEast(ground, Source(ground.Size, 2, 4, 0.005f), rain: 0f, temperature: 15f, transfers: OneGate(ground, 1, 0.01f, out var lowGate));
            var lowBody = low.Bodies.All[0];
            low.StartAtBalance();
            Assert.AreEqual(200.0, low.VolumeOf(lowBody), 1e-6);
            Assert.AreEqual(0f, low.SpillOf(lowBody));
            Assert.AreEqual(0.005 - EvaporationPerTile, low.DischargeOf(lowGate), 1e-7);
            Assert.AreEqual(0.005 - EvaporationPerTile, low.OutflowLastTick, 1e-7);
        }

        [Test]
        public void Tick_AGateSendingWaterRoundInACircle_SendsItOnInTheNextTick_AndNoWaterIsLostOrMade()
        {
            // A gate from the east hollow, half full, to the empty west one, which spills east back into it: the water
            // goes round in a circle, so no order puts the gate's outlet after its body, and its water flows on from
            // the outlet in the next tick.
            var ground = Hollows(8, (2, 4), (4, 4));
            var transfers = new WaterTransfers(ground.Size);
            var gate = new Gate((4, 4), (2, 4), 0, PerTick(36));
            transfers.Add(gate);
            var water = FlowingEast(ground, new FloatMap(ground.Size), transfers: transfers);
            var west = water.Bodies.At(2, 4);
            var east = water.Bodies.At(4, 4);
            water.SetVolume(east, 300);

            water.Tick();

            Assert.AreEqual(264.0, water.VolumeOf(east), 1e-3);
            Assert.AreEqual(0.0, water.VolumeOf(west));
            Assert.AreEqual(36.0, water.ReleasedAt(2, 4), 1e-3);
            Assert.AreEqual(PerTick(36), water.DischargeOf(gate), PerTick(1e-3));
            for (int tick = 0; tick < 5; tick++)
            {
                water.Tick();
                Assert.AreEqual(300.0, water.VolumeOf(east) + water.VolumeOf(west) + water.ReleasedVolume, 1e-3, $"after tick {tick}");
                Assert.AreEqual(0f, water.OutflowLastTick);
            }
            Assert.Greater(water.VolumeOf(west), 0.0);
        }

        [Test]
        public void Tick_AGate_TheSameGroundInMetres_WithHeightStepsOfTwoSizes_PassesTheSameWater()
        {
            // The hollow 6 m deep and the sill 2 m up: 3 and 1 steps of 2 m, or 6 and 2 steps of 1 m.
            var coarse = HollowBesideATrench(3);
            var fine = HollowBesideATrench(6);
            var waters = new[]
            {
                FlowingEast(coarse, new FloatMap(coarse.Size), scale: new GridScale(10f, 2f), transfers: OneGate(coarse, 1, PerTick(36), out var coarseGate)),
                FlowingEast(fine, new FloatMap(fine.Size), scale: new GridScale(10f, 1f), transfers: OneGate(fine, 2, PerTick(36), out var fineGate)),
            };
            var transfers = new[] { coarseGate, fineGate };

            for (int i = 0; i < waters.Length; i++)
            {
                var water = waters[i];
                var body = water.Bodies.All[0];
                Assert.AreEqual(600.0, body.Capacity, 1e-6);
                water.SetVolume(body, body.Capacity);
                for (int tick = 0; tick < 5; tick++) water.Tick();
                Assert.AreEqual(420.0, water.VolumeOf(body), 1e-3);
                for (int tick = 0; tick < 20; tick++) water.Tick();
                Assert.AreEqual(200.0, water.VolumeOf(body), 1e-3);
                Assert.AreEqual(0f, water.DischargeOf(transfers[i]));
            }
        }

        // A canal along column x from row `from` to row `to`, its bed level at `bed` steps.
        private static Channel ColumnChannel(int x, int from, int to, int bed, float maxDischarge)
        {
            var route = new (int x, int y)[to - from + 1];
            var beds = new int[route.Length];
            for (int i = 0; i < route.Length; i++)
            {
                route[i] = (x, from + i);
                beds[i] = bed;
            }
            return new Channel(route, beds, maxDischarge);
        }

        private static WaterTransfers With(HeightMap ground, WaterTransfer gate)
        {
            var transfers = new WaterTransfers(ground.Size);
            transfers.Add(gate);
            return transfers;
        }

        [TestCase(0.25f, 0.25f)]
        [TestCase(1f, 1f)]
        [TestCase(5f, 1f)]
        public void Tick_AChannelFromAStream_TakesUpToItsMaxDischarge_AndDeliversItAtItsEnd(float maxDischarge, float taken)
        {
            var ground = GridFixtures.Level(8, 3);
            var canal = ColumnChannel(3, 2, 5, 3, maxDischarge);
            var water = FlowingEast(ground, Source(ground.Size, 1, 2, 1f), transfers: With(ground, canal));

            water.Tick();

            Assert.AreEqual(taken, water.DischargeOf(canal), 1e-6f);
            Assert.AreEqual(1f - taken, water.Discharge[3, 2], 1e-6f, "what goes on down the stream");
            Assert.AreEqual(1f - taken, water.Discharge[6, 2], 1e-6f);
            Assert.AreEqual(taken, water.Discharge[6, 5], 1e-6f, "what runs on from the canal's end");
            Assert.AreEqual(1f, water.OutflowLastTick, 1e-6f, "water was made or lost");
            Assert.AreEqual(taken, water.ChannelDischarge()[3, 3], 1e-6f);
            Assert.AreEqual(taken, water.ChannelDischarge()[3, 4], 1e-6f);
            Assert.AreEqual(0f, water.ChannelDischarge()[3, 2]);
            Assert.AreEqual(0f, water.ChannelDischarge()[3, 5]);
        }

        [Test]
        public void Tick_AStreamCrossingAChannel_DoesNotMixWithIt()
        {
            var ground = GridFixtures.Level(8, 3);
            var sources = Source(ground.Size, 1, 2, 1f);
            sources[1, 4] = 2f;
            var water = FlowingEast(ground, sources, transfers: With(ground, ColumnChannel(3, 2, 6, 3, 0.5f)));

            water.Tick();

            Assert.AreEqual(2f, water.Discharge[3, 4], 1e-6f);
            Assert.AreEqual(2f, water.Discharge[6, 4], 1e-6f);
            Assert.AreEqual(0.5f, water.Discharge[6, 6], 1e-6f);
        }

        [Test]
        public void Depth_AChannelIsWetOnItsOwnVertices_ButNotUnderARaisedBed()
        {
            var ground = GridFixtures.Level(8, 3);
            ground[3, 4] = 1;
            var canal = ColumnChannel(3, 2, 6, 3, 5f);
            var water = new SurfaceWater(ground, ground, GridFixtures.EastwardFlow(ground.Size), Source(ground.Size, 1, 2, 5f),
                GridFixtures.Level(ground.Size, BalancedRain), GridFixtures.Level(ground.Size, BalancedTemperature), Scale, With(ground, canal));

            water.Tick();

            var depth = water.Depth();
            Assert.AreEqual(StreamChannel.DepthAt(5f), depth[3, 3], 1e-5f);
            Assert.AreEqual(0f, depth[3, 4], "ground under a raised bed");
            Assert.AreEqual(0f, depth[2, 3], "ground beside the canal");
            Assert.AreEqual(0f, depth[4, 3], "ground beside the canal");
        }

        [Test]
        public void Tick_AChannelFromALake_DrawsOnlyTheWaterAboveItsSill()
        {
            // A lake of one vertex, 6 m deep; the canal's sill 2 steps (4 m) up it, its bed raised clear of nothing else.
            var ground = Hollows(8, (4, 2));
            var canal = ColumnChannel(4, 2, 5, 2, 10f);
            var water = FlowingEast(ground, new FloatMap(ground.Size), transfers: With(ground, canal));
            var body = water.Bodies.All[0];
            water.SetVolume(body, body.Capacity);

            water.Tick();

            Assert.AreEqual(4f, water.LevelOf(body), 1e-4f);
            Assert.AreEqual(PerTick(200), water.DischargeOf(canal), PerTick(1e-2));
            Assert.AreEqual(PerTick(200), water.Discharge[6, 5], PerTick(1e-2));
        }

        [Test]
        public void Tick_AChannelMeetingALakeOnItsWay_GivesItItsWater()
        {
            var ground = Hollows(8, (3, 4));
            var canal = ColumnChannel(3, 2, 6, 3 + 1, 1f);
            // The bed stands a step above the lake's overflow level, so the canal passes over; lowered to it, it does not.
            var over = FlowingEast(ground, Source(ground.Size, 1, 2, PerTick(36)), transfers: With(ground, canal));
            Assert.AreEqual(4, canal.DeliveryIndex(over.Bodies));
            var cut = ColumnChannel(3, 2, 6, 2, 1f);
            var into = FlowingEast(ground, Source(ground.Size, 1, 2, PerTick(36)), transfers: With(ground, cut));

            into.Tick();

            Assert.AreEqual(2, cut.DeliveryIndex(into.Bodies));
            Assert.AreEqual(36.0, into.VolumeOf(into.Bodies.All[0]), 1e-2);
            Assert.AreEqual(0f, into.Discharge[6, 6]);
        }

        [Test]
        public void WouldCircle_WhenTheOutletDrainsPastTheInlet()
        {
            var ground = GridFixtures.Level(8, 3);
            var water = FlowingEast(ground, new FloatMap(ground.Size));
            var back = new Channel(new[] { (5, 2), (5, 3), (4, 3), (3, 3), (3, 2) }, new[] { 3, 3, 3, 3, 3 }, 1f);

            Assert.IsTrue(water.WouldCircle(back));
            Assert.IsFalse(water.WouldCircle(ColumnChannel(3, 2, 5, 3, 1f)));
        }

        [TestCase(10f, 2f, 2)]
        [TestCase(20f, 1f, 4)]
        public void Tick_AChannelFromALake_IsTheSameInMetresAtAnyStepSize(float tile, float step, int sill)
        {
            // The same lake in metres: 6 m deep, with 400 m2 of it at either tile size, the canal's sill 4 m up.
            var scale = new GridScale(tile, step);
            var ground = GridFixtures.Level(8, (int)(6 / step));
            int tilesOfLake = (int)(400 / (tile * tile));
            for (int x = 2; x < 2 + tilesOfLake; x++) ground[x, 2] = 0;
            var canal = ColumnChannel(2, 2, 5, (int)(4 / step), 10f);
            var water = FlowingEast(ground, new FloatMap(ground.Size), scale: scale, transfers: With(ground, canal));
            var body = water.Bodies.All[0];
            water.SetVolume(body, body.Capacity);

            water.Tick();

            Assert.AreEqual(4f, water.LevelOf(body), 1e-4f);
            Assert.AreEqual(PerTick(800), water.DischargeOf(canal), PerTick(1e-1));
        }
    }
}
