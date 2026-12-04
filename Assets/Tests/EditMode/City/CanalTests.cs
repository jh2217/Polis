using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;
using Polis.Sim.Water;

namespace Polis.Sim.City.Tests
{
    public class CanalTests
    {
        private static readonly (int x, int y)[] NoRiver = new (int x, int y)[0];

        // Ground 10 steps high everywhere but the given heights along row y = 1, from x = 0: next to the south edge, so water at a canal's end leaves there rather than running back.
        private static HeightMap Ground(params int[] row)
        {
            var ground = new HeightMap(12, 12);
            for (int i = 0; i < ground.Data.Length; i++) ground.Data[i] = 10;
            for (int x = 0; x < row.Length; x++) ground[x, 1] = row[x];
            return ground;
        }

        // The path along row y = 1 from x = 0.
        private static (int x, int y)[] Row(int length) => Enumerable.Range(0, length).Select(x => (x, 1)).ToArray();

        // The check on ground with no drainage worth the name: no stream anywhere unless `streams` gives one, and the
        // ground's own lakes.
        private static CanalProblem Check(HeightMap ground, IReadOnlyList<(int x, int y)> path,
            IReadOnlyList<(int point, int steps)> drops = null, IReadOnlyList<(int x, int y)> river = null,
            IReadOnlyList<Dam> dams = null, IReadOnlyList<Canal> canals = null, FloatMap streams = null, WaterTransfers transfers = null)
        {
            var filled = PitFilling.Filled(ground);
            var flow = FlowDirectionGenerator.Generate(filled);
            var none = new FloatMap(ground.Size);
            var network = new SurfaceWater(ground, filled, flow, none, none, none, CityScale.Grid, transfers);
            return Canal.Check(ground, path, drops, network, flow, streams ?? none, river ?? NoRiver,
                dams ?? new Dam[0], canals ?? new Canal[0]);
        }

        [Test]
        public void BedsFor_HoldsTheIntakesLevel_OverDipsAndThroughRises()
        {
            var ground = Ground(5, 4, 7, 3, 5, 8);

            CollectionAssert.AreEqual(new[] { 5, 5, 5, 5, 5, 5 }, Canal.BedsFor(ground, Row(6)));
        }

        [Test]
        public void BedsFor_StepsDownWhereARaisedBedWouldStandTooHigh_AndNeverClimbsBack()
        {
            var ground = Ground(8, 5, 2, 9);

            CollectionAssert.AreEqual(new[] { 8, 8, 2 + Canal.MaxRaise, 2 + Canal.MaxRaise }, Canal.BedsFor(ground, Row(4)));
        }

        [Test]
        public void BedsFor_DropsWhereAsked_AndHoldsTheLowerLevelOn()
        {
            var ground = Ground(8, 8, 8, 8, 8);

            var beds = Canal.BedsFor(ground, Row(5), new[] { (1, 1), (3, 2) });

            CollectionAssert.AreEqual(new[] { 8, 7, 7, 5, 5 }, beds);
        }

        // Ground along the row for a canal over four points, rising to `rise` at the third, then falling away to the east edge
        // so that water at its end leaves that way.
        private static HeightMap Rise(int rise) => Ground(5, 5, rise, 5, 4, 4, 4, 4, 4, 4, 4, 4, 4);

        [Test]
        public void Check_ACutOfMaxCutIsFine_AndOneStepDeeperIsRefused()
        {
            Assert.AreEqual(CanalProblem.None, Check(Rise(5 + Canal.MaxCut), Row(4)));
            Assert.AreEqual(CanalProblem.CutTooDeep, Check(Rise(6 + Canal.MaxCut), Row(4)));
        }

        [Test]
        public void Check_ADropThatMakesALaterCutTooDeep_IsRefused()
        {
            var ground = Ground(5, 5, 5 + Canal.MaxCut, 5);

            Assert.AreEqual(CanalProblem.CutTooDeep, Check(ground, Row(4), new[] { (1, 1) }));
        }

        [Test]
        public void Check_APathOffTheMap_TooShort_OrNotAlongTileSides_IsRefused()
        {
            var ground = Ground();

            Assert.AreEqual(CanalProblem.OutsideMap, Check(ground, new[] { (0, 1), (-1, 1) }));
            Assert.AreEqual(CanalProblem.TooShort, Check(ground, new[] { (0, 1) }));
            Assert.AreEqual(CanalProblem.NotConnected, Check(ground, new[] { (0, 1), (1, 2) }));
            Assert.AreEqual(CanalProblem.NotConnected, Check(ground, new[] { (0, 1), (2, 1) }));
            Assert.AreEqual(CanalProblem.NotConnected, Check(ground, new[] { (0, 1), (1, 1), (0, 1) }));
        }

