using System;

namespace Polis.Unity.Clock
{
    /// <summary>
    /// Turns real time into whole game ticks at a pace, carrying the fraction of a tick left over from one frame to the
    /// next, so the game runs at the same speed whatever the frame rate. A frame owing more than MaxTicksPerFrame gets
    /// that many and the rest is dropped, so one slow frame never leaves the game trying to catch up.
    /// </summary>
    public sealed class TickPacer
    {
        // Real seconds since the last tick, carried to the next frame.
        private double _carried;

        /// <summary>The most ticks one frame gets, at least 1.</summary>
        public int MaxTicksPerFrame { get; }

        /// <summary>Whether the last Advance owed more ticks than MaxTicksPerFrame and dropped the rest.</summary>
        public bool FellBehind { get; private set; }

        /// <exception cref="ArgumentOutOfRangeException">maxTicksPerFrame is less than 1.</exception>
        public TickPacer(int maxTicksPerFrame)
        {
            if (maxTicksPerFrame < 1)
                throw new ArgumentOutOfRangeException(nameof(maxTicksPerFrame), maxTicksPerFrame, "At least 1 tick a frame.");
            MaxTicksPerFrame = maxTicksPerFrame;
        }

        /// <summary>
        /// The whole ticks due after realSeconds more of real time, at secondsPerTick real seconds a tick; 0 pauses,
        /// giving none and carrying nothing over.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">realSeconds or secondsPerTick is negative, infinite or not a number.</exception>
        public int Advance(float realSeconds, float secondsPerTick)
        {
            if (!(realSeconds >= 0) || float.IsInfinity(realSeconds))
                throw new ArgumentOutOfRangeException(nameof(realSeconds), realSeconds, "A finite time of at least 0 s.");
            if (!(secondsPerTick >= 0) || float.IsInfinity(secondsPerTick))
                throw new ArgumentOutOfRangeException(nameof(secondsPerTick), secondsPerTick, "A finite pace of at least 0 s a tick.");

            FellBehind = false;
            if (secondsPerTick == 0)
            {
                _carried = 0;
                return 0;
            }
            _carried += realSeconds;
            double due = Math.Floor(_carried / secondsPerTick);
            if (due > MaxTicksPerFrame)
            {
                FellBehind = true;
                _carried = 0;
                return MaxTicksPerFrame;
            }
            _carried -= due * secondsPerTick;
            return (int)due;
        }

        /// <summary>Forgets the fraction of a tick carried over, as for a new game.</summary>
        public void Reset()
        {
            _carried = 0;
            FellBehind = false;
        }
    }
}
