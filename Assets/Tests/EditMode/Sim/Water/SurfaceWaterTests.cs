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
