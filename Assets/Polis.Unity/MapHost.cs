using System;
using System.Diagnostics;
using Polis.Sim;
using Polis.Sim.City;
using UnityEngine;

namespace Polis.Unity
{
    /// <summary>
    /// Holds the current map and its water, and announces when either changes. Its transform is the map's world origin.
    /// A producer calls Set; consumers read Current and Water when they enable and subscribe to the events for later
    /// changes. The clock advances the water through Advance, so every view reads the water after it has ticked.
    /// </summary>
    public sealed class MapHost : MonoBehaviour
    {
        [Tooltip("Start each new map's lakes at their balance level, as if the water had run long enough to settle; off, every lake starts empty and fills as the GameClock runs. Takes effect from the next map.")]
        [SerializeField] private bool startSettled = true;

        private readonly Stopwatch _advanceTime = new Stopwatch();
        private CityWater _watched;

        /// <summary>The current map, or null before the first one is set.</summary>
        public CityMapState Current { get; private set; }

        /// <summary>The water of the current map, or null before the first one is set.</summary>
        public CityWater Water { get; private set; }

        /// <summary>How long the last Advance took to tick the water, in milliseconds; 0 before the first.</summary>
        public double LastAdvanceMilliseconds { get; private set; }

        /// <summary>Raised after Current and Water are replaced by a new map, whose water starts again.</summary>
        public event Action<CityMapState> MapReplaced;

        /// <summary>Raised after the water has advanced, with the seasons it advanced by (at least 1).</summary>
        public event Action<int> Advanced;

        /// <summary>Raised after an edit changed the ground of the current map and the water was brought up to date with it.</summary>
        public event Action GroundEdited;

        /// <summary>Makes state the current map, gives it new water (settled or empty as set in the inspector) and raises MapReplaced.</summary>
        public void Set(CityMapState state)
        {
            if (_watched != null) _watched.Recomputed -= OnRecomputed;
            Current = state;
            Water = new CityWater(state, startSettled);
            _watched = Water;
            _watched.Recomputed += OnRecomputed;
            MapReplaced?.Invoke(state);
        }

        /// <summary>Advances the water by the given number of seasons and raises Advanced; does nothing without a map.</summary>
        public void Advance(int seasons)
        {
            if (Water == null || seasons <= 0) return;
            _advanceTime.Restart();
            for (int i = 0; i < seasons; i++) Water.Tick();
            _advanceTime.Stop();
            LastAdvanceMilliseconds = _advanceTime.Elapsed.TotalMilliseconds;
            Advanced?.Invoke(seasons);
        }

        /// <summary>World-space bounds of a map placed at this host's origin, with heights scaled to world units.</summary>
        public Bounds BoundsOf(CityMapState state)
        {
            var size = TerrainSpace.Position(state.Size.X, state.Size.Y, Mathf.Max(1, state.MaxHeight));
            return new Bounds(transform.position + size * 0.5f, size);
        }

        private void OnRecomputed() => GroundEdited?.Invoke();
    }
}
