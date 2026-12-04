using System;
using System.Collections.Generic;

namespace Polis.Sim.Water
{
    /// <summary>
    /// A water transfer along a walled channel, such as a canal, along a route of vertices from its inlet (the first) to its
    /// outlet (the last). Unlike a gate, its inlet may lie on a stream, where it takes up to its MaxDischarge of what is
    /// passing; the ground where it ends does not hold it back, only a water body there standing above its sill; and a
    /// water body its route meets on the way takes its water (DeliveryIndex). Its sill is the bed at its inlet.
    /// </summary>
    internal sealed class Channel : WaterTransfer
    {
        /// <summary>The vertices from inlet to outlet, each a tile side from the last.</summary>
        public IReadOnlyList<(int x, int y)> Route { get; }

        /// <summary>The bed at each vertex of Route, in height steps.</summary>
        public IReadOnlyList<int> Beds { get; }

        public override IEnumerable<(int x, int y)> Vertices => Route;

        public override bool DrawsFromStreams => true;

        public override bool HeldBackByGround => false;

        /// <exception cref="ArgumentException">The route is shorter than two vertices, differs in length from the beds, or starts where it ends.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The first bed or maxDischarge is out of range, as for Sill and MaxDischarge.</exception>
        public Channel(IReadOnlyList<(int x, int y)> route, IReadOnlyList<int> beds, float maxDischarge)
            : base(End(route, beds, 0), End(route, beds, route.Count - 1), beds[0], maxDischarge)
        {
            Route = route;
            Beds = beds;
        }

        public override (int x, int y) OutletAmong(WaterBodies bodies) => Route[DeliveryIndex(bodies)];

        /// <summary>
        /// Where on its Route the channel gives up its water among these water bodies: the first vertex, once it has left
        /// any body its inlet lies in, whose body overflows above the bed there; otherwise the last. A raised bed clear of
        /// a body's overflow level passes over it.
        /// </summary>
        public int DeliveryIndex(WaterBodies bodies)
        {
            var source = bodies.At(Inlet.x, Inlet.y);
            bool inSource = source != null;
            for (int i = 1; i < Route.Count; i++)
            {
                var body = bodies.At(Route[i].x, Route[i].y);
                inSource = inSource && body == source;
                if (!inSource && body != null && body.SpillLevel > Beds[i]) return i;
            }
            return Route.Count - 1;
        }

        // The route's vertex at `index`, once the route and beds are known to fit each other: the base constructor needs
        // the ends before this one's body runs.
        private static (int x, int y) End(IReadOnlyList<(int x, int y)> route, IReadOnlyList<int> beds, int index)
        {
            if (route.Count < 2 || beds.Count != route.Count)
                throw new ArgumentException("A channel has at least two vertices, and a bed at each.", nameof(route));
            return route[index];
        }
    }
}
