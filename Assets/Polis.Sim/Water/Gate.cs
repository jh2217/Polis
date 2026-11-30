using System;

namespace Polis.Sim.Water
{
    /// <summary>
    /// A gate or sluice: a passage through or around a dam, from its inlet, a vertex in a water body, to its outlet, a
    /// vertex outside that body. Over each water tick it lets the body's water out at up to its rate, a mean over the
    /// tick, but only the water standing above both its sill and the water at its outlet, so it never drains the body
    /// below either and never pushes water uphill. Water passes one way only, from inlet to outlet, and flows on from
    /// the outlet within the same tick. Its sill and rate can be changed at any time; the water follows from the next tick.
    /// </summary>
    internal sealed class Gate
    {
        private int _sill;
        private float _rate;

        /// <summary>The vertex the water enters by, in a water body; a gate whose inlet lies in no body passes nothing.</summary>
        public (int x, int y) Inlet { get; }

        /// <summary>The vertex the water leaves by, where it flows on along the drainage network.</summary>
        public (int x, int y) Outlet { get; }

        /// <summary>The height of the gate's sill, in height steps: no water below it passes. At least 0.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Set below 0.</exception>
        public int Sill
        {
            get => _sill;
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), value, "A sill of at least 0 height steps.");
                _sill = value;
            }
        }

        /// <summary>The most water the gate passes, in m3/s; 0 when closed.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Set below 0, infinite or not a number.</exception>
        public float Rate
        {
            get => _rate;
            set
            {
                if (!(value >= 0) || float.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "A finite rate of at least 0 m3/s.");
                _rate = value;
            }
        }

        /// <exception cref="ArgumentException">inlet and outlet are the same vertex.</exception>
        /// <exception cref="ArgumentOutOfRangeException">sill or rate is out of range, as for Sill and Rate.</exception>
        public Gate((int x, int y) inlet, (int x, int y) outlet, int sill, float rate)
        {
            if (inlet == outlet) throw new ArgumentException("The inlet and the outlet are the same vertex.", nameof(outlet));
            Inlet = inlet;
            Outlet = outlet;
            Sill = sill;
            Rate = rate;
        }
    }
}
