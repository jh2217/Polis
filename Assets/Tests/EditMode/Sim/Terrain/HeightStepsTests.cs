using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Terrain;

namespace Polis.Sim.Tests.Terrain
{
    public class HeightStepsTests
    {
        private static FloatMap Row(params float[] values)
        {
            var map = new FloatMap(values.Length - 1, 0);
            for (int x = 0; x < values.Length; x++) map[x, 0] = values[x];
            return map;
        }

        [Test]
        public void Of_RoundsEveryVertexToTheNearestStep()
        {
            var heights = HeightSteps.Of(Row(0f, 0.9f, 1.1f, 2.9f, 160f), 0f, new GridScale(10f, 2f));

            CollectionAssert.AreEqual(new[] { 0, 0, 1, 1, 80 }, heights.Data);
        }

        [Test]
        public void Of_CountsInTheGivenScalesSteps()
        {
            var elevation = Row(0f, 10f, 40f);

            var twoMetre = HeightSteps.Of(elevation, 0f, new GridScale(10f, 2f));
            var oneMetre = HeightSteps.Of(elevation, 0f, new GridScale(10f, 1f));

            CollectionAssert.AreEqual(new[] { 0, 5, 20 }, twoMetre.Data);
            CollectionAssert.AreEqual(new[] { 0, 10, 40 }, oneMetre.Data);
        }

        [Test]
        public void Of_KeepsGroundBelowZero()
        {
            var heights = HeightSteps.Of(Row(-3.1f, -0.9f), 0f, new GridScale(10f, 2f));

            CollectionAssert.AreEqual(new[] { -2, 0 }, heights.Data);
        }

        [Test]
        public void Of_KeepsTheMapSize()
        {
            var heights = HeightSteps.Of(new FloatMap(5, 3), 0f, new GridScale(10f, 2f));

            Assert.AreEqual(5, heights.Size.X);
            Assert.AreEqual(3, heights.Size.Y);
        }

        [Test]
        public void Of_CountsStepsUpFromTheSiteElevation()
        {
            var heights = HeightSteps.Of(Row(1500f, 1504f, 1660f), 1500f, new GridScale(10f, 2f));

            CollectionAssert.AreEqual(new[] { 0, 2, 80 }, heights.Data);
        }
    }
}
