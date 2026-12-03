using System;
using System.Collections.Generic;
using System.Linq;
using Polis.Sim;
using Polis.Sim.City;
using Polis.Sim.Grids;

// Builds dams across the scene's map (seed 1, 128 tiles, as GenerationPreview makes it) at many points along the major
// river, in both directions and two lengths and heights, runs the water for some seasons after each, and flags what an
// edit to the ground should never do. Each dam is judged by comparing the water before and after it.
//
//   dotnet run -c Release --project Probes/DamSweep -- [seasons after the dam, default 30] [empty|settled, default empty] [list]
//
// A flagged dam is one where, after the seasons:
//   - a stream wets ground that was dry before, more than two vertices from the river's course or the dam (a drainage route the
//     dam made up; one such was a 1 L/s strip beside the reservoir, from the course above the dam no longer steering);
//   - the drainage carries at least 1 m3/s over a vertex outside every water body, and the live water carries under
//     half of it (water the drainage routes over dry land that does not go there);
//   - the water leaving the map is under 95% of what enters (the river's inflow plus runoff is not lost: only settled
//     lakes' evaporation and a reservoir still filling take any);
//   - any discharge is negative or not finite.
// (The dam's own vertices and the ground within two vertices of them are left out of the first two checks: the crest is
// dry ground the course runs over, and the spill leaves from its end.)
// Exit code 1 if any dam is flagged; `list` prints every flagged dam instead of the first few. With 0 seasons it checks the
// state right after the dam, before any tick: a dam changes the ground at once but the water only at the next tick, so the
// depth and discharge must be exactly what they were before it (only that check applies then; take the dam down
// again and nothing has happened).
static class Program
{
    static int Main(string[] args)
    {
        int seasons = args.Length > 0 ? int.Parse(args[0]) : 30;
        bool settled = args.Length > 1 && args[1] == "settled";
        bool listAll = args.Contains("list");

        var settings = CityMapSettings.Default;
        settings.Elevation.UseSeed = true;
        settings.Elevation.Seed = 1;
        var map = CityMapGenerator.Generate(new MapSize(128, 128), new SimRng(1), settings);
        var course = map.RiverCourse;
        var nearCourse = new HashSet<(int x, int y)>();
        foreach (var (cx, cy) in course)
            for (int dx = -2; dx <= 2; dx++)
            for (int dy = -2; dy <= 2; dy++)
                nearCourse.Add((cx + dx, cy + dy));
        float inflow = map.LocalDischarge.Data.Sum();

        int built = 0, flagged = 0;
        var vertices = map.Heights.VertexSize;
        for (int i = 6; i < course.Count - 6; i += 3)
        foreach (bool alongX in new[] { true, false })
        foreach (int half in new[] { 2, 4 })
        foreach (int raise in new[] { 0, 2 })
        {
            var water = new CityWater(map, settled);
            for (int t = 0; t < 6; t++) water.Tick();
            var wetBefore = Wet(water.Depth());
            var depthBefore = water.Depth().Copy();
            var dischargeBefore = water.Discharge().Copy();

            var (cx, cy) = course[i];
            (int x, int y) start = alongX ? (cx - half, cy) : (cx, cy - half), end = alongX ? (cx + half, cy) : (cx, cy + half);
            if (!vertices.Contains(start.x, start.y) || !vertices.Contains(end.x, end.y)) continue;
            int crest = Math.Min(water.Ground[start.x, start.y], water.Ground[end.x, end.y]) + raise;
            if (water.CheckDam(start, end, crest) != DamProblem.None) continue;
            water.AddDam(start, end, crest);
            built++;
            for (int t = 0; t < seasons; t++) water.Tick();

            // The dam itself and the ground within two vertices of it are left out of the first two checks: the crest is
            // dry ground the course runs over, and the spill leaves from its end.
            var atDam = new HashSet<(int x, int y)>();
            foreach (var (vx, vy) in water.Dams[0].Vertices)
                for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                    atDam.Add((vx + dx, vy + dy));
            var problems = new List<string>();
            if (seasons == 0 && (!water.Depth().Data.SequenceEqual(depthBefore.Data) || !water.Discharge().Data.SequenceEqual(dischargeBefore.Data)))
                problems.Add("the dam changed the water before any time passed");
            var depth = water.Depth();
            var live = water.Discharge();
            var statics = CityHydrology.Of(map.Heights, water.Ground, course, map.LocalDischarge).Discharge;

            if (seasons > 0)
            {
            var strays = Wet(depth).Where(v => !wetBefore.Contains(v) && !nearCourse.Contains(v) && !atDam.Contains(v) && water.Surface.Bodies.At(v.x, v.y) == null).ToList();
            if (strays.Count > 0) problems.Add($"{strays.Count} stream vertices newly wet away from the river, from {strays.Min()} (e.g. {strays[0]})");

            var dryRoutes = new List<(int x, int y)>();
            for (int y = 0; y < vertices.Y; y++)
            for (int x = 0; x < vertices.X; x++)
                if (statics[x, y] >= 1f && !atDam.Contains((x, y)) && water.Surface.Bodies.At(x, y) == null && live[x, y] < 0.5f * statics[x, y])
                    dryRoutes.Add((x, y));
            if (dryRoutes.Count > 0) problems.Add($"{dryRoutes.Count} vertices the drainage says carry the river but the water does not, e.g. {dryRoutes[0]}");

            if (seasons >= 1)
                if (water.Surface.OutflowLastTick < 0.95f * inflow) problems.Add($"only {water.Surface.OutflowLastTick:F2} of {inflow:F2} m3/s leaves the map");

            if (live.Data.Any(v => float.IsNaN(v) || float.IsInfinity(v) || v < 0f)) problems.Add("a discharge is negative or not finite");
            }

            if (problems.Count == 0) continue;
            flagged++;
            if (listAll || flagged <= 5)
                Console.WriteLine($"dam {start}-{end} crest {crest} (across course vertex {i}): " + string.Join("; ", problems));
        }
        Console.WriteLine($"{built} dams, {seasons} seasons after each, from {(settled ? "settled" : "empty")}: {flagged} flagged");
        return flagged == 0 ? 0 : 1;
    }

    static HashSet<(int x, int y)> Wet(FloatMap depth)
    {
        var set = new HashSet<(int x, int y)>();
        var size = depth.Size;
        for (int y = 0; y < size.Y; y++)
        for (int x = 0; x < size.X; x++)
            if (depth[x, y] > 0.001f) set.Add((x, y));
        return set;
    }
}
