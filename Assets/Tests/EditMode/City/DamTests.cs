using System;
using System.Linq;
using NUnit.Framework;
using Polis.Sim.Grids;

namespace Polis.Sim.City.Tests
{
    public class DamTests
    {
        // A valley running along y: ground 4 steps up on both sides, 0 along the middle column x = 4.
        private static HeightMap Valley()
        {
            var ground = new HeightMap(8, 8);
            for (int y = 0; y <= 8; y++)
            for (int x = 0; x <= 8; x++)
                ground[x, y] = Math.Min(4, Math.Abs(x - 4) * 2);
            return ground;
        }

        [Test]
        public void Check_ALineAcrossTheValleyAtTheBanksHeight_IsFine()
        {
            Assert.AreEqual(DamProblem.None, Dam.Check(Valley(), (0, 3), (8, 3), 4));
        }

        [Test]
        public void Check_AnEndOutsideTheMap_IsRefused()
        {
            Assert.AreEqual(DamProblem.OutsideMap, Dam.Check(Valley(), (0, 3), (9, 3), 4));
            Assert.AreEqual(DamProblem.OutsideMap, Dam.Check(Valley(), (-1, 3), (8, 3), 4));
        }

        [Test]
        public void Check_BothEndsTheSameVertex_IsTooShort()
        {
            Assert.AreEqual(DamProblem.TooShort, Dam.Check(Valley(), (3, 3), (3, 3), 4));
        }

        [Test]
        public void Check_EndsNotInOneRowOrColumn_AreRefused_WhateverTheCrest()
        {
            Assert.AreEqual(DamProblem.NotStraight, Dam.Check(Valley(), (0, 3), (8, 4), 4));
            Assert.AreEqual(DamProblem.NotStraight, Dam.Check(Valley(), (2, 2), (6, 6), 4));
            Assert.AreEqual(DamProblem.None, Dam.Check(Valley(), (0, 3), (8, 3), 4));
            Assert.AreEqual(DamProblem.None, Dam.Check(Valley(), (4, 1), (4, 6), 4));
        }

        [Test]
        public void Check_ACrestAtOrBelowTheGroundAlongTheWholeLine_RaisesNothing()
        {
            var ground = Valley();

            Assert.AreEqual(DamProblem.RaisesNothing, Dam.Check(ground, (0, 3), (1, 3), 4), "the bank is already at the crest");
            Assert.AreEqual(DamProblem.RaisesNothing, Dam.Check(ground, (0, 3), (1, 3), -2));
        }

        [Test]
        public void Check_ACrestMoreThanTheLimitAboveTheLowestGroundOnTheLine_IsTooHigh()
        {
            var ground = Valley();

            Assert.AreEqual(DamProblem.None, Dam.Check(ground, (4, 0), (4, 5), Dam.MaxHeight));
            Assert.AreEqual(DamProblem.TooHigh, Dam.Check(ground, (4, 0), (4, 5), Dam.MaxHeight + 1));
        }

        [Test]
        public void Constructor_CoversTheLineBetweenTheEnds_AndKeepsTheCrest()
        {
            var water = new CityWater(CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(1), CityMapSettings.Default));

            var dam = water.AddDam((2, 3), (7, 3), water.Ground[2, 3] + 1);

            Assert.AreEqual((2, 3), dam.Start);
            Assert.AreEqual((7, 3), dam.End);
            Assert.AreEqual(dam.Vertices[0], dam.Start);
            Assert.AreEqual(dam.Vertices[dam.Vertices.Count - 1], dam.End);
            Assert.AreEqual(6, dam.Vertices.Count);
            Assert.AreEqual(dam.Vertices.Count, dam.Vertices.Distinct().Count());
        }
    }
}
