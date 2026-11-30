using System;
using NUnit.Framework;
using Polis.Sim.Edits;
using Polis.Sim.Grids;

namespace Polis.Sim.Tests.Edits
{
    public class GroundEditsTests
    {
        [Test]
        public void Applied_RaisesAndLowersTheCoveredVertices_AndLeavesTheTerrainAsItWas()
        {
            var terrain = GridFixtures.Level(4, 2);
            var edits = new GroundEdits();
            edits.Add(GroundEdit.Raise(new[] { (1, 1), (1, 2) }, 5));
            edits.Add(GroundEdit.Lower(new[] { (3, 3) }, 0));

            var ground = edits.Applied(terrain);

            Assert.AreEqual(5, ground[1, 1]);
            Assert.AreEqual(5, ground[1, 2]);
            Assert.AreEqual(0, ground[3, 3]);
            Assert.AreEqual(2, ground[2, 2]);
            foreach (int h in terrain.Data) Assert.AreEqual(2, h);
        }

        [Test]
        public void Applied_TheLaterEditWins_WhereTwoCoverAVertex()
        {
            var terrain = GridFixtures.Level(4, 2);
            var edits = new GroundEdits();
            edits.Add(GroundEdit.Raise(new[] { (1, 1) }, 6));
            edits.Add(GroundEdit.Lower(new[] { (1, 1) }, 4));

            Assert.AreEqual(4, edits.Applied(terrain)[1, 1]);
        }

        [Test]
        public void Remove_BringsBackTheGroundAsItWouldBeWithoutTheEdit()
        {
            var terrain = GridFixtures.Rough(6, 3);
            var edits = new GroundEdits();
            var dam = GroundEdit.Raise(new[] { (2, 1), (2, 2), (2, 3) }, 9);
            edits.Add(dam);

            Assert.IsTrue(edits.Remove(dam));

            CollectionAssert.AreEqual(terrain.Data, edits.Applied(terrain).Data);
            Assert.IsFalse(edits.Remove(dam));
            Assert.IsEmpty(edits.All);
        }

        [Test]
        public void Add_RejectsTheSameEditTwice_OrNoEdit()
        {
            var edits = new GroundEdits();
            var dam = GroundEdit.Raise(new[] { (1, 1) }, 3);
            edits.Add(dam);

            Assert.Throws<ArgumentException>(() => edits.Add(dam));
            Assert.Throws<ArgumentNullException>(() => edits.Add(null));
        }

        [Test]
        public void Applied_RejectsAnEditOffTheMap()
        {
            var edits = new GroundEdits();
            edits.Add(GroundEdit.Raise(new[] { (9, 1) }, 3));

            Assert.Throws<ArgumentOutOfRangeException>(() => edits.Applied(GridFixtures.Level(4, 2)));
        }
    }
}
