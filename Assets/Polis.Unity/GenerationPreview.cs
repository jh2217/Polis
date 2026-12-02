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

        private Polis.Sim.Edits.GroundEdit _testDam;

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
            _testDam = null;
            GetComponent<MapHost>().Set(state);
        }

        /// <summary>
        /// Temporary, until the dam tool exists: raises a wall across the whole map at its middle column, three steps
        /// above the lowest ground along it, so the view's response to an edit of the ground can be seen. Only one at a time.
        /// </summary>
        [ContextMenu("Add test dam")]
        public void AddTestDam()
        {
            var water = GetComponent<MapHost>().Water;
            if (water == null || _testDam != null) return;
            int x = mapSize.x / 2;
            var column = new System.Collections.Generic.List<(int x, int y)>();
            int lowest = int.MaxValue;
            for (int y = 0; y <= mapSize.y; y++)
            {
                column.Add((x, y));
                lowest = Mathf.Min(lowest, water.Ground[x, y]);
            }
            _testDam = water.Raise(column, lowest + 3);
        }

        /// <summary>Temporary, until the dam tool exists: removes the wall AddTestDam raised.</summary>
        [ContextMenu("Remove test dam")]
        public void RemoveTestDam()
        {
            var water = GetComponent<MapHost>().Water;
            if (water == null || _testDam == null) return;
            water.Remove(_testDam);
            _testDam = null;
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
