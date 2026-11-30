using System;
using NUnit.Framework;
using Polis.Sim.Edits;

namespace Polis.Sim.Tests.Edits
{
    public class GroundEditTests
    {
        [TestCase(0, 3)]
        [TestCase(3, 3)]
        [TestCase(5, 5)]
        public void Raise_LiftsOnlyGroundBelowItsHeight(int ground, int after)
        {
            Assert.AreEqual(after, GroundEdit.Raise(new[] { (1, 1) }, 3).Applied(ground));
        }

        [TestCase(0, 0)]
        [TestCase(3, 3)]
        [TestCase(5, 3)]
        public void Lower_CutsOnlyGroundAboveItsHeight(int ground, int after)
        {
            Assert.AreEqual(after, GroundEdit.Lower(new[] { (1, 1) }, 3).Applied(ground));
        }

        [Test]
        public void Vertices_AreEachListedOnce()
        {
            var edit = GroundEdit.Raise(new[] { (1, 1), (2, 1), (1, 1) }, 2);

            CollectionAssert.AreEqual(new[] { (1, 1), (2, 1) }, edit.Vertices);
            Assert.AreEqual(2, edit.Height);
            Assert.IsTrue(edit.Raises);
            Assert.IsFalse(GroundEdit.Lower(new[] { (1, 1) }, 2).Raises);
        }

        [Test]
        public void Factories_RejectNoVertices_OrANegativeHeight()
        {
            Assert.Throws<ArgumentException>(() => GroundEdit.Raise(new (int, int)[0], 2));
            Assert.Throws<ArgumentNullException>(() => GroundEdit.Lower(null, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => GroundEdit.Raise(new[] { (0, 0) }, -1));
        }
    }
}
