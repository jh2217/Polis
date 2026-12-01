using System;
using System.IO;
using System.Linq;
using Polis.Sim;
using Polis.Sim.City;
using Polis.Sim.Grids;

// The scene's map (as GenerationPreview makes it in SampleScene: seed 1, 128 tiles, default settings), its water
// started empty or settled and run for some seasons, with a summary of its lakes, and its ground and water depth
// written as CSVs for Tools/Render/water.py.
//
//   dotnet run -- [seasons] [empty|settled] [output folder]
//
// A template: copy this folder for a new question and rewrite Main.
static class Program
{
    static void Main(string[] args)
    {
        int seasons = args.Length > 0 ? int.Parse(args[0]) : 0;
        bool settled = args.Length <= 1 || args[1] != "empty";
        string output = args.Length > 2 ? args[2] : ".";

        var settings = CityMapSettings.Default;
        settings.Elevation.UseSeed = true;
        settings.Elevation.Seed = 1;
        var map = CityMapGenerator.Generate(new MapSize(128, 128), new SimRng(1), settings);
        var water = new CityWater(map, settled);
        for (int i = 0; i < seasons; i++) water.Tick();

        var bodies = water.Surface.Bodies.All;
        int full = bodies.Count(b => water.Surface.VolumeOf(b) >= b.Capacity);
        int empty = bodies.Count(b => water.Surface.VolumeOf(b) <= 0);
        Console.WriteLine($"{(settled ? "settled" : "from empty")}, after {seasons} seasons: {bodies.Count} lakes, {full} full, " +
            $"{bodies.Count - full - empty} part full, {empty} empty; {water.Surface.OutflowLastTick:F2} m3/s leaving the map");

        var vertices = map.Heights.VertexSize;
        var depth = water.Depth();
        Directory.CreateDirectory(output);
        File.WriteAllLines(Path.Combine(output, "heights.csv"),
            Enumerable.Range(0, vertices.Y).Select(y => string.Join(",", Enumerable.Range(0, vertices.X).Select(x => water.Ground[x, y]))));
        File.WriteAllLines(Path.Combine(output, "depth.csv"),
            Enumerable.Range(0, vertices.Y).Select(y => string.Join(",", Enumerable.Range(0, vertices.X).Select(x => depth[x, y].ToString("F4")))));
        Console.WriteLine($"wrote heights.csv and depth.csv to {Path.GetFullPath(output)}");
    }
}
