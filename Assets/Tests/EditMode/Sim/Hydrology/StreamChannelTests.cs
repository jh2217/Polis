using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class StreamChannelTests
    {
        private static readonly float[] Discharges = { 0.001f, 0.01f, 0.1f, 1f, 10f, 100f, 1000f };

        [Test]
        public void WidthAndDepth_AreZeroBelowAStreamsDischarge_AndPositiveFromIt()
        {
            foreach (float q in new[] { 0f, StreamChannel.MinDischarge * 0.99f })
            {
                Assert.AreEqual(0f, StreamChannel.WidthAt(q), $"width at {q} m3/s");
                Assert.AreEqual(0f, StreamChannel.DepthAt(q), $"depth at {q} m3/s");
            }
            Assert.Greater(StreamChannel.WidthAt(StreamChannel.MinDischarge), 0f);
            Assert.Greater(StreamChannel.DepthAt(StreamChannel.MinDischarge), 0f);
        }

        [Test]
        public void WidthAndDepth_GrowWithDischarge()
        {
            for (int i = 1; i < Discharges.Length; i++)
            {
                Assert.Greater(StreamChannel.WidthAt(Discharges[i]), StreamChannel.WidthAt(Discharges[i - 1]), $"width at {Discharges[i]} m3/s");
                Assert.Greater(StreamChannel.DepthAt(Discharges[i]), StreamChannel.DepthAt(Discharges[i - 1]), $"depth at {Discharges[i]} m3/s");
            }
        }

        // Rough widths of real channels: a brook, a small river, a large river.
        [TestCase(1f, 2f, 10f)]
        [TestCase(10f, 8f, 30f)]
        [TestCase(100f, 30f, 100f)]
        public void WidthAt_MatchesRealRivers(float discharge, float least, float most)
        {
            Assert.That(StreamChannel.WidthAt(discharge), Is.InRange(least, most));
        }

        // Rough depths of real streams: a brook a few centimetres deep, a small river some tens of centimetres, a
        // 20 m3/s river around a metre, a large one several metres.
        [TestCase(0.001f, 0.005f, 0.05f)]
        [TestCase(1f, 0.15f, 0.6f)]
        [TestCase(20f, 0.6f, 1.6f)]
        [TestCase(1000f, 2.5f, 8f)]
        public void DepthAt_MatchesRealRivers(float discharge, float least, float most)
        {
            Assert.That(StreamChannel.DepthAt(discharge), Is.InRange(least, most));
        }

        [Test]
        public void WidthAndDepth_LeaveTheSpeedOfRealRivers()
        {
            // Discharge is width times depth times speed: the speed the two curves leave must be that of a real
            // stream, from a slow brook to a large river.
            foreach (float q in Discharges)
            {
                float speed = q / (StreamChannel.WidthAt(q) * StreamChannel.DepthAt(q));
                Assert.That(speed, Is.InRange(0.2f, 2f), $"at {q} m3/s");
            }
        }

        [Test]
        public void WidthOf_GivesEveryVertexTheWidthOfItsOwnDischarge()
        {
            var discharge = new FloatMap(2, 0);
            discharge[0, 0] = 0f;
            discharge[1, 0] = 0.5f;
            discharge[2, 0] = 20f;

            var width = StreamChannel.WidthOf(discharge);

            Assert.AreEqual(0f, width[0, 0]);
            Assert.AreEqual(StreamChannel.WidthAt(0.5f), width[1, 0]);
            Assert.AreEqual(StreamChannel.WidthAt(20f), width[2, 0]);
        }
    }
}
