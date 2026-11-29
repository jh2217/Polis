using System;
using System.Collections.Generic;
using System.Linq;
using Polis.Sim.Grids;

namespace Polis.Sim.Water
{
    /// <summary>
    /// Standing water in a closed hollow: the vertices below the level at which it overflows, where it overflows, and
    /// how its level rises with the water it holds. Nested hollows make one body with one level. Each vertex stands for
    /// one tile of area, as in flow accumulation.
    /// </summary>
    internal sealed class WaterBody
    {
        // Ground at each vertex in metres above height 0, lowest first, in the order of Vertices.
        private readonly float[] _groundMeters;
        // Sum of the lowest k grounds in metres, for k from 0 to the vertex count.
        private readonly double[] _groundPrefix;
        private readonly float _tileArea;

        /// <summary>The body's position in WaterBodies.All.</summary>
        public int Id { get; }

        /// <summary>The vertices below the spill level, lowest ground first; ties in row-by-row order.</summary>
        public IReadOnlyList<(int x, int y)> Vertices { get; }

        /// <summary>The level at which the body overflows, in height steps.</summary>
        public int SpillLevel { get; }

        /// <summary>The level at which the body overflows, in metres above height 0.</summary>
        public float SpillLevelMeters { get; }

        /// <summary>
        /// The vertex outside the body that its overflow runs on to: the next along the flow from the body's vertex with
        /// the fewest flow steps to where water leaves the map. A flow path from a body's lowest vertex can leave it
        /// across the rim of its filled flat and come back in; the path from here never does.
        /// </summary>
        public (int x, int y) SpillVertex { get; }

        /// <summary>The water the body holds when full, in cubic metres.</summary>
        public double Capacity { get; }

        /// <param name="vertices">The vertices below the spill level, in any order; at least one.</param>
        /// <param name="ground">The ground's heights, in height steps.</param>
        /// <exception cref="ArgumentException">vertices is empty, or one of them is not below spillLevel.</exception>
        public WaterBody(int id, IEnumerable<(int x, int y)> vertices, HeightMap ground, int spillLevel, (int x, int y) spillVertex, GridScale scale)
        {
            var sorted = vertices
                .OrderBy(v => ground[v.x, v.y])
                .ThenBy(v => ground.Index(v.x, v.y))
                .ToArray();
            if (sorted.Length == 0) throw new ArgumentException("A water body has at least one vertex.", nameof(vertices));
            foreach (var (x, y) in sorted)
                if (ground[x, y] >= spillLevel)
                    throw new ArgumentException($"({x}, {y}) is not below the spill level {spillLevel}.", nameof(vertices));

            Id = id;
            Vertices = sorted;
            SpillLevel = spillLevel;
            SpillLevelMeters = spillLevel * scale.MetersPerHeightStep;
            SpillVertex = spillVertex;
            _tileArea = scale.MetersPerTile * scale.MetersPerTile;
            _groundMeters = sorted.Select(v => ground[v.x, v.y] * scale.MetersPerHeightStep).ToArray();
            _groundPrefix = new double[sorted.Length + 1];
            for (int k = 0; k < sorted.Length; k++) _groundPrefix[k + 1] = _groundPrefix[k] + _groundMeters[k];
            Capacity = VolumeAt(SpillLevelMeters);
        }

        /// <summary>How many of the body's vertices lie under water at a level in metres: those whose ground is below it.</summary>
        public int SubmergedCount(float levelMeters)
        {
            int k = 0;
            while (k < _groundMeters.Length && _groundMeters[k] < levelMeters) k++;
            return k;
        }

        /// <summary>
        /// The water the body holds with its surface at a level in metres, in cubic metres: each vertex's depth below
        /// the level over one tile of area. 0 at or below the lowest ground; past the spill level it keeps rising as if
        /// the body had walls.
        /// </summary>
        public double VolumeAt(float levelMeters)
        {
            int k = SubmergedCount(levelMeters);
            return (k * (double)levelMeters - _groundPrefix[k]) * _tileArea;
        }

        /// <summary>
        /// The level in metres of the body's surface when it holds the given cubic metres: the lowest ground when
        /// empty, the spill level when full. The inverse of VolumeAt between them.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">volume is negative, more than Capacity, or not a number.</exception>
        public float LevelAt(double volume)
        {
            if (!(volume >= 0) || volume > Capacity * (1 + 1e-9))
                throw new ArgumentOutOfRangeException(nameof(volume), volume, $"A volume from 0 to the body's capacity, {Capacity} m3.");
            double depthVolume = volume / _tileArea;
            // With the lowest k vertices under water, the volume is k * level - (their ground), until the level
            // reaches the next vertex's ground.
            for (int k = 1; k <= _groundMeters.Length; k++)
            {
                double nextGround = k < _groundMeters.Length ? _groundMeters[k] : SpillLevelMeters;
                if (k * nextGround - _groundPrefix[k] >= depthVolume)
                    return (float)((depthVolume + _groundPrefix[k]) / k);
            }
            return SpillLevelMeters;
        }
    }
}
