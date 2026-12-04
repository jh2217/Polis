using System;
using System.Collections.Generic;
using System.Linq;
using Polis.Sim;
using Polis.Sim.City;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

// Builds canals on the scene's map (seed 1, 128 tiles, as GenerationPreview makes it) from the major river, streams and
// lakes, straight and with one turn, in three lengths, and reports how often each refusal fires. Then it builds a spread
// of the accepted ones, at a large and a small rate, runs the water, and flags a canal that
//   - changes the water's depth or discharge anywhere but along itself and downstream of its intake and its end (depth
//     within two vertices, as streams spread);
//   - leaves an invalid value, or lets more water leave the map than enters;
//   - changes anything when removed again before a tick;
//   - throws once a dam is built across the river after it.
// Exit code 1 if any canal is flagged.
//
//   dotnet run -c Release --project Probes/CanalSweep
static class Program
{
    static int Main()
    {
        int total = 0;
        var s = CityMapSettings.Default; s.Elevation.UseSeed = true; s.Elevation.Seed = 1;
        var map = CityMapGenerator.Generate(new MapSize(128, 128), new SimRng(1), s);
        var vs = map.Heights.VertexSize;
        var river = new HashSet<(int, int)>(map.RiverCourse);
        var baseline = new CityWater(map, true);
        const int Ticks = 4;
        for (int t = 0; t < Ticks; t++) baseline.Tick();
        var baseQ = baseline.Discharge().Copy(); var baseD = baseline.Depth().Copy();
        var bodies = baseline.Surface.Bodies;
        float sources = map.LocalDischarge.Data.Sum();

        // Everything water at v passes through on its way off the map, bodies included.
        void Downstream((int x, int y) v, HashSet<(int, int)> into)
        {
            var seen = new HashSet<(int, int)>();
            var at = v;
            for (int n = 0; n < 100000; n++)
            {
                var body = bodies.At(at.x, at.y);
                if (body != null)
                {
                    foreach (var m in body.Vertices) into.Add(m);
                    at = body.SpillVertex;
                    continue;
                }
                into.Add(at); if (!seen.Add(at)) return;
                var next = map.Flow.Downstream(at.x, at.y);
                if (next == null) return;
                at = next.Value;
            }
        }

        var intakes = new Dictionary<string, List<(int x, int y)>> { ["river"] = new(), ["stream"] = new(), ["lake"] = new() };
        for (int y = 0; y < vs.Y; y++)
        for (int x = 0; x < vs.X; x++)
        {
            if (bodies.At(x, y) != null) { if ((x * 7 + y * 3) % 11 == 0) intakes["lake"].Add((x, y)); }
            else if (river.Contains((x, y))) { if ((x + y) % 4 == 0) intakes["river"].Add((x, y)); }
            else if (map.Discharge[x, y] >= StreamChannel.MinDischarge && (x * 5 + y) % 7 == 0) intakes["stream"].Add((x, y));
        }

        int offRiver = 0; float largest = 0f;
        for (int i = 0; i < map.Discharge.Data.Length; i++)
        {
            var v = (i % vs.X, i / vs.X);
            if (river.Contains(v) || bodies.At(v.Item1, v.Item2) != null) continue;
            largest = Math.Max(largest, map.Discharge.Data[i]);
            if (map.Discharge.Data[i] >= StreamChannel.MinDischarge) offRiver++;
        }
        Console.WriteLine($"stream vertices outside the river and lakes: {offRiver}; the largest flow there {largest * 1000f:F2} L/s");

        var checker = new CityWater(map, true);
        foreach (var kind in intakes)
        {
            var refusals = new SortedDictionary<string, int>();
            var accepted = new List<List<(int x, int y)>>();
            foreach (var start in kind.Value)
            foreach (var first in CardinalDirections.All)
            foreach (var second in CardinalDirections.All)
            foreach (int length in new[] { 4, 12, 30 })
            {
                var (ax, ay) = first.Step(); var (bx, by) = second.Step();
                if (ax == -bx && ay == -by) continue;
                var path = new List<(int x, int y)> { start };
                for (int i = 1; i < length; i++)
                {
                    var last = path[path.Count - 1];
                    path.Add(i <= length / 3 ? (last.x + ax, last.y + ay) : (last.x + bx, last.y + by));
                }
                var problem = checker.CheckCanal(path);
                refusals.TryGetValue(problem.ToString(), out int c); refusals[problem.ToString()] = c + 1;
                if (problem == CanalProblem.None) accepted.Add(path);
            }
            Console.WriteLine($"{kind.Key}: {kind.Value.Count} intakes; " + string.Join(", ", refusals.Select(r => $"{r.Key} {r.Value}")));
            var byLength = accepted.GroupBy(p => p.Count).OrderBy(g => g.Key).Select(g => $"{g.Count()} of {g.Key} points");
            Console.WriteLine($"  accepted: {string.Join(", ", byLength)}; intakes with any canal: {accepted.Select(p => p[0]).Distinct().Count()}");

            int built = 0, flagged = 0, carrying = 0, dammed = 0;
            for (int i = 0; i < accepted.Count; i += Math.Max(1, accepted.Count / 250))
            {
                var path = accepted[i];
                var w = new CityWater(map, true);
                var canal = w.AddCanal(path, i % 2 == 0 ? 100f : 0.01f);
                for (int t = 0; t < Ticks; t++) w.Tick();
                built++;
                if (w.Surface.DischargeOf(canal.Channel) > 0) carrying++;
                var q = w.Discharge(); var d = w.Depth();
                var allowed = new HashSet<(int, int)>(path);
                Downstream(path[0], allowed); Downstream(path[canal.Channel.DeliveryIndex(w.Surface.Bodies)], allowed);
                var problems = new List<string>();
                var strayQ = new List<(int, int)>(); var strayD = new List<(int, int)>();
                for (int y = 0; y < vs.Y; y++)
                for (int x = 0; x < vs.X; x++)
                {
                    if (float.IsNaN(q[x, y]) || float.IsInfinity(q[x, y]) || q[x, y] < -1e-6f || float.IsNaN(d[x, y]) || d[x, y] < 0) problems.Add($"invalid at {x},{y}");
                    if (Math.Abs(q[x, y] - baseQ[x, y]) > 1e-4f + 1e-4f * baseQ[x, y] && !allowed.Contains((x, y))) strayQ.Add((x, y));
                    // stream water spreads a tile or two beside its course
                    if (Math.Abs(d[x, y] - baseD[x, y]) > 0.01f && !Enumerable.Range(-2, 5).Any(dx => Enumerable.Range(-2, 5).Any(dy => allowed.Contains((x + dx, y + dy))))) strayD.Add((x, y));
                }
                if (strayQ.Count > 0) problems.Add($"{strayQ.Count} discharge changes off the canal's water, e.g. {strayQ[0]}");
                if (strayD.Count > 0) problems.Add($"{strayD.Count} depth changes off it, e.g. {strayD[0]}");
                if (w.Surface.OutflowLastTick > sources * 1.001f) problems.Add($"outflow {w.Surface.OutflowLastTick} exceeds sources {sources}");
                if (problems.Count > 0 && flagged++ < 3) Console.WriteLine($"  FLAG {path[0]}..{path[^1]} ({path.Count}): {string.Join("; ", problems.Take(3))}");
                if (!UndoLeavesNoTrace(path)) { flagged++; Console.WriteLine($"  FLAG {path[0]}..{path[^1]}: removing it before a tick left a trace"); }
                if (i % 5 == 0)
                {
                    var (dx, dy) = map.RiverCourse[map.RiverCourse.Count / 2];
                    var (a, b) = ((dx, dy - 3), (dx, dy + 3));
                    int crest = Math.Min(w.Ground[a.Item1, a.Item2], w.Ground[b.Item1, b.Item2]) + 4;
                    try
                    {
                        if (w.CheckDam(a, b, crest) == DamProblem.None) { w.AddDam(a, b, crest); dammed++; }
                        for (int t = 0; t < Ticks; t++) w.Tick();
                        if (w.Discharge().Data.Any(v => !float.IsFinite(v) || v < -1e-6f)) { flagged++; Console.WriteLine($"  FLAG {path[0]}..{path[^1]}: invalid discharge after a dam"); }
                    }
                    catch (Exception e) { flagged++; Console.WriteLine($"  FLAG {path[0]}..{path[^1]}: after a dam, {e.Message}"); }
                }
            }
            Console.WriteLine($"  built {built}, {carrying} carried water, {dammed} dammed afterwards, {flagged} flagged");
            total += flagged;
        }
        return total == 0 ? 0 : 1;

        bool UndoLeavesNoTrace(List<(int x, int y)> path)
        {
            var w = new CityWater(map, true);
            var depth = w.Depth().Copy(); var discharge = w.Discharge().Copy();
            w.RemoveCanal(w.AddCanal(path, 1f));
            return w.Ground.Data.SequenceEqual(map.Heights.Data) && w.Depth().Data.SequenceEqual(depth.Data) && w.Discharge().Data.SequenceEqual(discharge.Data);
        }
    }
}
