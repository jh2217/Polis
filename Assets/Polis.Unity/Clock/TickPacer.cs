using System;

namespace Polis.Unity.Clock
{
    /// <summary>
    /// Turns real time into whole game ticks at a pace, carrying the fraction of a tick left over from one frame to the
    /// next, so the game runs at the same speed whatever the frame rate. A frame gets every tick it is owed; how many
    /// that can be is bounded by the longest frame time the caller passes in (Unity clamps Time.deltaTime to
    /// Time.maximumDeltaTime).
    /// </summary>
    public sealed class TickPacer
    {
        // Real seconds since the last tick, carried to the next frame.
        private double _carried;

        /// <summary>
        /// The whole ticks due after realSeconds more of real time, at secondsPerTick real seconds a tick; 0 pauses,
        /// giving none and carrying nothing over.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">realSeconds or secondsPerTick is negative, infinite or not a number, or the time owes more ticks than an int holds.</exception>
        public int Advance(float realSeconds, float secondsPerTick)
        {
            if (!(realSeconds >= 0) || float.IsInfinity(realSeconds))
                throw new ArgumentOutOfRangeException(nameof(realSeconds), realSeconds, "A finite time of at least 0 s.");
            if (!(secondsPerTick >= 0) || float.IsInfinity(secondsPerTick))
                throw new ArgumentOutOfRangeException(nameof(secondsPerTick), secondsPerTick, "A finite pace of at least 0 s a tick.");

            if (secondsPerTick == 0)
            {
                _carried = 0;
                return 0;
            }
            double due = Math.Floor((_carried + realSeconds) / secondsPerTick);
            if (due > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(realSeconds), realSeconds, "More ticks than an int holds at this pace.");
            _carried += realSeconds - due * secondsPerTick;
            return (int)due;
        }

        /// <summary>Forgets the fraction of a tick carried over, as for a new game.</summary>
        public void Reset() => _carried = 0;
    }
}
