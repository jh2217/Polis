using System;

namespace Polis.Sim.Water
{
    /// <summary>
    /// A gate or sluice: a water transfer through or around a dam, from its inlet, a vertex in a water body, to its
    /// outlet, a vertex outside that body. It lets out only the water standing above both its sill and the water or
    /// ground at its outlet; one whose inlet lies in no water body passes nothing. Its sill and MaxDischarge can be
    /// changed at any time; the water follows from the next tick.
    /// </summary>
    internal sealed class Gate : WaterTransfer
    {
        /// <summary>The height of the gate's sill, in height steps: no water below it passes. At least 0.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Set below 0.</exception>
        public new int Sill
        {
            get => base.Sill;
            set => base.Sill = CheckedSill(value);
        }

        /// <exception cref="ArgumentException">inlet and outlet are the same vertex.</exception>
        /// <exception cref="ArgumentOutOfRangeException">sill or maxDischarge is out of range, as for Sill and MaxDischarge.</exception>
        public Gate((int x, int y) inlet, (int x, int y) outlet, int sill, float maxDischarge)
            : base(inlet, outlet, sill, maxDischarge)
        {
        }
    }
}
