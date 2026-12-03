using NUnit.Framework;
using Polis.Unity;
using Polis.Unity.Rendering;
using UnityEngine;

namespace Polis.Unity.Tests.Rendering
{
    public class DamBlockTests
    {
        [Test]
        public void Block_AlongX_IsATileWideAndRunsHalfATilePastBothEnds()
        {
            var block = new DamBlock((2, 5), (8, 5), 3f);

            Assert.AreEqual(1f, block.Size.x, 1e-5f);
            Assert.AreEqual(7f, block.Size.z, 1e-5f);
            Assert.AreEqual(5f, block.Center.x, 1e-5f);
            Assert.AreEqual(5f, block.Center.z, 1e-5f);
            // The block's length axis points along the line, from start to end.
            Assert.AreEqual(1f, Vector3.Dot(block.Rotation * Vector3.forward, Vector3.right), 1e-5f);
        }

        [Test]
        public void Block_RisesFromTheBottomOfTheMapToTheCrest()
        {
            var block = new DamBlock((0, 0), (0, 4), 5f);

            // Five 2 m steps are as high as a tile is wide (TerrainSpace).
            Assert.AreEqual(TerrainSpace.Position(0f, 0f, 5f).y, block.Size.y, 1e-5f);
            Assert.AreEqual(block.Size.y / 2f, block.Center.y, 1e-5f);
        }

        [Test]
        public void Block_SwappingTheEnds_CoversTheSameSpace()
        {
            var forward = new DamBlock((1, 2), (6, 9), 4f);
            var backward = new DamBlock((6, 9), (1, 2), 4f);

            Assert.AreEqual(forward.Center.x, backward.Center.x, 1e-5f);
            Assert.AreEqual(forward.Center.z, backward.Center.z, 1e-5f);
            Assert.AreEqual(forward.Size.z, backward.Size.z, 1e-5f);
            Assert.AreEqual(1f, Mathf.Abs(Vector3.Dot(forward.Rotation * Vector3.forward, backward.Rotation * Vector3.forward)), 1e-5f);
        }

        [Test]
        public void Block_ADiagonalLine_IsAsLongAsTheLinePlusATile()
        {
            var block = new DamBlock((0, 0), (3, 4), 2f);

            Assert.AreEqual(6f, block.Size.z, 1e-5f);
        }

        [Test]
        public void Block_ForOneVertex_IsAShortMarkerThere()
        {
            var block = new DamBlock((4, 4), (4, 4), 2f);

            Assert.AreEqual(1f, block.Size.z, 1e-5f);
            Assert.AreEqual(4f, block.Center.x, 1e-5f);
            Assert.AreEqual(4f, block.Center.z, 1e-5f);
        }
    }
}
