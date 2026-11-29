using System;
using System.Collections.Generic;

namespace Polis.Sim.Grids
{
    /// <summary>
    /// Lines made of points joined by straight segments, in grid coordinates (tiles): measuring along them, finding
    /// the nearest point on one, and reshaping them.
    /// </summary>
    internal static class Polyline
    {
        /// <summary>The straight-line distance between two points.</summary>
        public static float Distance((float x, float y) a, (float x, float y) b)
        {
            float dx = b.x - a.x;
            float dy = b.y - a.y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>How far along the line each of its points lies, from 0 at the first point.</summary>
        public static float[] DistancesAlong(IReadOnlyList<(float x, float y)> line)
        {
            var along = new float[line.Count];
            for (int i = 1; i < line.Count; i++) along[i] = along[i - 1] + Distance(line[i - 1], line[i]);
            return along;
        }

        /// <summary>
        /// The point on the line nearest (x, y): its distance from (x, y), and where it lies, t of the way from point
        /// segment to the next.
        /// </summary>
        public static (float distance, int segment, float t) NearestOnLine(IReadOnlyList<(float x, float y)> line, float x, float y)
        {
            float bestSquared = float.MaxValue;
            int bestSegment = 0;
            float bestT = 0f;
            for (int i = 0; i < line.Count; i++)
            {
                var a = line[i];
                var b = i + 1 < line.Count ? line[i + 1] : a;
                float abX = b.x - a.x;
                float abY = b.y - a.y;
                float lengthSquared = abX * abX + abY * abY;
                float t = lengthSquared > 0f ? Math.Clamp(((x - a.x) * abX + (y - a.y) * abY) / lengthSquared, 0f, 1f) : 0f;
                float dx = a.x + abX * t - x;
                float dy = a.y + abY * t - y;
                float squared = dx * dx + dy * dy;
                if (squared < bestSquared)
                {
                    bestSquared = squared;
                    bestSegment = i;
                    bestT = t;
                }
            }
            return ((float)Math.Sqrt(bestSquared), bestSegment, bestT);
        }

        /// <summary>The distance from (x, y) to the nearest point on the line.</summary>
        public static float DistanceToLine(IReadOnlyList<(float x, float y)> line, float x, float y) =>
            NearestOnLine(line, x, y).distance;

        /// <summary>A value given at each point of a line, blended to the place t of the way from point segment to the next.</summary>
        public static float Interpolated(IReadOnlyList<float> values, int segment, float t) =>
            segment + 1 < values.Count ? values[segment] + (values[segment + 1] - values[segment]) * t : values[segment];

        /// <summary>Points every spacing along the line, from its first point to its last, which are kept exactly.</summary>
        public static List<(float x, float y)> Resampled(IReadOnlyList<(float x, float y)> line, float spacing)
        {
            if (spacing <= 0f) throw new ArgumentOutOfRangeException(nameof(spacing), spacing, "Spacing must be positive.");
            var result = new List<(float x, float y)> { line[0] };
            float carried = 0f;
            for (int i = 1; i < line.Count; i++)
            {
                var a = line[i - 1];
                var b = line[i];
                float length = Distance(a, b);
                float at = spacing - carried;
                while (at < length)
                {
                    float t = at / length;
                    result.Add((a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t));
                    at += spacing;
                }
                carried = length - (at - spacing);
            }
            if (Distance(result[result.Count - 1], line[line.Count - 1]) > 1e-4f) result.Add(line[line.Count - 1]);
            else result[result.Count - 1] = line[line.Count - 1];
            return result;
        }

        /// <summary>
        /// The line with its kinks averaged out into curves: each pass moves every point to the mean of the points
        /// within radius of it. The first and last held points stay where they are, and the points in between only
        /// average among themselves and the innermost held point at each end.
        /// </summary>
        /// <param name="held">How many points at each end stay where they are; at least 1.</param>
        public static List<(float x, float y)> Smoothed(IReadOnlyList<(float x, float y)> line, int passes, int radius, int held)
        {
            if (held < 1) throw new ArgumentOutOfRangeException(nameof(held), held, "At least the end points are held.");
            var points = new List<(float x, float y)>(line);
            int first = held - 1;
            int last = points.Count - held;
            for (int pass = 0; pass < passes; pass++)
            {
                var next = new List<(float x, float y)>(points);
                for (int i = first + 1; i < last; i++)
                {
                    int from = Math.Max(first, i - radius);
                    int to = Math.Min(last, i + radius);
                    float sx = 0f, sy = 0f;
                    for (int k = from; k <= to; k++)
                    {
                        sx += points[k].x;
                        sy += points[k].y;
                    }
                    next[i] = (sx / (to - from + 1), sy / (to - from + 1));
                }
                points = next;
            }
            return points;
        }
    }
}
