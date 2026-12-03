using Polis.Sim;
using Polis.Sim.City;
using Polis.Sim.Grids;
using UnityEngine;

namespace Polis.Unity
{
    /// <summary>
    /// Debug shell: generates a map from the inspector settings and hands it to the MapHost on the same GameObject
    /// (add a TerrainView next to it to see the result).
    /// Right-click the component and choose "Regenerate" to reroll.
    /// </summary>
    [RequireComponent(typeof(MapHost))]
    public sealed class GenerationPreview : MonoBehaviour
    {
        // Vector2Int because Unity can't serialize the readonly MapSize; converted on use.
        [Tooltip("Map size in tiles, at least CityMapGenerator.MinMapSize each way (4 by 4); 10 m tiles.")]
        [SerializeField] private Vector2Int mapSize = new Vector2Int(128, 128);
        [SerializeField] private CityMapSettings settings = SeededDefault();

        private void Start() => Regenerate();

        // Snaps out-of-range inspector values back so the shown size and settings are the ones used.
        private void OnValidate()
        {
            var least = CityMapGenerator.MinMapSize;
            mapSize = Vector2Int.Max(mapSize, new Vector2Int(least.X, least.Y));
            settings = settings.Validated();
        }

        /// <summary>Generates a new map from the settings and hands it to the MapHost.</summary>
        [ContextMenu("Regenerate")]
        public void Regenerate()
        {
            // With UseSeed off, a time-based RNG makes each Regenerate give a new map.
            var rng = new SimRng((ulong)System.Environment.TickCount);
            var state = CityMapGenerator.Generate(new MapSize(mapSize.x, mapSize.y), rng, settings);
            GetComponent<MapHost>().Set(state);
        }

        // Field initializer for new components; existing ones keep their serialized values.
        private static CityMapSettings SeededDefault()
        {
            var s = CityMapSettings.Default;
            s.Elevation.UseSeed = true;
            s.Elevation.Seed = 1;
            return s;
        }
    }
}
