using Polis.Sim.City;
using UnityEngine;

namespace Polis.Unity.Rendering
{
    /// <summary>
    /// Shows the host's water on the same GameObject: rivers, streams and lakes, drawn with the Polis/Water shader over
    /// the host's ground (the terrain with the player's edits). Redraws whenever the host gets a new map, its ground
    /// changes, or its water advances, which the GameClock on the same GameObject does a season at a time; without one
    /// the water stays as it started. Add it next to a TerrainView.
    /// </summary>
    [RequireComponent(typeof(MapHost))]
    public sealed class WaterView : MonoBehaviour
    {
        [Tooltip("Log the average time to advance the water a season and to redraw it, once a second while the clock runs.")]
        [SerializeField] private bool logTimings;

        private MapHost _host;
        private MeshFilter _meshFilter;
        // Time spent redrawing since the last timing log, and how often; the seasons advanced and the time that took.
        private readonly System.Diagnostics.Stopwatch _drawTime = new System.Diagnostics.Stopwatch();
        private int _draws, _seasons;
        private double _advanceMilliseconds;
        private float _lastLog;

        private void Awake() => _host = GetComponent<MapHost>();

        private void OnEnable()
        {
            _host.MapReplaced += OnMapReplaced;
            _host.GroundEdited += Redraw;
            _host.Advanced += OnAdvanced;
            if (_host.Current != null) Redraw();
        }

        private void OnDisable()
        {
            _host.MapReplaced -= OnMapReplaced;
            _host.GroundEdited -= Redraw;
            _host.Advanced -= OnAdvanced;
        }

        private void OnMapReplaced(CityMapState state) => Redraw();

        private void OnAdvanced(int seasons)
        {
            _seasons += seasons;
            _advanceMilliseconds += _host.LastAdvanceMilliseconds;
            _drawTime.Start();
            Redraw();
            _drawTime.Stop();
            _draws++;
            LogTimings();
        }

        private void Redraw()
        {
            var water = _host.Water;
            EnsureWaterObject();
            // Free the previous mesh so repeated redraws don't leak.
            if (_meshFilter.sharedMesh != null) DestroyObject(_meshFilter.sharedMesh);
            _meshFilter.sharedMesh = WaterMeshBuilder.Build(water.Ground, water.SurfaceHeight(), water.Depth());
        }

        private void LogTimings()
        {
            if (!logTimings || Time.unscaledTime - _lastLog < 1f) return;
            _lastLog = Time.unscaledTime;
            Debug.Log($"{_seasons} seasons since the last log; " +
                $"{_advanceMilliseconds / _seasons:F2} ms a season of water, {_drawTime.Elapsed.TotalMilliseconds / _draws:F1} ms a redraw");
            _drawTime.Reset();
            _draws = _seasons = 0;
            _advanceMilliseconds = 0;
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
