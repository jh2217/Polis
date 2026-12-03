using Polis.Sim;
using Polis.Sim.City;
using Polis.Sim.Grids;
using UnityEngine;
using UnityEngine.Serialization;

namespace Polis.Unity.Rendering
{
    /// <summary>
    /// Shows the MapHost's current map on the same GameObject: a terrain mesh colored by a selectable field,
    /// with an optional grid overlay. The mesh and the elevation, depression, discharge and stream fields follow the
    /// host's water (the ground with the player's edits, and the water flowing on it); the other fields are the map as
    /// generated. Rebuilds whenever the host gets a new map or its ground changes, and recolors the discharge and
    /// stream fields as the water advances.
    /// </summary>
    [RequireComponent(typeof(MapHost))]
    public sealed class TerrainView : MonoBehaviour
    {
        /// <summary>The field the terrain is colored by.</summary>
        public enum DebugField
        {
            Elevation,
            Flatness,
            Temperature,
            Precipitation,
            SurfaceHumidity,
            Depressions,
            Discharge,
            Streams,
            RockHardness,
        }

        [Tooltip("Which field colors the terrain. Changing it recolors the current map without regenerating.")]
        [SerializeField] private DebugField shownField = DebugField.Elevation;
        [Tooltip("Elevation colors: low = lowest ground, high = highest.")]
        [SerializeField] private Ramp elevationColors = new Ramp(new Color(0.05f, 0.1f, 0.4f), new Color(0.2f, 0.65f, 0.25f), Color.white);
        [Tooltip("Flatness colors: low = rough terrain, high = flat terrain.")]
        [SerializeField] private Ramp flatnessColors = new Ramp(new Color(0.3f, 0.22f, 0.2f), new Color(0.75f, 0.65f, 0.4f), new Color(0.85f, 0.95f, 0.7f));
        [Tooltip("Temperature colors: low = coldest of the range below, high = hottest.")]
        [SerializeField] private Ramp temperatureColors = new Ramp(new Color(0.25f, 0.4f, 0.9f), new Color(0.95f, 0.9f, 0.4f), new Color(0.85f, 0.2f, 0.1f));
        [Tooltip("Temperatures in degrees C shown as the lowest and highest temperature color.")]
        [SerializeField] private Vector2 temperatureRange = new Vector2(-10f, 30f);
        [Tooltip("Precipitation colors: low = dry, high = wet.")]
        [SerializeField] private Ramp precipitationColors = new Ramp(new Color(0.85f, 0.7f, 0.4f), new Color(0.4f, 0.7f, 0.35f), new Color(0.1f, 0.35f, 0.75f));
        [Tooltip("Precipitation in mm per year shown as the lowest and highest precipitation color.")]
        [SerializeField] private Vector2 precipitationRange = new Vector2(0f, 3000f);
        [Tooltip("Depression colors: low = ground that drains, high = deepest standing water if every depression filled into a lake.")]
        [SerializeField] private Ramp depressionColors = new Ramp(new Color(0.85f, 0.85f, 0.8f), new Color(0.4f, 0.7f, 0.9f), new Color(0.05f, 0.2f, 0.6f));
        [Tooltip("Depression depth in height steps shown as the lowest and highest depression color.")]
        [SerializeField] private Vector2 depressionRange = new Vector2(0f, 10f);
        [Tooltip("Discharge colors: low = land nothing drains through, high = the largest rivers.")]
        [SerializeField] private Ramp dischargeColors = new Ramp(new Color(0.85f, 0.82f, 0.72f), new Color(0.35f, 0.65f, 0.85f), new Color(0.05f, 0.15f, 0.55f));
        [Tooltip("Discharge in cubic metres per second shown as the lowest and highest discharge color, on a logarithmic scale.")]
        [SerializeField] private Vector2 dischargeRange = new Vector2(1e-6f, 1f);
        [Tooltip("Stream colors: low = no stream, high = the widest stream within the range below.")]
        [FormerlySerializedAs("riverColors")]
        [SerializeField] private Ramp streamColors = new Ramp(new Color(0.85f, 0.82f, 0.72f), new Color(0.3f, 0.6f, 0.9f), new Color(0.05f, 0.15f, 0.55f));
        [Tooltip("Stream width in metres shown as the lowest and highest stream color.")]
        [FormerlySerializedAs("riverWidthRange")]
        [SerializeField] private Vector2 streamWidthRange = new Vector2(0f, 2f);
        [Tooltip("Surface humidity colors: low = dry air at ground level, high = saturated (fog).")]
        [SerializeField] private Ramp surfaceHumidityColors = new Ramp(new Color(0.9f, 0.75f, 0.45f), new Color(0.55f, 0.8f, 0.7f), new Color(0.85f, 0.9f, 1f));
        [Tooltip("Rock hardness colors: low = soft ground, high = hard rock.")]
        [SerializeField] private Ramp rockHardnessColors = new Ramp(new Color(0.75f, 0.6f, 0.4f), new Color(0.6f, 0.58f, 0.55f), new Color(0.3f, 0.3f, 0.35f));
        [Tooltip("Outline every tile on the terrain. Toggle at runtime from the inspector.")]
        [SerializeField] private bool showGrid = true;