        [TestCase(0, 1)]
        [TestCase(4, 1)]
        [TestCase(1, 0)]
        [TestCase(1, -1)]
        public void Check_ADropAtTheIntake_OffThePath_OrNotDownward_IsRefused(int point, int steps)
        {
            Assert.AreEqual(CanalProblem.BadDrop, Check(Ground(), Row(4), new[] { (point, steps) }));
        }

        [Test]
        public void Check_APathMeetingADamOrACanal_IsRefused()
        {
            var ground = Ground();
            var dam = new Dam((2, 0), (2, 3), 12);
            var canal = new Canal(new[] { (2, 0), (2, 1), (2, 2) }, null, new[] { 10, 10, 10 }, 1f);

            Assert.AreEqual(CanalProblem.CrossesDam, Check(ground, Row(5), dams: new[] { dam }));
            Assert.AreEqual(CanalProblem.CrossesCanal, Check(ground, Row(5), canals: new[] { canal }));
        }

        [Test]
        public void Check_TheMajorRiver_MayBeTheIntakeOrTheEnd_ButNotBeCrossed()
        {
            var ground = Ground();

            Assert.AreEqual(CanalProblem.CrossesMajorRiver, Check(ground, Row(5), river: new[] { (2, 1) }));
            Assert.AreEqual(CanalProblem.None, Check(ground, Row(5), river: new[] { (0, 1) }));
            Assert.AreEqual(CanalProblem.None, Check(ground, Row(5), river: new[] { (4, 1) }));
        }

        [Test]
        public void Check_ALakeAcrossThePath_IsRefused_ButEndingInOneOrPassingOverItIsFine()
        {
            // A hollow at x = 3, overflowing at 10 steps.
            var ground = Ground(10, 10, 10, 8, 10);

            Assert.AreEqual(CanalProblem.PassesThroughLake, Check(ground, Row(5), new[] { (1, 1) }));
            Assert.AreEqual(CanalProblem.None, Check(ground, Row(4), new[] { (1, 1) }), "a canal may end in a lake");
            Assert.AreEqual(CanalProblem.None, Check(ground, Row(5)), "a bed at the lake's overflow level passes over it");
        }

        [Test]
        public void Check_AStepAlongAStream_IsRefused_ButCrossingOneIsFine()
        {
            // Ground falling east along the whole map, so every vertex flows east.
            var ground = new HeightMap(12, 12);
            for (int y = 0; y <= 12; y++)
            for (int x = 0; x <= 12; x++)
                ground[x, y] = 20 - x;
            var streams = new FloatMap(ground.Size);
            streams[2, 4] = StreamChannel.MinDischarge;

            Assert.AreEqual(CanalProblem.FollowsStream, Check(ground, new[] { (2, 4), (3, 4) }, streams: streams));
            Assert.AreEqual(CanalProblem.FollowsStream, Check(ground, new[] { (3, 4), (2, 4) }, streams: streams));
            Assert.AreEqual(CanalProblem.None, Check(ground, new[] { (2, 3), (2, 4), (2, 5) }, streams: streams));
        }

        [Test]
        public void Check_AnEndWhoseWaterRunsBackToTheIntake_IsRefused()
        {
            // Ground falling east, so water at (2, 4) flows on to (5, 4): a canal from there back up to it goes round.
            var ground = new HeightMap(12, 12);
            for (int y = 0; y <= 12; y++)
            for (int x = 0; x <= 12; x++)
                ground[x, y] = 20 - Math.Min(x, 5);
            var path = new[] { (5, 4), (5, 5), (4, 5), (3, 5), (2, 5), (2, 4) };

            Assert.AreEqual(CanalProblem.FlowsBackToIntake, Check(ground, path));
        }

        [Test]
        public void CutInto_LowersOnlyThePathsGroundAboveTheBed()
        {
            var ground = Ground(5, 7, 3);
            var canal = new Canal(Row(3), null, new[] { 5, 5, 5 }, 1f);
            var before = ground.Copy();

            canal.CutInto(ground);

            Assert.AreEqual(5, ground[1, 1]);
            Assert.AreEqual(3, ground[2, 1], "a raised section is not raised ground");
            ground[1, 1] = 7;
            CollectionAssert.AreEqual(before.Data, ground.Data);
        }
    }
}
