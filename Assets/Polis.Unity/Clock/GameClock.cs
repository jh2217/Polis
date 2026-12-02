using System;
using Polis.Sim.City;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Polis.Unity.Clock
{
    /// <summary>
    /// The game's clock: while playing, it advances game time a season at a time, at the pace set here. The seasons due
    /// each frame advance the MapHost's water (MapHost.Advance) and are announced (Ticked) to anything else that
    /// advances with them. It starts again from the first spring whenever the MapHost on the same GameObject gets a new
    /// map, and stands still without one.
    /// The pause key pauses and resumes it; while paused, the step key advances it one season at a time.
    /// </summary>
    [RequireComponent(typeof(MapHost))]
    public sealed class GameClock : MonoBehaviour
    {
        /// <summary>The seasons of a game year, in order from the first.</summary>
        public enum Season { Spring, Summer, Autumn, Winter }

        [Tooltip("Real seconds each game season lasts; 0 pauses the game. Four seasons make a game year.")]
        [SerializeField, Min(0f)] private float secondsPerSeason = 2f;
        [Tooltip("The most seasons one frame advances; a frame owing more drops the rest, so the game never races to catch up after a slow frame.")]
        [SerializeField, Min(1)] private int maxSeasonsPerFrame = 4;
        [Tooltip("Stops the clock; the step key still advances it one season at a time.")]
        [SerializeField] private bool paused;
        [SerializeField] private Key pauseKey = Key.Space;
        [SerializeField] private Key stepKey = Key.Period;

        private MapHost _host;
        private TickPacer _pacer;
        // Real time of the last warning about falling behind, so it shows at most once a second.
        private float _lastWarning = float.NegativeInfinity;

        /// <summary>Raised each frame that game time advances, with the seasons it advanced by (at least 1).</summary>
        public event Action<int> Ticked;

        /// <summary>The seasons since the current map was set; 0 in its first spring.</summary>
        public int SeasonsElapsed { get; private set; }

        /// <summary>The current game year, from 1.</summary>
        public int Year => SeasonsElapsed / 4 + 1;

        /// <summary>The season of the current game year.</summary>
        public Season CurrentSeason => (Season)(SeasonsElapsed % 4);

        /// <summary>Whether the clock is stopped; while it is, only the step key advances it.</summary>
        public bool Paused
        {
            get => paused;
            set => paused = value;
        }

        private void Awake()
        {
            _host = GetComponent<MapHost>();
            _pacer = new TickPacer(maxSeasonsPerFrame);
        }

        private void OnEnable() => _host.Changed += Restart;

        private void OnDisable() => _host.Changed -= Restart;

        private void Update()
        {
            if (_host.Current == null) return;
            if (_pacer.MaxTicksPerFrame != maxSeasonsPerFrame) _pacer = new TickPacer(maxSeasonsPerFrame);

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[pauseKey].wasPressedThisFrame)
            {
                paused = !paused;
                Debug.Log($"GameClock {(paused ? "paused" : "resumed")} in year {Year}, {CurrentSeason}.");
            }
            if (paused)
            {
                // The pacer is not advanced, so the fraction of a season it carries waits for the resume.
                if (keyboard == null || !keyboard[stepKey].wasPressedThisFrame) return;
                SeasonsElapsed++;
                Debug.Log($"GameClock stepped to year {Year}, {CurrentSeason}.");
                Advance(1);
                return;
            }
            int due = _pacer.Advance(Time.deltaTime, secondsPerSeason);
            if (_pacer.FellBehind && Time.unscaledTime - _lastWarning >= 1f)
            {
                _lastWarning = Time.unscaledTime;
                Debug.LogWarning($"GameClock fell behind: a frame owed more than {maxSeasonsPerFrame} seasons and dropped the rest. Lengthen the seconds per season.");
            }
            if (due == 0) return;
            SeasonsElapsed += due;
            Advance(due);
        }

        // The water advances before anything else hears of the seasons, so whatever reads it then finds it up to date.
        private void Advance(int seasons)
        {
            _host.Advance(seasons);
            Ticked?.Invoke(seasons);
        }

        private void Restart(CityMapState state)
        {
            SeasonsElapsed = 0;
            _pacer.Reset();
        }
    }
}