        private MapHost _host;
        private MeshFilter _meshFilter;
        private MeshCollider _collider;
        private Material _material;
        private MeshFilter _gridFilter;
        private Material _gridMaterial;

        private void Awake() => _host = GetComponent<MapHost>();

        private void OnEnable()
        {
            _host.MapReplaced += OnMapReplaced;
            _host.GroundEdited += Rebuild;
            _host.Advanced += OnAdvanced;
            if (_host.Current != null) Rebuild();
        }

        private void OnDisable()
        {
            _host.MapReplaced -= OnMapReplaced;
            _host.GroundEdited -= Rebuild;
            _host.Advanced -= OnAdvanced;
        }

        // Fires when the inspector changes, including in play mode, so the checkbox and field selector act live.
        private void OnValidate()
        {
            ApplyGridSettings();
            ApplyFieldTexture();
        }

        private void OnMapReplaced(CityMapState state) => Rebuild();

        // The ground does not move as the water advances, but its discharge and the streams it makes do.
        private void OnAdvanced(int seasons)
        {
            if (shownField == DebugField.Discharge || shownField == DebugField.Streams) ApplyFieldTexture();
        }

        private void Rebuild()
        {
            var ground = _host.Water.Ground;
            EnsureTerrainObject();

            // Free the previous mesh so repeated rebuilds don't leak.
            if (_meshFilter.sharedMesh != null) DestroyObject(_meshFilter.sharedMesh);
            if (_gridFilter.sharedMesh != null) DestroyObject(_gridFilter.sharedMesh);

            _meshFilter.sharedMesh = TerrainMeshBuilder.Build(ground);
            // The collider lets the pointer find a vertex under it (DamPlacer); the same mesh serves as its shape.
            _collider.sharedMesh = _meshFilter.sharedMesh;
            _gridFilter.sharedMesh = TerrainGridBuilder.Build(ground);
            ApplyGridSettings();
            ApplyFieldTexture();
        }

        private void ApplyGridSettings()
        {
            if (_gridFilter == null) return;
            _gridFilter.gameObject.SetActive(showGrid);
        }

        private void ApplyFieldTexture()
        {
            if (_host == null || _host.Water == null || _material == null) return;

            if (_material.mainTexture != null) DestroyObject(_material.mainTexture);
            _material.mainTexture = ShownTexture();
        }

