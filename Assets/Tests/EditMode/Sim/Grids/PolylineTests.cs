using System;
using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.Grids;

namespace Polis.Sim.Tests.Grids
{
    public class PolylineTests
    {
        // East 4, then north 3: 7 long.
        private static readonly List<(float x, float y)> Corner = new List<(float x, float y)> { (0f, 0f), (4f, 0f), (4f, 3f) };

        [Test]
        public void Distance_IsTheStraightLineDistance()
        {
            Assert.AreEqual(5f, Polyline.Distance((1f, 1f), (4f, 5f)), 1e-6f);
            Assert.AreEqual(0f, Polyline.Distance((2f, 3f), (2f, 3f)));
        }

        [Test]
        public void DistancesAlong_AddsUpTheSegments()
        {
            CollectionAssert.AreEqual(new[] { 0f, 4f, 7f }, Polyline.DistancesAlong(Corner));
        }

        [Test]
        public void NearestOnLine_FindsTheSegmentAndHowFarAlongIt()
        {
            var (distance, segment, t) = Polyline.NearestOnLine(Corner, 6f, 1.5f);

            Assert.AreEqual(2f, distance, 1e-6f);
            Assert.AreEqual(1, segment);
            Assert.AreEqual(0.5f, t, 1e-6f);
        }

        [Test]
        public void NearestOnLine_BeyondTheEndIsTheEndPoint()
        {
            var (distance, segment, t) = Polyline.NearestOnLine(Corner, -3f, -4f);

            Assert.AreEqual(5f, distance, 1e-6f);
            Assert.AreEqual(0, segment);
            Assert.AreEqual(0f, t);
        }

        [Test]
        public void DistanceToLine_IsZeroOnTheLine_AndThePerpendicularDistanceBeside_It()
        {
            Assert.AreEqual(0f, Polyline.DistanceToLine(Corner, 2f, 0f), 1e-6f);
            Assert.AreEqual(0f, Polyline.DistanceToLine(Corner, 4f, 2f), 1e-6f);
            Assert.AreEqual(1.5f, Polyline.DistanceToLine(Corner, 2f, -1.5f), 1e-6f);
        }

        [Test]
        public void DistanceToLine_OfASinglePointIsTheDistanceToIt()
        {
            var point = new List<(float x, float y)> { (1f, 1f) };

            Assert.AreEqual(5f, Polyline.DistanceToLine(point, 4f, 5f), 1e-6f);
        }

        [Test]
        public void Interpolated_BlendsBetweenTheValuesAtEitherEnd()
        {
            var values = new[] { 0f, 10f, 30f };

            Assert.AreEqual(5f, Polyline.Interpolated(values, 0, 0.5f), 1e-6f);
            Assert.AreEqual(25f, Polyline.Interpolated(values, 1, 0.75f), 1e-6f);
            Assert.AreEqual(30f, Polyline.Interpolated(values, 2, 0.5f), "the last point has no segment after it");
        }

        [Test]
        public void Resampled_SpacesPointsEvenlyAlongTheLine_KeepingBothEnds()
        {
            var points = Polyline.Resampled(Corner, 0.5f);

            Assert.AreEqual(Corner[0], points[0]);
            Assert.AreEqual(Corner[2], points[points.Count - 1]);
            Assert.AreEqual(15, points.Count);
            foreach (var (x, y) in points) Assert.AreEqual(0f, Polyline.DistanceToLine(Corner, x, y), 1e-5f, $"({x}, {y}) is off the line");
            var along = Polyline.DistancesAlong(points);
            for (int i = 1; i < along.Length; i++) Assert.AreEqual(0.5f * i, along[i], 1e-4f, $"point {i}");
        }

        [Test]
        public void Resampled_KeepsALastPointThatFallsShortOfAFullSpacing()
        {
            var line = new List<(float x, float y)> { (0f, 0f), (1.2f, 0f) };

            var points = Polyline.Resampled(line, 0.5f);

            CollectionAssert.AreEqual(new List<(float x, float y)> { (0f, 0f), (0.5f, 0f), (1f, 0f), (1.2f, 0f) }, points);
        }

        [Test]
        public void Resampled_RejectsASpacingOfZero()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Polyline.Resampled(Corner, 0f));
        }

        [Test]
        public void Smoothed_KeepsAStraightLineOnItself_InOrder()
        {
            var line = new List<(float x, float y)>();
            for (int i = 0; i <= 10; i++) line.Add((i, 2f));

            var smoothed = Polyline.Smoothed(line, 3, 2, 1);

            for (int i = 0; i <= 10; i++)
            {
                Assert.AreEqual(2f, smoothed[i].y, 1e-5f, $"point {i}");
                if (i > 0) Assert.Greater(smoothed[i].x, smoothed[i - 1].x, $"point {i}");
            }
        }

        [Test]
        public void Smoothed_FlattensAZigzag_AndHoldsItsEnds()
        {
            var line = new List<(float x, float y)>();
            for (int i = 0; i <= 20; i++) line.Add((i, i % 2 == 0 ? 0f : 1f));

            var smoothed = Polyline.Smoothed(line, 3, 2, 2);

            for (int i = 0; i < 2; i++)
            {
                Assert.AreEqual(line[i], smoothed[i], $"held point {i}");
                Assert.AreEqual(line[20 - i], smoothed[20 - i], $"held point {20 - i}");
            }
            for (int i = 4; i <= 16; i++) Assert.AreEqual(0.5f, smoothed[i].y, 0.1f, $"point {i}");
        }

        [Test]
        public void Smoothed_RejectsHoldingNoPoints()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Polyline.Smoothed(Corner, 1, 1, 0));
        }
    }
}
