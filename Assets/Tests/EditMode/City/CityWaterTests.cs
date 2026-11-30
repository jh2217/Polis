using System;
using System.Linq;
using NUnit.Framework;
using Polis.Sim.Edits;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;
using Polis.Sim.Water;

namespace Polis.Sim.City.Tests
{
    public class CityWaterTests
    {
        private static CityMapState MapWithRiver(float inflow)
        {
            var settings = CityMapSettings.Default;
            settings.Elevation.UseSeed = true;
            settings.Elevation.Seed = 8;
            settings.MajorRiver.Inflow = inflow;
            return CityMapGenerator.Generate(new MapSize(40, 40), new SimRng(1), settings);
        }

        [Test]
        public void New_TheMajorRiverRunsAtItsDepthFromTheStart()
        {
            var map = MapWithRiver(20f);

            var depth = new CityWater(map).Depth();

            // Wherever the generated discharge is the river's, the water is as deep as a river of that discharge.
            int riverVertices = 0;
            for (int i = 0; i < depth.Data.Length; i++)
            {
                if (map.Discharge.Data[i] < 20f) continue;
                riverVertices++;
                Assert.GreaterOrEqual(depth.Data[i], StreamChannel.DepthAt(20f) - 1e-4f);
            }
            Assert.Greater(riverVertices, 40);
        }

        [Test]
        public void SurfaceHeight_IsTheGroundPlusTheDepth_InHeightSteps()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);

            var depth = water.Depth();
            var surface = water.SurfaceHeight();