        private Texture2D ShownTexture()
        {
            var state = _host.Current;
            var water = _host.Water;
            switch (shownField)
            {
                case DebugField.Flatness:
                    return Heatmap.ToTexture(state.Flatness, flatnessColors.Low, flatnessColors.Mid, flatnessColors.High);
                case DebugField.RockHardness:
                    return Heatmap.ToTexture(state.RockHardness, rockHardnessColors.Low, rockHardnessColors.Mid, rockHardnessColors.High);
                case DebugField.Temperature:
                    return Heatmap.ToTexture(state.Temperature, temperatureRange.x, temperatureRange.y, temperatureColors.Low, temperatureColors.Mid, temperatureColors.High);
                case DebugField.Precipitation:
                    return Heatmap.ToTexture(state.Precipitation, precipitationRange.x, precipitationRange.y, precipitationColors.Low, precipitationColors.Mid, precipitationColors.High);
                case DebugField.SurfaceHumidity:
                    return Heatmap.ToTexture(state.SurfaceHumidity, 0f, 1f, surfaceHumidityColors.Low, surfaceHumidityColors.Mid, surfaceHumidityColors.High);
                case DebugField.Depressions:
                    return Heatmap.ToTexture(DepressionDepth(water), depressionRange.x, depressionRange.y, depressionColors.Low, depressionColors.Mid, depressionColors.High);
                case DebugField.Discharge:
                    return Heatmap.ToTexture(Log10(water.Discharge()), Log10Of(dischargeRange.x), Log10Of(dischargeRange.y),
                        dischargeColors.Low, dischargeColors.Mid, dischargeColors.High);
                case DebugField.Streams:
                    return Heatmap.ToTexture(water.StreamWidth(), streamWidthRange.x, streamWidthRange.y, streamColors.Low, streamColors.Mid, streamColors.High);
                default:
                    return Heatmap.ToTexture(water.Ground, water.MaxHeight, elevationColors.Low, elevationColors.Mid, elevationColors.High);
            }
        }

        // How far each vertex lies below the level its depression fills to, in height steps; 0 where the ground drains.
        private static FloatMap DepressionDepth(CityWater water)
        {
            var depth = new FloatMap(water.Map.Size);
            for (int i = 0; i < depth.Data.Length; i++)
                depth.Data[i] = water.Filled.Data[i] - water.Ground.Data[i];
            return depth;
        }

        // Discharge spans many orders of magnitude, from one tile's runoff to a river's, so it is shown by its order of
        // magnitude. Zero, as in a dry region, shows as the lowest color.
        private static FloatMap Log10(FloatMap field)
        {
            var log = new FloatMap(field.Size);
            for (int i = 0; i < log.Data.Length; i++)
                log.Data[i] = Log10Of(field.Data[i]);
            return log;
        }

        private static float Log10Of(float value) => Mathf.Log10(Mathf.Max(value, 1e-12f));

        private void EnsureTerrainObject()
        {
            if (_meshFilter != null) return;

            var go = new GameObject("Terrain");
            go.transform.SetParent(transform, false);
            _meshFilter = go.AddComponent<MeshFilter>();
            _collider = go.AddComponent<MeshCollider>();

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            _material = new Material(shader);
            go.AddComponent<MeshRenderer>().sharedMaterial = _material;

            var grid = new GameObject("Grid");
            grid.transform.SetParent(transform, false);
            _gridFilter = grid.AddComponent<MeshFilter>();
            // The shared material asset is used directly (not copied) so editing it changes the grid live.
            // The grid shader fades lines by on-screen tile size; see Resources/GridLines.shader.
            _gridMaterial = Resources.Load<Material>("GridLines") ?? new Material(Shader.Find("Polis/GridLines") ?? shader);
            grid.AddComponent<MeshRenderer>().sharedMaterial = _gridMaterial;
        }

        private static void DestroyObject(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        // The three colors a field's values are mapped onto, from lowest to highest.
        [System.Serializable]
        private struct Ramp
        {
            public Color Low;
            public Color Mid;
            public Color High;

            public Ramp(Color low, Color mid, Color high)
            {
                Low = low;
                Mid = mid;
                High = high;
            }
        }
    }
}
