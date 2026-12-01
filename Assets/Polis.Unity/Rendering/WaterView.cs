using Polis.Sim.City;
using Polis.Unity.Clock;
using UnityEngine;

namespace Polis.Unity.Rendering
{
    /// <summary>
    /// Shows the water of the MapHost's current map on the same GameObject: rivers, streams and lakes, drawn with the
    /// Polis/Water shader. Rebuilds whenever the host gets a new map, settled or with every lake empty. With a
    /// GameClock on the same GameObject, the water advances a season each time the clock does, and is redrawn; without
    /// one it stays as it started. Add it next to a TerrainView.
    /// </summary>
    [RequireComponent(typeof(MapHost))]
    public sealed class WaterView : MonoBehaviour
    {
        [Tooltip("Start each new map's lakes at their balance level, as if the water had run long enough to settle; off, every lake starts empty and fills as the GameClock runs. Takes effect from the next map.")]
        [SerializeField] private bool startSettled = true;
        [Tooltip("Log the game date, and the average time to advance the water a season and to redraw it, once a second while the clock runs.")]
        [SerializeField] private bool logTimings;

        private MapHost _host;
        private GameClock _clock;
        private MeshFilter _meshFilter;
        // Time spent ticking and redrawing since the last timing log, and how often.
        private readonly System.Diagnostics.Stopwatch _tickTime = new System.Diagnostics.Stopwatch();
        private readonly System.Diagnostics.Stopwatch _drawTime = new System.Diagnostics.Stopwatch();
        private int _ticks, _draws;
        private float _lastLog;

        /// <summary>The water of the current map, or null before the first map.</summary>
        public CityWater Water { get; private set; }

        private void Awake()
        {
            _host = GetComponent<MapHost>();
            _clock = GetComponent<GameClock>();
        }

        private void OnEnable()
        {
            _host.Changed += Rebuild;
            if (_clock != null) _clock.Ticked += Advance;
            if (_host.Current != null) Rebuild(_host.Current);
        }

        private void OnDisable()
        {
            _host.Changed -= Rebuild;
            if (_clock != null) _clock.Ticked -= Advance;
        }

        private void Rebuild(CityMapState state)
        {
            Water = new CityWater(state, startSettled);
            EnsureWaterObject();
            Redraw();
        }

        // Advances the water by the seasons the clock ran, then draws it once.
        private void Advance(int seasons)
        {
            if (Water == null) return;
            _tickTime.Start();
            for (int i = 0; i < seasons; i++) Water.Tick();
            _tickTime.Stop();
            _ticks += seasons;

            _drawTime.Start();
            Redraw();
            _drawTime.Stop();
            _draws++;
            LogTimings();
        }

        private void Redraw()
        {
            // Free the previous mesh so repeated redraws don't leak.
            if (_meshFilter.sharedMesh != null) DestroyObject(_meshFilter.sharedMesh);
            _meshFilter.sharedMesh = WaterMeshBuilder.Build(Water.Map.Heights, Water.SurfaceHeight(), Water.Depth());
        }

        private void LogTimings()
        {
            if (!logTimings || Time.unscaledTime - _lastLog < 1f) return;
            _lastLog = Time.unscaledTime;
            Debug.Log($"Year {_clock.Year}, {_clock.CurrentSeason}: {_ticks} seasons since the last log; " +
                $"{_tickTime.Elapsed.TotalMilliseconds / _ticks:F2} ms a season of water, {_drawTime.Elapsed.TotalMilliseconds / _draws:F1} ms a redraw");
            _tickTime.Reset();
            _drawTime.Reset();
            _ticks = _draws = 0;
        }

        private void EnsureWaterObject()
        {
            if (_meshFilter != null) return;

            var go = new GameObject("Water");
            go.transform.SetParent(transform, false);
            _meshFilter = go.AddComponent<MeshFilter>();
            // A Water material in a Resources folder, if there is one, is used directly so editing it changes the
            // water live; otherwise the shader's defaults. See Resources/Water.shader.
            var material = Resources.Load<Material>("Water") ?? new Material(Shader.Find("Polis/Water"));
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void DestroyObject(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
