using System;
using System.Collections.Generic;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// Carves a major river's valley into the elevation. A flat floodplain runs along the valley line, always wide
    /// enough to hold the belt the channel meanders across, and widest where the valley crosses open lowland,
    /// narrowing to little more than the channel where it cuts through high ground. Inside it the channel winds along
    /// the centreline, as wide as the river and one height step below the floodplain. Outside it the valley sides are the
    /// ground itself, cut down: lowered to the floodplain at its edge, less and less farther out, until the ground is
    /// untouched, so the hills and hollows beside the river keep their shape. The sides flare out at their foot and round
    /// off at their top, and are steep where the valley cuts through high ground and gentle where it crosses lowland;
    /// where a hill beside the valley rises faster than that, the cut settles to the steepest slope loose ground holds. The bed falls gently and steadily down the valley and lies low enough that the floodplain is nowhere
    /// above the ground along the river, so where the river crosses high ground it cuts a deeper valley through it.
    /// Where the floodplain falls less than a height step along the whole valley, it lies in the middle of one step, so
    /// that once the terrain is rounded to steps it stays one level instead of splitting at a straight line across the
    /// valley.
    /// The river's power to carve comes from its catchment off the map, which erosion on the map cannot know about.
    /// Only ever lowers ground.
    /// </summary>
    internal static class ValleyCarving
    {
        // Fall of the bed per metre down the valley: a lowland river's, about 0.5 m per km.
        private const float ValleySlope = 0.0005f;
        // Floodplain beyond the meander belt on each side, in channel widths, where the valley is open and where it is
        // fully confined: stylistic choices, not measurements. Open valleys get broad plains to build on; a confined
        // river keeps a strip of bank on each side.
        private const float OpenFloodplainMarginPerChannelWidth = 2f;
        private const float ConfinedFloodplainMarginPerChannelWidth = 0.5f;
        // Average rise of the valley sides per metre outward, where the valley is open and where it is fully confined:
        // stylistic choices within what real valleys show, from broad lowland valleys of a few degrees to V-shaped
        // upland valleys of 20 to 30 degrees. The steepest part, halfway up, is half as steep again.
        private const float OpenValleySideSlope = 0.12f;
        private const float ConfinedValleySideSlope = 0.4f;
        // The steepest a cut valley side stands, in metres of rise per metre: about the angle loose ground settles at,
        // 31 degrees. Where a hill beside the valley rises faster than the side can climb, the cut settles to this.
        private const float SteepestCutSlope = 0.6f;

        /// <summary>The elevation with the river's valley carved into it, in metres.</summary>
        /// <param name="elevation">Elevation at every vertex in metres.</param>
        /// <param name="channelWidth">The river's width in metres.</param>
        /// <param name="lowestElevation">The elevation of height 0, from which the height steps the terrain is rounded to are counted.</param>
        public static FloatMap Carved(FloatMap elevation, RiverPath path, float channelWidth, float lowestElevation, GridScale scale)
        {
            var valleyLine = path.Valley;
            var down = new float[valleyLine.Count];
            for (int i = 1; i < valleyLine.Count; i++)
                down[i] = down[i - 1] + Polyline.Distance(valleyLine[i - 1], valleyLine[i]) * scale.MetersPerTile;
            float valleyLength = down[valleyLine.Count - 1];

            // The floodplain is one height step above the bed: the least the terrain can show of a river bank.
            float bank = scale.MetersPerHeightStep;
            float bedAtExit = float.MaxValue;
            foreach (var point in path.Centreline)
            {
                var (_, segment, t) = Polyline.NearestOnLine(valleyLine, point.x, point.y);
                float at = Polyline.Interpolated(down, segment, t);
                bedAtExit = Math.Min(bedAtExit, elevation.Sample(point.x, point.y) - bank - ValleySlope * (valleyLength - at));
            }
            bedAtExit -= ToMiddleOfAStep(bedAtExit + bank, ValleySlope * valleyLength, lowestElevation, scale);

            float halfChannel = channelWidth / 2f;
            float halfOpenFloodplain = halfChannel + path.MeanderSwing + OpenFloodplainMarginPerChannelWidth * channelWidth;
            float halfConfinedFloodplain = halfChannel + ConfinedFloodplainMarginPerChannelWidth * channelWidth;
            // The lie of the land: the higher it stands above the floodplain, the wider the valley side that climbs to it.
            var land = elevation.Blurred(Math.Max(1, (int)Math.Round(ValleyLine.GroundSmoothing / scale.MetersPerTile)));

            // The vertices the water runs through lie in the channel even where the river is narrower than a tile and
            // its course passes between vertices.
            var course = new HashSet<(int x, int y)>(path.Vertices);
            var carved = new FloatMap(elevation.Size);
            // The vertices the carving reaches: the channel, the floodplain and the valley sides.
            var reached = new bool[carved.Data.Length];
            for (int y = 0; y < elevation.VertexSize.Y; y++)
            for (int x = 0; x < elevation.VertexSize.X; x++)
            {
                var (fromValley, segment, t) = Polyline.NearestOnLine(valleyLine, x, y);
                fromValley *= scale.MetersPerTile;
                float along = Polyline.Interpolated(down, segment, t);
                float confinement = Polyline.Interpolated(path.Confinement, segment, t);
                float halfFloodplain = halfOpenFloodplain + (halfConfinedFloodplain - halfOpenFloodplain) * confinement;
                float fromChannel = Polyline.DistanceToLine(path.Centreline, x, y) * scale.MetersPerTile;
                float bed = bedAtExit + ValleySlope * (valleyLength - along);
                float floodplain = bed + bank;
                float ground = elevation[x, y];
                // At least a height step's climb, so a shallow cut still gets a side, not a sheer edge.
                float sideSlope = OpenValleySideSlope + (ConfinedValleySideSlope - OpenValleySideSlope) * confinement;
                float sideWidth = Math.Max(land[x, y] - floodplain, bank) / sideSlope;
                reached[carved.Index(x, y)] = fromValley < halfFloodplain + sideWidth;
                if (fromChannel <= halfChannel || course.Contains((x, y)))
                {
                    carved[x, y] = Math.Min(ground, bed);
                    reached[carved.Index(x, y)] = true;
                }
                else if (fromValley <= halfFloodplain || ground <= floodplain) carved[x, y] = Math.Min(ground, floodplain);
                else
                {
                    float outward = Math.Min(1f, (fromValley - halfFloodplain) / sideWidth);
                    // Smoothstep: flat where the side meets the floodplain and where it meets the untouched ground.
                    float kept = outward * outward * (3f - 2f * outward);
                    carved[x, y] = Math.Min(ground, floodplain + (ground - floodplain) * kept);
                }
            }
            Settle(carved, elevation, reached, scale);
            return carved;
        }

        // Lowers every reached vertex that stands more than SteepestCutSlope above a neighbour, as a cut side too steep
        // to stand slumps, until none does; the slump spreads beyond the reached vertices only from ground it has
        // lowered. Ground the carving does not lower or slump into keeps its own slopes, cliffs included.
        private static void Settle(FloatMap carved, FloatMap ground, bool[] reached, GridScale scale)
        {
            var size = carved.VertexSize;
            var directions = (CompassDirection[])Enum.GetValues(typeof(CompassDirection));
            bool changed = true;
            for (int sweep = 0; changed; sweep++)
            {
                changed = false;
                // Alternate the sweep's direction, so lowering spreads as far in one sweep whichever way it runs.
                bool forward = sweep % 2 == 0;
                for (int k = 0; k < size.Count; k++)
                {
                    int i = forward ? k : size.Count - 1 - k;
                    int x = i % size.X, y = i / size.X;
                    foreach (var direction in directions)
                    {
                        var (dx, dy) = direction.Step();
                        if (!size.Contains(x + dx, y + dy)) continue;
                        bool lowered = carved[x + dx, y + dy] < ground[x + dx, y + dy] - 1e-4f;
                        if (!reached[i] && !lowered) continue;
                        float highest = carved[x + dx, y + dy] + SteepestCutSlope * direction.StepLength() * scale.MetersPerTile;
                        if (carved.Data[i] > highest + 1e-4f)
                        {
                            carved.Data[i] = highest;
                            changed = true;
                        }
                    }
                }
            }
        }

        // How far to lower a floodplain that runs from bottom up through fall metres so that, if it falls less than a
        // height step, all of it rounds to the same step: its middle moved down to the middle of a step. Rivers that
        // fall a step or more have real steps, and are left as they are.
        private static float ToMiddleOfAStep(float bottom, float fall, float lowestElevation, GridScale scale)
        {
            float step = scale.MetersPerHeightStep;
            if (fall >= step) return 0f;
            float middle = (bottom + fall / 2f - lowestElevation) / step;
            return (middle - (float)Math.Floor(middle)) * step;
        }
    }
}
