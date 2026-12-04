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

            for (int tick = 0; tick < 4; tick++) water.Tick();

            var after = water.Depth();
            for (int i = 0; i < after.Data.Length; i++)
                Assert.AreEqual(before.Data[i], after.Data[i], 0.01f, $"at vertex {i}");
        }

        [Test]
        public void New_NotSettled_StartsWithEveryLakeEmpty_ButTheRiverFlowingWhereItEnters()
        {
            var map = MapWithRiver(20f);

            var water = new CityWater(map, settled: false);

            Assert.IsNotEmpty(water.Surface.Bodies.All);
            foreach (var body in water.Surface.Bodies.All) Assert.AreEqual(0.0, water.Surface.VolumeOf(body), $"body {body.Id}");
            var entry = map.RiverCourse[0];
            Assert.GreaterOrEqual(water.Surface.Discharge[entry.x, entry.y], 20f);
        }

        [Test]
        public void Tick_FromEmpty_NeverMakesWater()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map, settled: false);
            double sources = 0;
            foreach (float q in map.LocalDischarge.Data) sources += q;

            for (int tick = 0; tick < 8; tick++)
            {
                double before = AllTheWater(water);
                water.Tick();
                // What the lakes gained and what left the map, against what the sources gave; evaporation only takes.
                double gained = AllTheWater(water) - before + water.Surface.OutflowLastTick * (double)SurfaceWater.TickSeconds;
                Assert.LessOrEqual(gained, sources * SurfaceWater.TickSeconds * (1 + 1e-6), $"tick {tick}");
            }
            Assert.Greater(water.Surface.StoredVolume, 0.0, "no lake took in any water");
        }

        [Test]
        public void Tick_FromEmpty_ReachesTheSettledWater()
        {
            var map = MapWithRiver(20f);
            var settled = new CityWater(map);
            var water = new CityWater(map, settled: false);

            // Fifty years: on this small map, every lake reaches its balance level well within that.
            for (int tick = 0; tick < 200; tick++) water.Tick();

            foreach (var body in water.Surface.Bodies.All)
                Assert.AreEqual(settled.Surface.LevelOf(settled.Surface.Bodies.All[body.Id]), water.Surface.LevelOf(body), 0.05f, $"body {body.Id}");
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
        private static Gate GateThroughTheDam(CityMapState map, float maxDischarge)
        {
            var course = map.RiverCourse;
            int k = SingleCrossing(map);
            var inlet = course[k - 1];
            return new Gate(inlet, course[k + 1], map.Heights[inlet.x, inlet.y], maxDischarge);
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
        public void Recompute_ADamAcrossTheRiver_ChangesTheGroundAtOnce_AndTheWaterNotAtAll_UntilTheNextTick()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);
            var dam = DamAcrossTheRiver(map);
            var depth = water.Depth().Copy();
            var discharge = water.Discharge().Copy();
            var surface = water.SurfaceHeight();
            var volumes = water.Surface.Bodies.All.Select(b => water.Surface.VolumeOf(b)).ToArray();

            water.Edits.Add(dam);
            water.Recompute();

            foreach (var (x, y) in dam.Vertices) Assert.AreEqual(Math.Max(map.Heights[x, y], dam.Height), water.Ground[x, y]);
            CollectionAssert.AreEqual(map.Heights.Data, water.WaterGround.Data, "the water moved onto the new ground before time passed");
            CollectionAssert.AreEqual(depth.Data, water.Depth().Data);
            CollectionAssert.AreEqual(discharge.Data, water.Discharge().Data);
            CollectionAssert.AreEqual(surface.Data, water.SurfaceHeight().Data);
            CollectionAssert.AreEqual(volumes, water.Surface.Bodies.All.Select(b => water.Surface.VolumeOf(b)).ToArray());
            Assert.AreEqual(0.0, water.Surface.ReleasedVolume);
        }

        [Test]
        public void Tick_AfterADamAcrossTheRiver_MovesTheWaterOntoTheNewGround_AndFillsItsReservoirWithinTheSeason()
        {
            // A small river, whose reservoir fills within the first season.
            var map = MapWithRiver(1f);
            var water = new CityWater(map);
            var dam = DamAcrossTheRiver(map);
            double before = AllTheWater(water);
            water.Edits.Add(dam);
            water.Recompute();

            water.Tick();

            CollectionAssert.AreEqual(water.Ground.Data, water.WaterGround.Data);
            var upstream = map.RiverCourse[0];
            var reservoir = water.Surface.Bodies.At(upstream.x, upstream.y);
            Assert.IsNotNull(reservoir, "no reservoir reaches back to where the river enters");
            Assert.AreEqual(dam.Height, reservoir.SpillLevel);
            Assert.AreEqual(dam.Height * CityScale.MetersPerHeightStep, water.Surface.LevelOf(reservoir), 1e-4f, "the reservoir did not fill");
            Assert.Greater(water.Surface.SpillOf(reservoir), 0f);
            float filling = water.Surface.OutflowLastTick;
            double held = (AllTheWater(water) - before) / SurfaceWater.TickSeconds;
            Assert.Greater(held, 0.0);
            water.Tick();
            float full = water.Surface.OutflowLastTick;
            Assert.AreEqual(1f, full, 0.2f, "once full, the river runs on over the dam");
            // The lake covers the same ground in both seasons, so the only difference is what filled it.
            Assert.AreEqual(full - held, filling, 1e-4, "the first season's outflow less what the reservoir held back");
        }

        [Test]
        public void Recompute_TakingTheDamDownBeforeTheNextTick_LeavesNoTrace()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map, false);
            var untouched = new CityWater(map, false);
            for (int tick = 0; tick < 3; tick++)
            {
                water.Tick();
                untouched.Tick();
            }
            var edit = DamAcrossTheRiver(map);
            var dam = water.AddDam(edit.Vertices[0], edit.Vertices[edit.Vertices.Count - 1], edit.Height);

            water.RemoveDam(dam);
            water.Tick();
            untouched.Tick();

            CollectionAssert.AreEqual(untouched.Depth().Data, water.Depth().Data);
            CollectionAssert.AreEqual(untouched.Discharge().Data, water.Discharge().Data);
            Assert.AreEqual(AllTheWater(untouched), AllTheWater(water), AllTheWater(untouched) * 1e-9);
            Assert.AreEqual(0.0, water.Surface.ReleasedVolume);
        }

        [Test]
        public void Tick_AfterTheDamIsTakenDown_ReleasesItsReservoirWithinTheSeason_AndBringsBackTheRiver()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);
            int bodies = water.Surface.Bodies.All.Count;
            var dam = DamAcrossTheRiver(map);
            water.Edits.Add(dam);
            water.Recompute();
            for (int tick = 0; tick < 4; tick++) water.Tick();
            var upstream = map.RiverCourse[0];
            double held = water.Surface.VolumeOf(water.Surface.Bodies.At(upstream.x, upstream.y));
            double before = AllTheWater(water);

            water.Edits.Remove(dam);
            water.Recompute();

            Assert.AreEqual(before, AllTheWater(water), before * 1e-9, "the recompute made or lost water");
            CollectionAssert.AreEqual(map.Heights.Data, water.Ground.Data);
            water.Tick();
            Assert.AreEqual(bodies, water.Surface.Bodies.All.Count);
            Assert.AreEqual(0.0, water.Surface.ReleasedVolume);
            Assert.Less(AllTheWater(water), before - 0.9 * held, "the reservoir's water did not run off within the season");
            Assert.AreEqual(20f, water.Surface.OutflowLastTick, 0.5f);
            water.Tick();
            Assert.AreEqual(20f, water.Surface.OutflowLastTick, 0.5f);
        }

        [Test]
        public void Tick_AGateThroughTheDam_LetsItsMaxDischargeDownTheRiverWithinTheSeason()
        {
            var map = MapWithRiver(1f);
            var water = new CityWater(map);
            water.Edits.Add(DamAcrossTheRiver(map));
            var gate = GateThroughTheDam(map, 0.5f);
            water.Transfers.Add(gate);
            double before = AllTheWater(water);
            water.Recompute();

            water.Tick();
            var reservoir = water.Surface.Bodies.At(gate.Inlet.x, gate.Inlet.y);
            Assert.IsNotNull(reservoir);
            Assert.AreEqual(0.5f, water.Surface.DischargeOf(gate), 1e-4f);
            float first = water.Surface.OutflowLastTick;
            double held = (AllTheWater(water) - before) / SurfaceWater.TickSeconds;
            water.Tick();
            Assert.AreEqual(0.5f, water.Surface.DischargeOf(gate), 1e-4f);
            Assert.Greater(water.Surface.SpillOf(reservoir), 0f, "the reservoir never filled");
            Assert.AreEqual(1f, water.Surface.OutflowLastTick, 0.2f, "once full, the whole river runs on");
            // The gate's water leaves the map in the season it passes, so the first season loses only what filled the
            // reservoir.
            Assert.AreEqual(water.Surface.OutflowLastTick - held, first, 1e-4);
        }

        [Test]
        public void Recompute_KeepsTheGates_WhichActOnTheNewWater()
        {
            var map = MapWithRiver(1f);
            var water = new CityWater(map);
            water.Edits.Add(DamAcrossTheRiver(map));
            var gate = GateThroughTheDam(map, 0.5f);
            water.Transfers.Add(gate);
            water.Recompute();
            for (int tick = 0; tick < 3; tick++) water.Tick();

            water.Recompute();
            water.Tick();

            Assert.AreEqual(0.5f, water.Surface.DischargeOf(gate), 1e-4f);
        }

        [Test]
        public void Ground_BeforeAnyEdit_IsTheMapsHeights_AndFilledTheMapsFilledHeights()
        {
            var map = MapWithRiver(20f);

            var water = new CityWater(map);

            CollectionAssert.AreEqual(map.Heights.Data, water.Ground.Data);
            CollectionAssert.AreEqual(map.FilledHeights.Data, water.Filled.Data);
            Assert.AreEqual(map.MaxHeight, water.MaxHeight);
        }

        [Test]
        public void AddDam_AcrossTheRiver_ShowsInTheGround_AndFloodsTheGroundBehindIt()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);
            var dam = DamAcrossTheRiver(map);

            water.AddDam(dam.Vertices[0], dam.Vertices[dam.Vertices.Count - 1], dam.Height);

            foreach (var (x, y) in dam.Vertices) Assert.AreEqual(Math.Max(map.Heights[x, y], dam.Height), water.Ground[x, y]);
            Assert.GreaterOrEqual(water.MaxHeight, dam.Height);
            Assert.AreEqual(water.Ground.Data.Max(), water.MaxHeight);
            var upstream = map.RiverCourse[0];
            Assert.Greater(water.Filled[upstream.x, upstream.y], water.Ground[upstream.x, upstream.y], "no reservoir behind the dam");
            for (int i = 0; i < water.Ground.Data.Length; i++) Assert.GreaterOrEqual(water.Filled.Data[i], water.Ground.Data[i]);
        }

        [Test]
        public void AddDam_RaisesRecomputedOnce_AndRemoveDamOnceMore()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);
            var dam = DamAcrossTheRiver(map);
            int raised = 0;
            water.Recomputed += () => raised++;

            var built = water.AddDam(dam.Vertices[0], dam.Vertices[dam.Vertices.Count - 1], dam.Height);
            Assert.AreEqual(1, raised);
            CollectionAssert.AreEqual(new[] { built }, water.Dams);
            Assert.IsTrue(water.RemoveDam(built));
            Assert.AreEqual(2, raised);
            Assert.AreEqual(0, water.Dams.Count);
            Assert.IsFalse(water.RemoveDam(built));
            Assert.AreEqual(2, raised, "removing a dam that is not standing recomputed anyway");
        }

        [Test]
        public void AddDam_ThatCannotBeBuilt_ThrowsAndChangesNothing()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);

            Assert.Throws<ArgumentException>(() => water.AddDam((map.Size.X + 5, 0), (0, 0), 3));

            CollectionAssert.AreEqual(map.Heights.Data, water.Ground.Data);
            Assert.AreEqual(0, water.Edits.All.Count);
            Assert.AreEqual(0, water.Dams.Count);
        }

        [Test]
        public void PreviewDam_ShowsWhereBuildingItRaisesTheFilledGround_AtThatLevel()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);
            var edit = DamAcrossTheRiver(map);
            var start = edit.Vertices[0];
            var end = edit.Vertices[edit.Vertices.Count - 1];
            var before = water.Filled.Copy();

            var flood = water.PreviewDam(start, end, edit.Height);
            water.AddDam(start, end, edit.Height);

            Assert.IsTrue(flood.FloodsAnything);
            CollectionAssert.AreEqual(water.Ground.Data, flood.Ground.Data);
            var upstream = map.RiverCourse[0];
            Assert.Greater(flood.Depth[upstream.x, upstream.y], 0f, "the preview does not reach back to where the river enters");
            for (int i = 0; i < flood.Depth.Data.Length; i++)
            {
                bool raised = water.Filled.Data[i] > before.Data[i] && water.Filled.Data[i] > water.Ground.Data[i];
                int level = raised ? water.Filled.Data[i] : water.Ground.Data[i];
                Assert.AreEqual(level, flood.SurfaceHeight.Data[i], $"surface at vertex {i}");
                Assert.AreEqual((level - water.Ground.Data[i]) * CityScale.MetersPerHeightStep, flood.Depth.Data[i], $"depth at vertex {i}");
            }
        }

        [Test]
        public void PreviewDam_ChangesNothing()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);
            var edit = DamAcrossTheRiver(map);
            var depth = water.Depth().Copy();
            int recomputed = 0;
            water.Recomputed += () => recomputed++;

            water.PreviewDam(edit.Vertices[0], edit.Vertices[edit.Vertices.Count - 1], edit.Height);

            Assert.AreEqual(0, recomputed);
            Assert.AreEqual(0, water.Dams.Count);
            Assert.AreEqual(0, water.Edits.All.Count);
            CollectionAssert.AreEqual(map.Heights.Data, water.Ground.Data);
            CollectionAssert.AreEqual(map.FilledHeights.Data, water.Filled.Data);
            CollectionAssert.AreEqual(depth.Data, water.Depth().Data);
        }

        [Test]
        public void PreviewDam_ThatCannotBeBuilt_Throws()
        {
            var water = new CityWater(MapWithRiver(20f));

            Assert.Throws<ArgumentException>(() => water.PreviewDam((0, 0), (0, 0), 3));
        }

        [Test]
        public void Remove_TheDam_BringsBackTheGroundAndTheFilledGroundExactly()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);
            var dam = DamAcrossTheRiver(map);

            water.RemoveDam(water.AddDam(dam.Vertices[0], dam.Vertices[dam.Vertices.Count - 1], dam.Height));

            CollectionAssert.AreEqual(map.Heights.Data, water.Ground.Data);
            CollectionAssert.AreEqual(map.FilledHeights.Data, water.Filled.Data);
        }

        [Test]
        public void Discharge_BelowADamFillingFromEmpty_FallsBelowWhatTheRiverCarried_InTheSeasonItFills()
        {
            var map = MapWithRiver(1f);
            var water = new CityWater(map);
            var dam = DamAcrossTheRiver(map);
            var exit = map.RiverCourse[map.RiverCourse.Count - 1];
            float before = water.Discharge()[exit.x, exit.y];

            water.AddDam(dam.Vertices[0], dam.Vertices[dam.Vertices.Count - 1], dam.Height);
            Assert.AreEqual(before, water.Discharge()[exit.x, exit.y], "the river changed before time passed");

            water.Tick();

            Assert.Less(water.Discharge()[exit.x, exit.y], before, "the reservoir let the whole river through while filling");
        }

        [Test]
        public void StreamWidth_FollowsTheDischarge_AndIsZeroWhereNoStreamRuns()
        {
            var water = new CityWater(MapWithRiver(20f));

            var width = water.StreamWidth();
            var discharge = water.Discharge();

            CollectionAssert.AreEqual(StreamChannel.WidthOf(discharge).Data, width.Data);
            Assert.Greater(width.Data.Max(), 0f);
            Assert.AreEqual(0f, width.Data.Min());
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

        // Level ground 4 steps high, falling away to 3 at the east edge, with a brook entering a row from the west and
        // running east: no noise, and no major river.
        private static CityMapState BrookMap(float inflow)
        {
            var heights = new HeightMap(12, 12);
            for (int y = 0; y <= 12; y++)
            for (int x = 0; x <= 12; x++)
                heights[x, y] = 16 - x;
            var local = new FloatMap(heights.Size);
            local[0, 4] = inflow;
            var flow = FlowDirectionGenerator.Generate(heights);
            var zero = new FloatMap(heights.Size);
            return new CityMapState(heights, PitFilling.Filled(heights), FlowAccumulation.Accumulated(flow, local), local, flow,
                new (int x, int y)[0], zero, zero, zero, zero, zero);
        }

        // From the brook northward across the slope, level.
        private static (int x, int y)[] Northward => new[] { (3, 4), (3, 5), (3, 6), (3, 7) };

        [Test]
        public void AddCanal_ChangesTheGroundAtOnce_AndTheWaterNotAtAll_UntilTheNextTick()
        {
            var water = new CityWater(BrookMap(1f));
            water.Tick();
            var depth = water.Depth().Copy();
            var discharge = water.Discharge().Copy();

            water.AddCanal(Northward, 0.5f, new[] { (1, 1) });

            Assert.AreEqual(12, water.Ground[3, 5], "the bed is not cut");
            CollectionAssert.AreEqual(depth.Data, water.Depth().Data);
            CollectionAssert.AreEqual(discharge.Data, water.Discharge().Data);
            Assert.AreEqual(13, water.WaterGround[3, 5]);

            water.Tick();

            CollectionAssert.AreEqual(water.Ground.Data, water.WaterGround.Data);
            Assert.AreEqual(0.5f, water.Discharge()[3, 5], 1e-5f);
            Assert.Greater(water.Depth()[3, 5], 0f);
            Assert.AreEqual(0.5f, water.Discharge()[8, 4], 1e-5f, "the brook keeps the rest");
            Assert.AreEqual(0.5f, water.Discharge()[8, 7], 1e-5f, "the canal's water runs on from its end");
        }

        [Test]
        public void AddCanal_TakingAllOfAStream_LeavesItDryBelowTheIntake()
        {
            var water = new CityWater(BrookMap(1f));
            water.AddCanal(Northward, 5f);

            water.Tick();

            Assert.AreEqual(0f, water.Discharge()[4, 4]);
            Assert.AreEqual(0f, water.Depth()[4, 4]);
            Assert.AreEqual(1f, water.Discharge()[8, 7], 1e-5f);
        }

        [Test]
        public void RemoveCanal_BeforeTheNextTick_LeavesNoTrace()
        {
            var map = BrookMap(1f);
            var water = new CityWater(map);
            var untouched = new CityWater(map);

            Assert.IsTrue(water.RemoveCanal(water.AddCanal(Northward, 0.5f)));
            water.Tick();
            untouched.Tick();

            CollectionAssert.AreEqual(map.Heights.Data, water.Ground.Data);
            CollectionAssert.AreEqual(untouched.Depth().Data, water.Depth().Data);
            CollectionAssert.AreEqual(untouched.Discharge().Data, water.Discharge().Data);
            Assert.AreEqual(0, water.Canals.Count);
        }

        [Test]
        public void AddCanal_ThatCannotBeBuilt_ThrowsAndChangesNothing()
        {
            var map = BrookMap(1f);
            var water = new CityWater(map);

            Assert.Throws<ArgumentException>(() => water.AddCanal(new[] { (3, 4), (4, 4) }, 1f));

            Assert.AreEqual(0, water.Canals.Count);
            Assert.AreEqual(0, water.Transfers.All.Count);
            CollectionAssert.AreEqual(map.Heights.Data, water.Ground.Data);
        }

        [Test]
        public void CheckDam_AcrossACanal_IsRefused()
        {
            var water = new CityWater(BrookMap(1f));
            water.AddCanal(Northward, 0.5f);

            Assert.AreEqual(DamProblem.CrossesCanal, water.CheckDam((1, 6), (6, 6), 15));
            Assert.AreEqual(DamProblem.None, water.CheckDam((1, 9), (6, 9), 15));
        }

        [Test]
        public void Tick_ADamBuiltElsewhere_KeepsTheCanalCarrying()
        {
            var water = new CityWater(BrookMap(1f));
            water.AddCanal(Northward, 0.5f);
            water.Tick();
            water.AddDam((8, 9), (8, 11), 10);

            water.Tick();

            Assert.AreEqual(0.5f, water.Discharge()[3, 6], 1e-5f);
        }
    }
}
