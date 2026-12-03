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
    /// map, and stands still without one. A slow frame advances every season it owes, up to Time.maximumDeltaTime (a third
    /// of a second by default) divided by the seconds per season, since Unity limits how long a frame's delta time can be.
    /// The pause key pauses and resumes it; while paused, the step key advances it one season at a time. A tool can also
    /// hold it (Hold), as the build modes do while the player places things: it then stands still whatever the pause key
    /// says, and goes on as it was when every hold is released (Release).
    /// </summary>
    [RequireComponent(typeof(MapHost))]
    public sealed class GameClock : MonoBehaviour
    {
        /// <summary>The seasons of a game year, in order from the first.</summary>
        public enum Season { Spring, Summer, Autumn, Winter }

        [Tooltip("Real seconds each game season lasts; 0 pauses the game. Four seasons make a game year.")]
        [SerializeField, Min(0f)] private float secondsPerSeason = 2f;
        [Tooltip("Stops the clock; the step key still advances it one season at a time.")]
        [SerializeField] private bool paused;
        [SerializeField] private Key pauseKey = Key.Space;
        [SerializeField] private Key stepKey = Key.Period;

        private MapHost _host;
        private int _holds;
        private readonly TickPacer _pacer = new TickPacer();

        /// <summary>Raised each frame that game time advances, with the seasons it advanced by (at least 1).</summary>
        public event Action<int> Ticked;

        /// <summary>The seasons since the current map was set; 0 in its first spring.</summary>
        public int SeasonsElapsed { get; private set; }

        /// <summary>The current game year, from 1.</summary>
        public int Year => SeasonsElapsed / 4 + 1;

        /// <summary>The season of the current game year.</summary>
        public Season CurrentSeason => (Season)(SeasonsElapsed % 4);

        /// <summary>
        /// Whether the clock is stopped, by the pause key or by a hold; while it is, only the step key advances it. Setting
        /// it pauses or resumes it, what the pause key does; a hold stops it whichever is set.
        /// </summary>
        public bool Paused
        {
            get => paused || _holds > 0;
            set => paused = value;
        }

        private void Awake() => _host = GetComponent<MapHost>();

        private void OnEnable() => _host.MapReplaced += Restart;

        private void OnDisable() => _host.MapReplaced -= Restart;

        private void Update()
        {
            if (_host.Current == null) return;

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[pauseKey].wasPressedThisFrame)
            {
                paused = !paused;
                Debug.Log($"GameClock {(paused ? "paused" : "resumed")} in year {Year}, {CurrentSeason}.");
            }
            if (Paused)
            {
                // The pacer is not advanced, so the fraction of a season it carries waits for the resume.
                if (keyboard == null || !keyboard[stepKey].wasPressedThisFrame) return;
                SeasonsElapsed++;
                Debug.Log($"GameClock stepped to year {Year}, {CurrentSeason}.");
                Advance(1);
                return;
            }
            int due = _pacer.Advance(Time.deltaTime, secondsPerSeason);
            if (due == 0) return;
            SeasonsElapsed += due;
            Advance(due);
        }

        /// <summary>Stops the clock until the matching Release, on top of any pause; holds add up, so two tools holding it need both to release it.</summary>
        public void Hold() => _holds++;

        /// <summary>Ends one Hold; the clock goes on if nothing else holds it and it is not paused. Does nothing with no hold standing.</summary>
        public void Release() => _holds = Math.Max(0, _holds - 1);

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
