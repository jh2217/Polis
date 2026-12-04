using System;
using System.Collections.Generic;
using System.Linq;
using Polis.Sim.Edits;
using Polis.Sim.Grids;

namespace Polis.Sim.City
{
    /// <summary>Why a dam cannot be built where the player asked, or None if it can.</summary>
    public enum DamProblem
    {
        /// <summary>Nothing is wrong.</summary>
        None,

        /// <summary>An end lies outside the map.</summary>
        OutsideMap,

        /// <summary>Both ends are the same vertex: a dam is a line of at least two vertices.</summary>
        TooShort,

        /// <summary>The ends are not in one row or one column: a dam runs straight along tile sides, so that it and the water stand against each other tile by tile.</summary>
        NotStraight,

        /// <summary>The crest is at or below the ground along the whole line, so building would change nothing.</summary>
        RaisesNothing,

        /// <summary>The crest stands more than Dam.MaxHeight above the lowest ground along the line.</summary>
        TooHigh,

        /// <summary>The line meets a canal.</summary>
        CrossesCanal,
    }

    /// <summary>
    /// A dam the player built: a straight row or column of vertices raised to a crest (CityWater.AddDam). The ground it raises
    /// is an edit in the water's edit layer; the dam is what the game knows that edit as. Immutable.
    /// </summary>
    public sealed class Dam
    {
        /// <summary>The tallest a dam may stand above the lowest ground along its line, in height steps: 20 m, a stylistic limit.</summary>
        public const int MaxHeight = 10;

        /// <summary>The vertex where the line starts.</summary>
        public (int x, int y) Start { get; }

        /// <summary>The vertex where the line ends.</summary>
        public (int x, int y) End { get; }

        /// <summary>The height of the crest, in height steps above the map's lowest possible ground.</summary>
        public int Crest { get; }

        /// <summary>The vertices the dam covers, from Start to End, each a tile side from the last.</summary>
        public IReadOnlyList<(int x, int y)> Vertices => Edit.Vertices;

        /// <summary>The ground the dam raises.</summary>
        internal GroundEdit Edit { get; }

        internal Dam((int x, int y) start, (int x, int y) end, int crest)
        {
            Start = start;
            End = end;
            Crest = crest;
            Edit = GroundEdit.Raise(GridPaths.Line(start, end), crest);
        }

        /// <summary>
        /// Whether a dam from start to end with the given crest can be built on the ground, and if not, why. Where the
        /// ground is already higher than the crest the dam adds nothing and is no problem.
        /// </summary>
        /// <param name="ground">The ground the dam would stand on (CityWater.Ground), in height steps.</param>
        public static DamProblem Check(HeightMap ground, (int x, int y) start, (int x, int y) end, int crest)
        {
            if (!ground.VertexSize.Contains(start.x, start.y) || !ground.VertexSize.Contains(end.x, end.y)) return DamProblem.OutsideMap;
            if (start == end) return DamProblem.TooShort;
            if (start.x != end.x && start.y != end.y) return DamProblem.NotStraight;
            var line = GridPaths.Line(start, end);
            int lowest = line.Min(v => ground[v.x, v.y]);
            if (crest <= lowest && line.All(v => ground[v.x, v.y] >= crest)) return DamProblem.RaisesNothing;
            if (crest > lowest + MaxHeight) return DamProblem.TooHigh;
            return DamProblem.None;
        }
    }
}
