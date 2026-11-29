using Polis.Sim.City;
using UnityEngine;

namespace Polis.Unity.Rendering
{
    /// <summary>
    /// Shows the water of the MapHost's current map on the same GameObject: rivers, streams and lakes, settled, drawn
    /// with the Polis/Water shader. Rebuilds whenever the host gets a new map. Add it next to a TerrainView.
    /// </summary>
    [RequireComponent(typeof(MapHost))]
    public sealed class WaterView : MonoBehaviour
    {
        private MapHost _host;
        private MeshFilter _meshFilter;

        /// <summary>The water of the current map, or null before the first map.</summary>
        public CityWater Water { get; private set; }

        private void Awake() => _host = GetComponent<MapHost>();

        private void OnEnable()
        {
            _host.Changed += Rebuild;
            if (_host.Current != null) Rebuild(_host.Current);
        }

        private void OnDisable() => _host.Changed -= Rebuild;

        private void Rebuild(CityMapState state)
        {
            Water = new CityWater(state);
            EnsureWaterObject();
            // Free the previous mesh so repeated rebuilds don't leak.
            if (_meshFilter.sharedMesh != null) DestroyObject(_meshFilter.sharedMesh);
            _meshFilter.sharedMesh = WaterMeshBuilder.Build(state.Heights, Water.SurfaceHeight(), Water.Depth());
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
