using System;
using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests
{
    /// <summary>Maps and test cases that tests of several classes build the same way.</summary>
    internal static class GridFixtures
    {
        /// <summary>A square map of the given size in tiles, every vertex at the given height in height steps.</summary>
        public static HeightMap Level(int tiles, int height)
        {
            var map = new HeightMap(tiles, tiles);
            for (int i = 0; i < map.Data.Length; i++) map.Data[i] = height;
            return map;
        }

        /// <summary>A map of the given size, every vertex at the given elevation in metres.</summary>
        public static FloatMap Level(MapSize size, float elevation)
        {
            var map = new FloatMap(size);
            for (int i = 0; i < map.Data.Length; i++) map.Data[i] = elevation;
            return map;
        }

        /// <summary>Rock of even, middling hardness (0.5) at every vertex of a map the size of elevation.</summary>
        public static FloatMap EvenRock(FloatMap elevation) => Level(elevation.Size, 0.5f);

        /// <summary>A square map of random heights from 0 to 9: rough terrain full of pits, slopes and flats of every shape.</summary>
        public static HeightMap Rough(int tiles, ulong seed)
        {
            var rng = new SimRng(seed);
            var map = new HeightMap(tiles, tiles);
            for (int i = 0; i < map.Data.Length; i++) map.Data[i] = rng.NextInt(10);
            return map;
        }

        /// <summary>
        /// Flow directions on a map of the given size in tiles in which every vertex flows east, and water leaves the map
        /// at the east edge: one straight, predictable route from any vertex, whatever the ground.
        /// </summary>
        public static FlowDirections EastwardFlow(MapSize size)
        {
            var flow = new FlowDirections(size);
            for (int y = 0; y <= size.Y; y++)
            for (int x = 0; x < size.X; x++)
                flow[x, y] = CardinalDirection.East;
            return flow;
        }

        /// <summary>Every way a river can cross a map: from each edge to each other edge, as (entry, exit).</summary>
        public static IEnumerable<TestCaseData> Crossings()
        {
            foreach (CardinalDirection entry in Enum.GetValues(typeof(CardinalDirection)))
            foreach (CardinalDirection exit in Enum.GetValues(typeof(CardinalDirection)))
                if (entry != exit)
                    yield return new TestCaseData(entry, exit);
        }

        /// <summary>Whether the point (x, y) lies on the given edge of a map of the given size in tiles.</summary>
        public static bool OnSide(float x, float y, CardinalDirection side, MapSize size)
        {
            switch (side)
            {
                case CardinalDirection.West: return x == 0f;
                case CardinalDirection.East: return x == size.X;
                case CardinalDirection.South: return y == 0f;
                default: return y == size.Y;
            }
        }
    }
}
