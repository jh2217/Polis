using Polis.Sim.City;
using Polis.Unity.Clock;
using Polis.Unity.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Polis.Unity
{
    /// <summary>
    /// The dam tool. The build key switches dam mode on and off. In dam mode, a click on the terrain sets where the dam
    /// starts and a second click where it ends and builds it; a preview block shows it first, in a warning color where
    /// it cannot be built (CityWater.CheckDam). While a dam that can be built is being aimed, the ground it would flood
    /// once its reservoir is full (CityWater.PreviewDam) is shown too. The crest starts at the lower of the two ends' ground, so the dam meets
    /// both banks, and the crest keys raise and lower it. Outside dam mode, right-clicking a dam takes it down. Needs a
    /// TerrainView, for the terrain to click on, and a DamView, to show the dams. While it is in dam mode it holds the
    /// GameClock on the same GameObject, if there is one, so the game stands still while the player builds and goes on as
    /// it was (still paused, if the player had paused it) when they leave.
    /// </summary>
    [RequireComponent(typeof(MapHost))]
    public sealed class DamPlacer : MonoBehaviour
    {
        [SerializeField] private Key buildKey = Key.B;
        [SerializeField] private Key cancelKey = Key.Escape;
        [Tooltip("Raises the crest of the dam being placed by a height step.")]
        [SerializeField] private Key raiseCrestKey = Key.PageUp;
        [Tooltip("Lowers the crest of the dam being placed by a height step.")]
        [SerializeField] private Key lowerCrestKey = Key.PageDown;
        [Tooltip("The camera whose view the pointer clicks through; the main camera if empty.")]
        [SerializeField] private Camera viewCamera;
        [Tooltip("Preview color of a dam that can be built.")]
        [SerializeField] private Color allowedColor = new Color(0.3f, 0.9f, 0.4f, 0.55f);
        [Tooltip("Preview color of a dam that cannot be built.")]
        [SerializeField] private Color refusedColor = new Color(0.95f, 0.25f, 0.2f, 0.55f);

        [Tooltip("Color and opacity of the stripes over the ground the dam being placed would flood.")]
        [SerializeField] private Color floodColor = new Color(1f, 0.72f, 0.05f, 0.75f);

        private MapHost _host;
        private GameClock _clock;
        private bool _building;
        private (int x, int y)? _start;
        // Height steps added to the default crest (the lower of the two ends' ground).
        private int _crestOffset;
        private Transform _preview;
        private Material _previewMaterial;
        private string _status = "";
        private MeshFilter _flood;
        // What _flood shows, so it is worked out again only when the dam being aimed changes; null while it is hidden.
        private (CityWater water, (int x, int y) start, (int x, int y) end, int crest)? _floodShown;
        private bool _floodsNothing;

        private void Awake()
        {
            _host = GetComponent<MapHost>();
            _clock = GetComponent<GameClock>();
        }

        private void OnDisable() => EndBuilding();

        private void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null || _host.Water == null) return;

            if (keyboard[buildKey].wasPressedThisFrame)
            {
                if (_building) EndBuilding();
                else BeginBuilding();
            }
            if (!_building)
            {
                if (mouse.rightButton.wasPressedThisFrame) RemoveDamUnderPointer(mouse);
                return;
            }

            if (keyboard[cancelKey].wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
            {
                // The first press steps back to choosing a start; the second leaves dam mode.
                if (_start != null) CancelStart();
                else EndBuilding();
                return;
            }
            if (keyboard[raiseCrestKey].wasPressedThisFrame) _crestOffset++;
            if (keyboard[lowerCrestKey].wasPressedThisFrame) _crestOffset--;

            var hover = VertexUnderPointer(mouse);
            if (hover == null)
            {
                SetPreviewActive(false);
                HideFlood();
                return;
            }
            if (_start != null) hover = Straightened(_start.Value, hover.Value);
            UpdatePreview(hover.Value);
            if (!mouse.leftButton.wasPressedThisFrame) return;

            if (_start == null)
            {
                _start = hover;
                _crestOffset = 0;
                return;
            }
            int crest = CrestFor(_start.Value, hover.Value);
            var problem = _host.Water.CheckDam(_start.Value, hover.Value, crest);
            if (problem != DamProblem.None)
            {
                Debug.Log($"DamPlacer: a dam cannot be built there: {problem}.");
                return;
            }
            _host.Water.AddDam(_start.Value, hover.Value, crest);
            Debug.Log($"DamPlacer: dam built from {_start.Value} to {hover.Value}, crest {crest} steps.");
            CancelStart();
        }

        private void OnGUI()
        {
            if (!_building) return;
            GUI.Label(new Rect(10f, 10f, 700f, 24f), _status);
        }

        // The vertex in start's row or column nearest `vertex`: a dam runs straight, along whichever axis the pointer is further along.
        private static (int x, int y) Straightened((int x, int y) start, (int x, int y) vertex) =>
            Mathf.Abs(vertex.x - start.x) >= Mathf.Abs(vertex.y - start.y) ? (vertex.x, start.y) : (start.x, vertex.y);

        // The crest of a dam from start to end: the lower of their ground, plus what the player added, never below 0.
        private int CrestFor((int x, int y) start, (int x, int y) end)
        {
            var ground = _host.Water.Ground;
            return Mathf.Max(0, Mathf.Min(ground[start.x, start.y], ground[end.x, end.y]) + _crestOffset);
        }

        private void UpdatePreview((int x, int y) hover)
        {
            EnsurePreview();
            var water = _host.Water;
            if (_start == null)
            {
                // Choosing where to start: a marker one step above the ground there.
                Place(new DamBlock(hover, hover, water.Ground[hover.x, hover.y] + 1), allowedColor);
                _status = "Dam mode: click where the dam starts (right-click or Esc to leave)";
                HideFlood();
                return;
            }

            int crest = CrestFor(_start.Value, hover);
            var problem = water.CheckDam(_start.Value, hover, crest);
            Place(new DamBlock(_start.Value, hover, crest), problem == DamProblem.None ? allowedColor : refusedColor);
            if (problem != DamProblem.None)
            {
                _status = $"Dam mode: cannot build here: {problem}";
                HideFlood();
                return;
            }
            ShowFlood(_start.Value, hover, crest);
            string nothing = _floodsNothing ? ", would flood nothing" : "";
            _status = $"Dam mode: click to build, crest {crest} steps{nothing} (PageUp/PageDown to change, right-click or Esc to cancel)";
        }

        private void ShowFlood((int x, int y) start, (int x, int y) end, int crest)
        {
            var shown = (_host.Water, start, end, crest);
            if (_floodShown == shown) return;
            _floodShown = shown;

            var flood = _host.Water.PreviewDam(start, end, crest);
            _floodsNothing = !flood.FloodsAnything;
            EnsureFlood();
            // Free the previous mesh so aiming doesn't leak.
            if (_flood.sharedMesh != null) Destroy(_flood.sharedMesh);
            _flood.sharedMesh = WaterMeshBuilder.Build(flood.Ground, flood.SurfaceHeight, flood.Depth);
            _flood.gameObject.SetActive(true);
        }

        private void HideFlood()
        {
            _floodShown = null;
            if (_flood != null) _flood.gameObject.SetActive(false);
        }

        // The flood is drawn as water is, for its shorelines and its behaviour across zooms, but in its own color, still,
        // striped and with an even outline, so it reads as planned rather than as water that is there.
        private void EnsureFlood()
        {
            if (_flood != null) return;
            var go = new GameObject("Dam flood preview");
            go.transform.SetParent(transform, false);
            _flood = go.AddComponent<MeshFilter>();

            var material = new Material(Shader.Find("Polis/Water"));
            material.SetColor("_ShallowColor", floodColor);
            material.SetColor("_DeepColor", floodColor);
            material.SetFloat("_ShallowOpacity", floodColor.a);
            material.SetFloat("_DeepOpacity", floodColor.a);
            material.SetFloat("_SkyReflection", 0f);
            material.SetFloat("_RippleStrength", 0f);
            material.SetFloat("_RippleShading", 0f);
            var outline = Color.Lerp(floodColor, Color.white, 0.5f);
            outline.a = 0.9f;
            material.SetColor("_FoamColor", outline);
            material.SetFloat("_FoamWidth", 0.25f);
            material.SetFloat("_FoamBreakup", 0f);
            // A stripe and its gap every 16 pixels: a look, not a measurement.
            material.SetFloat("_StripePixels", 16f);
            // After the water, which it may lie just above where a dam raises a lake.
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 1;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void Place(DamBlock block, Color color)
        {
            _preview.gameObject.SetActive(true);
            _preview.localPosition = block.Center;
            _preview.localRotation = block.Rotation;
            _preview.localScale = block.Size;
            _previewMaterial.color = color;
        }

        private void EnsurePreview()
        {
            if (_preview != null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Dam preview";
            // No collider, so the preview never gets in the way of picking.
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            // An alpha-blended unlit material, which works in either render pipeline.
            _previewMaterial = new Material(Shader.Find("Sprites/Default"));
            go.GetComponent<Renderer>().sharedMaterial = _previewMaterial;
            _preview = go.transform;
        }

        private void SetPreviewActive(bool active)
        {
            if (_preview != null) _preview.gameObject.SetActive(active);
        }

        private void CancelStart()
        {
            _start = null;
            _crestOffset = 0;
            HideFlood();
        }

        private void BeginBuilding()
        {
            _building = true;
            if (_clock != null) _clock.Hold();
        }

        private void EndBuilding()
        {
            if (_building && _clock != null) _clock.Release();
            _building = false;
            CancelStart();
            SetPreviewActive(false);
        }

        // The map's vertex nearest where the pointer meets the terrain (or a dam on it), or null if it meets neither.
        private (int x, int y)? VertexUnderPointer(Mouse mouse)
        {
            if (!TryRaycast(mouse, out var hit)) return null;
            var vertex = TerrainSpace.VertexAt(transform.InverseTransformPoint(hit.point));
            return _host.Water.Ground.InBounds(vertex.x, vertex.y) ? vertex : ((int x, int y)?)null;
        }

        private void RemoveDamUnderPointer(Mouse mouse)
        {
            if (!TryRaycast(mouse, out var hit)) return;
            var handle = hit.collider.GetComponentInParent<DamHandle>();
            if (handle == null || !_host.Water.RemoveDam(handle.Dam)) return;
            Debug.Log($"DamPlacer: dam removed, from {handle.Dam.Start} to {handle.Dam.End}, crest {handle.Dam.Crest} steps.");
        }

        private bool TryRaycast(Mouse mouse, out RaycastHit hit)
        {
            var camera = viewCamera != null ? viewCamera : Camera.main;
            if (camera == null)
            {
                hit = default;
                return false;
            }
            return Physics.Raycast(camera.ScreenPointToRay(mouse.position.ReadValue()), out hit);
        }
    }
}
