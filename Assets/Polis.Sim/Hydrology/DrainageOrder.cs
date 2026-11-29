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
        /// <summary>Every node, each after all the nodes upstream of it.</summary>
        /// <param name="downstream">The node each node's water flows to, or -1 where it leaves the network.</param>
        /// <exception cref="ArgumentException">A node flows to one that does not exist, or water goes round in a circle.</exception>
        public static int[] Of(int[] downstream)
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

            // Start from the nodes nothing flows into, and take each node once all its inflows are in.
            var ready = new Queue<int>();
            for (int i = 0; i < n; i++)
                if (inflows[i] == 0) ready.Enqueue(i);

            var order = new int[n];
            int count = 0;
            while (ready.Count > 0)
            {
                int i = ready.Dequeue();
                order[count++] = i;
                int next = downstream[i];
                if (next >= 0 && --inflows[next] == 0) ready.Enqueue(next);
            }
            if (count < n)
                throw new ArgumentException("Water flows round in a circle, so no node on it comes after all its inflows.", nameof(downstream));
            return order;
        }
    }
}
