using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Polis.Sim.Tests")]
// The city map's pipeline runs the shared generators, which are internal.
[assembly: InternalsVisibleTo("Polis.Sim.City")]
[assembly: InternalsVisibleTo("Polis.Sim.City.Tests")]
