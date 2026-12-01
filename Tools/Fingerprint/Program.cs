using System;
using Polis.Sim;
using Polis.Sim.City;
using Polis.Sim.Grids;

// Prints a hash of the heights and discharge of three generated maps (different seeds, sizes and river sides). Run it
// before and after a change that should not alter generation, and compare: any difference means a map changed.
static class Program
{
    static void Main()
    {
        foreach (var (entry, exit, seed, size) in new[]
        {
            (CardinalDirection.West, CardinalDirection.East, 1UL, 128),
            (CardinalDirection.South, CardinalDirection.West, 7UL, 100),
            (CardinalDirection.North, CardinalDirection.East, 3UL, 160),
        })
        {
            var settings = CityMapSettings.Default;
            settings.Elevation.UseSeed = true;
            settings.Elevation.Seed = seed;
            settings.MajorRiver.EntrySide = entry;
            settings.MajorRiver.ExitSide = exit;
            var state = CityMapGenerator.Generate(new MapSize(size, size), new SimRng(seed), settings);

            // FNV-1a over every height and every discharge's bits.
            ulong hash = 1469598103934665603UL;
            foreach (var v in state.Heights.Data) hash = (hash ^ (ulong)v) * 1099511628211UL;
            foreach (var v in state.Discharge.Data) hash = (hash ^ (ulong)BitConverter.SingleToInt32Bits(v)) * 1099511628211UL;
            Console.WriteLine($"{entry}->{exit} seed {seed} size {size}: {hash:X16}");
        }
    }
}