            for (int i = 0; i < surface.Data.Length; i++)
            {
                Assert.GreaterOrEqual(depth.Data[i], 0f);
                Assert.AreEqual(map.Heights.Data[i] + depth.Data[i] / CityScale.MetersPerHeightStep, surface.Data[i], 1e-5f);
            }
        }

        [Test]
        public void Tick_FromTheSettledStart_ChangesLittle()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);
            var before = water.Depth();

            for (int tick = 0; tick < 24; tick++) water.Tick();

            var after = water.Depth();
            for (int i = 0; i < after.Data.Length; i++)
                Assert.AreEqual(before.Data[i], after.Data[i], 0.01f, $"at vertex {i}");
        }

        [Test]
        public void Constructor_RejectsNoMap()
        {
            Assert.Throws<ArgumentNullException>(() => new CityWater(null));
        }

        // The index of a course vertex in the middle third of the course whose column the course crosses only there.
        private static int SingleCrossing(CityMapState map)
        {
            var course = map.RiverCourse;
            return Enumerable.Range(course.Count / 3, course.Count / 3).First(i => course.Count(v => v.x == course[i].x) == 1);
        }

        // A dam across the whole map along the column of SingleCrossing, one vertex thick, its crest two steps above
        // the river's highest bed.
        private static GroundEdit DamAcrossTheRiver(CityMapState map)
        {
            var course = map.RiverCourse;
            int crest = course.Max(v => map.Heights[v.x, v.y]) + 2;
            return GroundEdit.Raise(Enumerable.Range(0, map.Heights.VertexSize.Y).Select(y => (course[SingleCrossing(map)].x, y)), crest);
        }

        // A gate through DamAcrossTheRiver where it crosses the course: from the course vertex just above the dam to
        // the one just below it, its sill at the upper one's bed.
        private static Gate GateThroughTheDam(CityMapState map, float rate)
        {
            var course = map.RiverCourse;
            int k = SingleCrossing(map);
            var inlet = course[k - 1];
            return new Gate(inlet, course[k + 1], map.Heights[inlet.x, inlet.y], rate);
        }

        private static double AllTheWater(CityWater water) => water.Surface.StoredVolume + water.Surface.ReleasedVolume;

        [Test]
        public void Recompute_WithNothingChanged_LeavesTheWaterAsItWas()
        {
            var water = new CityWater(MapWithRiver(20f));
            for (int tick = 0; tick < 5; tick++) water.Tick();
            var depth = water.Depth();
            var volumes = water.Surface.Bodies.All.Select(b => water.Surface.VolumeOf(b)).ToArray();

            water.Recompute();

            CollectionAssert.AreEqual(volumes, water.Surface.Bodies.All.Select(b => water.Surface.VolumeOf(b)).ToArray(), new VolumeComparer());
            var after = water.Depth();
            for (int i = 0; i < depth.Data.Length; i++) Assert.AreEqual(depth.Data[i], after.Data[i], 1e-4f, $"at vertex {i}");
            Assert.AreEqual(0.0, water.Surface.ReleasedVolume, 1e-6);
        }

        [Test]
        public void Recompute_ADamAcrossTheRiver_HoldsItBack_UntilItsReservoirSpillsOverTheCrest()
        {
            // A small river, so that filling its reservoir on this small map takes many hours.
            var map = MapWithRiver(1f);
            var water = new CityWater(map);
            var dam = DamAcrossTheRiver(map);
            double before = AllTheWater(water);

            water.Edits.Add(dam);
            water.Recompute();

            Assert.AreEqual(before, AllTheWater(water), before * 1e-9, "the recompute made or lost water");
            var upstream = map.RiverCourse[0];
            var reservoir = water.Surface.Bodies.At(upstream.x, upstream.y);
            Assert.IsNotNull(reservoir, "no reservoir reaches back to where the river enters");
            Assert.AreEqual(dam.Height, reservoir.SpillLevel);

            water.Tick();
            Assert.Less(water.Surface.OutflowLastTick, 0.2f, "the river still runs off the map while its reservoir fills");
            int hours = 1;
            for (; hours < 24 * 30 && water.Surface.SpillOf(reservoir) <= 0; hours++) water.Tick();
            Assert.Less(hours, 24 * 30, "the reservoir never filled");
            Assert.AreEqual(dam.Height * CityScale.MetersPerHeightStep, water.Surface.LevelOf(reservoir), 1e-4f);
            for (int tick = 0; tick < 24; tick++) water.Tick();
            Assert.AreEqual(1f, water.Surface.OutflowLastTick, 0.2f, "once full, the river runs on over the dam");
        }

        [Test]
        public void Recompute_RemovingTheDam_ReleasesItsReservoir_AndBringsBackTheWaterAsItWas()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);
            int bodies = water.Surface.Bodies.All.Count;
            var dam = DamAcrossTheRiver(map);
            water.Edits.Add(dam);
            water.Recompute();
            for (int tick = 0; tick < 24 * 30; tick++) water.Tick();
            double before = AllTheWater(water);

            water.Edits.Remove(dam);
            water.Recompute();

            Assert.AreEqual(before, AllTheWater(water), before * 1e-9, "the recompute made or lost water");
            Assert.AreEqual(bodies, water.Surface.Bodies.All.Count);
            CollectionAssert.AreEqual(map.Heights.Data, water.Ground.Data);
            water.Tick();
            Assert.Greater(water.Surface.OutflowLastTick, 25f, "the reservoir runs off as one pulse");
            water.Tick();
            Assert.AreEqual(20f, water.Surface.OutflowLastTick, 0.5f);
        }

        [Test]
        public void Tick_AGateThroughTheDam_LetsItsRateDownTheRiverWhileTheReservoirFills()
        {
            var map = MapWithRiver(1f);
            var water = new CityWater(map);
            water.Edits.Add(DamAcrossTheRiver(map));
            var gate = GateThroughTheDam(map, 0.5f);
            water.Gates.Add(gate);
            water.Recompute();
            var reservoir = water.Surface.Bodies.At(gate.Inlet.x, gate.Inlet.y);
            Assert.IsNotNull(reservoir);

            // The gate's water flows on from below the dam a tick after it passes; the land below the dam adds a little.
            water.Tick();
            water.Tick();
            Assert.AreEqual(0.5f, water.Surface.GateFlowOf(gate), 1e-4f);
            Assert.AreEqual(0.5f, water.Surface.OutflowLastTick, 0.2f, "the gate's water does not run on down the river");
            Assert.AreEqual(0f, water.Surface.SpillOf(reservoir));

            int hours = 2;
            for (; hours < 24 * 60 && water.Surface.SpillOf(reservoir) <= 0; hours++) water.Tick();
            Assert.Less(hours, 24 * 60, "the reservoir never filled");
            for (int tick = 0; tick < 24; tick++) water.Tick();
            Assert.AreEqual(0.5f, water.Surface.GateFlowOf(gate), 1e-4f);
            Assert.AreEqual(1f, water.Surface.OutflowLastTick, 0.2f, "once full, the whole river runs on");
        }

        [Test]
        public void Recompute_KeepsTheGates_WhichActOnTheNewWater()
        {
            var map = MapWithRiver(1f);
            var water = new CityWater(map);
            water.Edits.Add(DamAcrossTheRiver(map));
            var gate = GateThroughTheDam(map, 0.5f);
            water.Gates.Add(gate);
            water.Recompute();
            for (int tick = 0; tick < 3; tick++) water.Tick();

            water.Recompute();
            water.Tick();

            Assert.AreEqual(0.5f, water.Surface.GateFlowOf(gate), 1e-4f);
        }

        // Volumes equal to within a millionth, since the recompute shares each body's water out among its vertices.
        private sealed class VolumeComparer : System.Collections.IComparer
        {
            public int Compare(object a, object b)
            {
                double x = (double)a, y = (double)b;
                return Math.Abs(x - y) <= 1e-6 * Math.Max(1.0, Math.Abs(x)) ? 0 : x.CompareTo(y);
            }
        }
    }
}
