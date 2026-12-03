using NUnit.Framework;
using Polis.Unity;
using UnityEngine;

namespace Polis.Unity.Tests
{
    public class TerrainSpaceTests
    {
        [Test]
        public void Position_PutsTheMapsXEastAndItsYNorth_OneUnitPerTile()
        {
            Assert.AreEqual(new Vector3(3f, 0f, 7f), TerrainSpace.Position(3f, 7f, 0f));
        }

        [Test]
        public void Position_KeepsTrueProportions()
        {
            // Five 2 m steps climb 10 m, the width of a 10 m tile: as far up as one tile across.
            Assert.AreEqual(1f, TerrainSpace.Position(0f, 0f, 5f).y, 1e-5f);
        }

        [Test]
        public void VertexAt_IsTheNearestVertex_AndInvertsPosition()
        {
            Assert.AreEqual((3, 7), TerrainSpace.VertexAt(TerrainSpace.Position(3f, 7f, 4f)));
            Assert.AreEqual((3, 7), TerrainSpace.VertexAt(TerrainSpace.Position(3.4f, 6.6f, 0f)));
            Assert.AreEqual((4, 7), TerrainSpace.VertexAt(TerrainSpace.Position(3.6f, 7.2f, 0f)));
        }
    }
}
