using System;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;
using Polis.Sim.Water;

namespace Polis.Sim.Tests.Water
{
    public class ChannelTests
    {
        // Level ground 3 steps high with a one-vertex hollow at each given vertex, and its water bodies.
        private static WaterBodies Hollows(params (int x, int y)[] hollows)
        {
            var ground = GridFixtures.Level(8, 3);
            foreach (var (x, y) in hollows) ground[x, y] = 0;
            return WaterBodies.Find(ground, PitFilling.Filled(ground), GridFixtures.EastwardFlow(ground.Size), new GridScale(10f, 2f));
        }

        // Along column 3 from row 2 to row 5, the bed level at `bed` steps.
        private static Channel Column(int bed) =>
            new Channel(new[] { (3, 2), (3, 3), (3, 4), (3, 5) }, new[] { bed, bed, bed, bed }, 1f);

        [Test]
        public void Constructor_RunsFromTheFirstVertexToTheLast_WithItsSillAtTheFirstBed()
        {
            var channel = new Channel(new[] { (1, 1), (2, 1), (3, 1) }, new[] { 5, 5, 4 }, 2f);

            Assert.AreEqual((1, 1), channel.Inlet);
            Assert.AreEqual((3, 1), channel.Outlet);
            Assert.AreEqual(5, channel.Sill);
            Assert.AreEqual(2f, channel.MaxDischarge);
            CollectionAssert.AreEqual(new[] { (1, 1), (2, 1), (3, 1) }, channel.Vertices);
        }

        [Test]
        public void Constructor_RejectsTooShortARoute_OrBedsOfAnotherLength()
        {
            Assert.Throws<ArgumentException>(() => new Channel(new[] { (1, 1) }, new[] { 5 }, 1f));
            Assert.Throws<ArgumentException>(() => new Channel(new[] { (1, 1), (2, 1) }, new[] { 5 }, 1f));
        }

        [Test]
        public void OutletAmong_WithNoWaterBodyOnTheWay_IsTheEndOfTheRoute()
        {
            Assert.AreEqual((3, 5), Column(3).OutletAmong(Hollows()));
        }

        [Test]
        public void DeliveryIndex_IsTheFirstWaterBodyOverflowingAboveTheBed_AndARaisedBedPassesOver()
        {
            var bodies = Hollows((3, 4));

            Assert.AreEqual(2, Column(2).DeliveryIndex(bodies));
            Assert.AreEqual(3, Column(3).DeliveryIndex(bodies), "a bed at the overflow level passes over");
        }

        [Test]
        public void DeliveryIndex_LeavesTheBodyItsInletLiesIn()
        {
            var bodies = Hollows((3, 2), (3, 3));

            Assert.AreEqual(3, Column(2).DeliveryIndex(bodies));
        }
    }
}
