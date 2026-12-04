using System;
using System.Collections.Generic;

namespace Polis.Sim.Water
{
    /// <summary>
    /// Something built that moves water from one vertex (its inlet) to another (its outlet): a Gate or a Channel. Over
    /// each water tick it takes up to MaxDischarge, a mean over the tick, from the water body at its inlet, never the
    /// water below its sill or below the water at its outlet, so water never goes uphill. Water passes one way only and
    /// flows on from the outlet within the same tick. MaxDischarge can be changed at any time; the water follows from the
    /// next tick.
    /// </summary>
    internal abstract class WaterTransfer
    {
        private float _maxDischarge;

        /// <summary>The vertex the water is taken from.</summary>
        public (int x, int y) Inlet { get; }

        /// <summary>The vertex the water is given out at, where it flows on along the drainage network; OutletAmong says where it comes out in fact.</summary>
        public (int x, int y) Outlet { get; }

        /// <summary>The height of the sill, in height steps: no water below it passes. At least 0.</summary>
        public int Sill { get; private protected set; }

        /// <summary>The most water it takes, in m3/s; 0 when shut.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Set below 0, infinite or not a number.</exception>
        public float MaxDischarge
        {
            get => _maxDischarge;
            set
            {
                if (!(value >= 0) || float.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "A finite discharge of at least 0 m3/s.");
                _maxDischarge = value;
            }
        }

        /// <summary>Every vertex it reaches, all of which lie on its map.</summary>
        public virtual IEnumerable<(int x, int y)> Vertices => new[] { Inlet, Outlet };

        /// <summary>Whether it can take water from a stream, where its inlet lies in no water body.</summary>
        public virtual bool DrawsFromStreams => false;

        /// <summary>Whether the ground where the water comes out holds it back, where no water body lies there.</summary>
        public virtual bool HeldBackByGround => true;

        /// <exception cref="ArgumentException">inlet and outlet are the same vertex.</exception>
        /// <exception cref="ArgumentOutOfRangeException">sill or maxDischarge is out of range, as for Sill and MaxDischarge.</exception>
        protected WaterTransfer((int x, int y) inlet, (int x, int y) outlet, int sill, float maxDischarge)
        {
            if (inlet == outlet) throw new ArgumentException("The inlet and the outlet are the same vertex.", nameof(outlet));
            Inlet = inlet;
            Outlet = outlet;
            Sill = CheckedSill(sill);
            MaxDischarge = maxDischarge;
        }

        /// <summary>The vertex where the water comes out, among these water bodies.</summary>
        public virtual (int x, int y) OutletAmong(WaterBodies bodies) => Outlet;

        /// <summary>sill itself, if it is a valid sill height.</summary>
        /// <exception cref="ArgumentOutOfRangeException">sill is below 0.</exception>
        private protected static int CheckedSill(int sill)
        {
            if (sill < 0) throw new ArgumentOutOfRangeException(nameof(sill), sill, "A sill of at least 0 height steps.");
            return sill;
        }
    }
}
