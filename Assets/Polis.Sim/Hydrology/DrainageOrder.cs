using System;
using System.Collections.Generic;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// An order in which to visit the nodes of a drainage network (vertices, and anything else water passes through)
    /// so that every node comes after all the nodes that flow into it. Kahn's algorithm: linear time, and no recursion
    /// however long the rivers are.
    /// </summary>
    internal static class DrainageOrder
    {
        private static readonly (int from, int to)[] NoLinks = new (int from, int to)[0];

        /// <summary>Every node, each after all the nodes upstream of it.</summary>
        /// <param name="downstream">The node each node's water flows to, or -1 where it leaves the network.</param>
        /// <exception cref="ArgumentException">A node flows to one that does not exist, or water goes round in a circle.</exception>
        public static int[] Of(int[] downstream)
        {
            if (!TryOf(downstream, NoLinks, out int[] order))
                throw new ArgumentException("Water flows round in a circle, so no node on it comes after all its inflows.", nameof(downstream));
            return order;
        }

        /// <summary>
        /// Every node, each after all the nodes upstream of it, where besides its downstream node a node can also send
        /// water along links (such as a water transfer, from a water body to its outlet); false if the water then goes round in a
        /// circle, and order is null.
        /// </summary>
        /// <param name="downstream">The node each node's water flows to, or -1 where it leaves the network.</param>
        /// <param name="links">Further flows, each from one node to another.</param>
        /// <exception cref="ArgumentException">A flow or link leads to or from a node that does not exist.</exception>
        public static bool TryOf(int[] downstream, IReadOnlyList<(int from, int to)> links, out int[] order)
        {
            int n = downstream.Length;
            var inflows = new int[n];
            for (int i = 0; i < n; i++)
            {
                int next = downstream[i];
                if (next < -1 || next >= n)
                    throw new ArgumentException($"Node {i} flows to {next}, which is not a node.", nameof(downstream));
                if (next >= 0) inflows[next]++;
            }

            // Each node's links as a chain through linkNext, starting at linkHead; -1 ends it.
            int[] linkHead = null, linkNext = null;
            if (links.Count > 0)
            {
                linkHead = new int[n];
                linkNext = new int[links.Count];
                for (int i = 0; i < n; i++) linkHead[i] = -1;
                for (int l = 0; l < links.Count; l++)
                {
                    var (from, to) = links[l];
                    if (from < 0 || from >= n || to < 0 || to >= n)
                        throw new ArgumentException($"A link from {from} to {to} leads to or from a node that does not exist.", nameof(links));
                    inflows[to]++;
                    linkNext[l] = linkHead[from];
                    linkHead[from] = l;
                }
            }

            // Start from the nodes nothing flows into, and take each node once all its inflows are in.
            var ready = new Queue<int>();
            for (int i = 0; i < n; i++)
                if (inflows[i] == 0) ready.Enqueue(i);

            order = new int[n];
            int count = 0;
            while (ready.Count > 0)
            {
                int i = ready.Dequeue();
                order[count++] = i;
                int next = downstream[i];
                if (next >= 0 && --inflows[next] == 0) ready.Enqueue(next);
                if (linkHead == null) continue;
                for (int l = linkHead[i]; l >= 0; l = linkNext[l])
                    if (--inflows[links[l].to] == 0) ready.Enqueue(links[l].to);
            }
            if (count < n)
            {
                order = null;
                return false;
            }
            return true;
        }
    }
}
