using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Polis.Sim;
using Polis.Sim.City;
using Polis.Sim.Grids;
using Polis.Sim.Water;

// Checks of the surface water on the scene's map (seed 1, 128 tiles), in its default climate and a semi-arid one
// (500 mm at 16 C) where many lakes settle part full.
//
//   dotnet run -- settled <file>    every lake's settled volume and spill, one per line. Write one before and one
//                                   after a change that should not alter the settled water, and compare the files.
//   dotnet run -- seasons <years>   from empty, seasonal ticks against hourly steps: the largest gap in any lake's
//                                   level at any season's end, whether any season made water, and the time per tick.
//                                   The design doc's "within 5 cm over 30 years" comes from `seasons 30`.
static class Program
{
    private static readonly (string name, float? precipitation, float? temperature)[] Climates =
    {
        ("default", null, null),
        ("semi-arid", 500f, 16f),
    };

    private static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "settled") Settled(args[1]);
        else if (args.Length == 2 && args[0] == "seasons") Seasons(int.Parse(args[1]));
        else Console.WriteLine("usage: settled <file> | seasons <years>");
    }

    private static CityMapState Map(float? precipitation, float? temperature)
    {
        var settings = CityMapSettings.Default;
        settings.Elevation.UseSeed = true;
        settings.Elevation.Seed = 1;
        if (precipitation.HasValue) settings.Climate.AnnualPrecipitation = precipitation.Value;
        if (temperature.HasValue) settings.Climate.SeaLevelTemperature = temperature.Value;
        return CityMapGenerator.Generate(new MapSize(128, 128), new SimRng(1), settings);
    }

    private static SurfaceWater WaterOn(CityMapState map) =>
        new SurfaceWater(map.Heights, map.FilledHeights, map.Flow, map.LocalDischarge, map.Precipitation, map.Temperature, CityScale.Grid);

    private static void Settled(string file)
    {
        var lines = new List<string>();
        foreach (var (_, precipitation, temperature) in Climates)
        {
            var water = WaterOn(Map(precipitation, temperature));
            water.StartAtBalance();
            foreach (var body in water.Bodies.All) lines.Add($"{water.VolumeOf(body):R} {water.SpillOf(body):R}");
            lines.Add($"outflow {water.OutflowLastTick:R}");
        }
        File.WriteAllLines(file, lines);
        Console.WriteLine($"wrote {lines.Count} lines to {Path.GetFullPath(file)}");
    }

    private static void Seasons(int years)
    {
        // About an hour: a season is 2191.5 hours.
        const int StepsPerSeason = 2191;
        foreach (var (name, precipitation, temperature) in Climates)
        {
            var map = Map(precipitation, temperature);
            var seasonal = WaterOn(map);
            var hourly = WaterOn(map);
            var bodies = seasonal.Bodies.All;
            double sources = map.LocalDischarge.Data.Sum(q => (double)q);
            double largestGap = 0, mostMade = double.NegativeInfinity;
            var seasonalTime = new Stopwatch();
            var hourlyTime = new Stopwatch();

            for (int season = 1; season <= years * 4; season++)
            {
                double before = seasonal.StoredVolume + seasonal.ReleasedVolume;
                seasonalTime.Start();
                seasonal.Tick();
                seasonalTime.Stop();
                hourlyTime.Start();
                for (int step = 0; step < StepsPerSeason; step++) hourly.Advance(SurfaceWater.TickSeconds / StepsPerSeason);
                hourlyTime.Stop();

                // What the lakes gained and what left the map, less what the sources gave: evaporation only takes, so
                // this is never above 0 unless water was made.
                double gained = seasonal.StoredVolume + seasonal.ReleasedVolume - before;
                mostMade = Math.Max(mostMade, gained + (seasonal.OutflowLastTick - sources) * SurfaceWater.TickSeconds);
                foreach (var body in bodies)
                    largestGap = Math.Max(largestGap, Math.Abs(seasonal.LevelOf(body) - hourly.LevelOf(hourly.Bodies.All[body.Id])));
            }

            int full = bodies.Count(b => seasonal.VolumeOf(b) >= b.Capacity), empty = bodies.Count(b => seasonal.VolumeOf(b) <= 0);
            Console.WriteLine($"{name}: {bodies.Count} lakes ({full} full, {empty} empty after {years} years); " +
                $"largest level gap to hourly steps at any season's end {largestGap:F3} m; " +
                $"most water made in a season {Math.Max(0, mostMade):E2} m3; " +
                $"ms a tick: seasonal {seasonalTime.Elapsed.TotalMilliseconds / (years * 4):F3}, hourly {hourlyTime.Elapsed.TotalMilliseconds / (years * 4 * StepsPerSeason):F4}");
        }
    }
}
