using Polis.Sim.City;
using UnityEngine;

namespace Polis.Unity.Rendering
{
    /// <summary>
    /// Shows the dams of the MapHost's water on the same GameObject, each as a block (DamBlock) of its own, apart from
    /// the terrain. Rebuilds whenever the host gets a new map or its ground is edited. Add it next to a TerrainView.
    /// </summary>
    [RequireComponent(typeof(MapHost))]
    public sealed class DamView : MonoBehaviour
    {
        [Tooltip("Color of a dam's block.")]
        [SerializeField] private Color color = new Color(0.5f, 0.45f, 0.38f);

        private MapHost _host;
        private Transform _root;
        private Material _material;

        private void Awake() => _host = GetComponent<MapHost>();

        private void OnEnable()
        {
            _host.MapReplaced += OnMapReplaced;
            _host.GroundEdited += Rebuild;
            if (_host.Current != null) Rebuild();
        }

        private void OnDisable()
        {
            _host.MapReplaced -= OnMapReplaced;
            _host.GroundEdited -= Rebuild;
        }

        private void OnMapReplaced(CityMapState state) => Rebuild();

        private void Rebuild()
        {
            EnsureRoot();
            for (int i = _root.childCount - 1; i >= 0; i--) DestroyObject(_root.GetChild(i).gameObject);
            foreach (var dam in _host.Water.Dams)
            {
                var block = new DamBlock(dam);
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Dam";
                go.transform.SetParent(_root, false);
                go.transform.localPosition = block.Center;
                go.transform.localRotation = block.Rotation;
                go.transform.localScale = block.Size;
                go.GetComponent<Renderer>().sharedMaterial = _material;
                go.AddComponent<DamHandle>().Dam = dam;
            }
        }

        private void EnsureRoot()
        {
            if (_root != null) return;

            _root = new GameObject("Dams").transform;
            _root.SetParent(transform, false);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _material = new Material(shader) { color = color };
            // URP's Lit reads _BaseColor, the built-in Standard shader _Color.
            if (_material.HasProperty("_BaseColor")) _material.SetColor("_BaseColor", color);
        }

        private static void DestroyObject(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
