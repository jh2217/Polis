using System.Collections.Generic;
using Polis.Sim.City;
using Polis.Sim.Grids;
using UnityEngine;
using UnityEngine.Rendering;

namespace Polis.Unity.Rendering
{
    /// <summary>
    /// Builds the water's surface mesh: one quad over every tile with water at any of its corners, in world units (see
    /// TerrainSpace). A wet corner sits at its water's surface; a dry corner of a wet tile takes the highest surface of
    /// the wet vertices it shares a tile with, the same in every tile around it, so a lake or river runs level into its
    /// bank, but never above the ground there: dry ground lower than the water (across a diagonal, which water does not
    /// pass, or downhill of a stream) meets the water at depth 0 instead of lying under a sheet of it. Each quad is split along the same diagonal as the terrain's tile
    /// beneath it (TerrainMeshBuilder).
    /// <para>
    /// The vertices carry, for the water shader:
    /// UV0.x, the height in metres of the water above the terrain's corner (TileShape) there, negative where the water
    /// runs under the bank: water and terrain are both flat over each triangle, so interpolated it is the exact depth
    /// above the drawn ground, which says where water may be drawn at all.
    /// UV0.y, how steeply the depth changes across the ground, in metres per tile, averaged over the wet tiles around
    /// the vertex, so it varies smoothly across tiles: depth over it is about the distance to the shoreline in tiles.
    /// UV1 and UV2, the water value of the tile's four corners, (00, 10) and (01, 11), the same on all four of its
    /// vertices; and UV3, the vertex's place in its tile, (0, 0) to (1, 1). A vertex's water value is one number,
    /// whichever tile it belongs to: its depth in metres where it is wet, and where it is dry how far its ground lies
    /// above the nearby water's surface, in metres, as a value of 0 or less. The shader blends the four corners' values
    /// with a smooth curve across the tile, giving a water field that is smooth across tile edges and whose shorelines
    /// curve, rather than running straight within each triangle.
    /// </para>
    /// </summary>
    public static class WaterMeshBuilder
    {
        /// <summary>The water surface mesh; empty where no tile has water.</summary>
        /// <param name="ground">The ground's heights, in height steps.</param>
        /// <param name="surfaceHeight">The water's surface at every vertex, in height steps (CityWater.SurfaceHeight).</param>
        /// <param name="depth">The water's depth at every vertex in metres (CityWater.Depth): where it is above 0, the vertex is wet.</param>
        public static Mesh Build(HeightMap ground, FloatMap surfaceHeight, FloatMap depth)
        {
            var tiles = ground.Size;
            var vertexSize = ground.VertexSize;
            var shapes = TileShape.AllOf(ground);
            // Corners in perimeter order around a tile: (0, 0), (0, 1), (1, 1), (1, 0).
            var cornerX = new[] { 0, 0, 1, 1 };
            var cornerY = new[] { 0, 1, 1, 0 };

            // First, every wet tile's corners: the water's surface there in height steps, and its height above the
            // ground in metres; and how steeply that height changes across the tile, in metres per tile.
            var cornerSurface = new float[tiles.Count * 4];
            var cornerAbove = new float[tiles.Count * 4];
            var tileWet = new bool[tiles.Count];
            var slopeSum = new float[vertexSize.Count];
            var slopeCount = new int[vertexSize.Count];
            for (int ty = 0; ty < tiles.Y; ty++)
            for (int tx = 0; tx < tiles.X; tx++)
            {
                int t = tiles.Index(tx, ty);
                var shape = shapes[t];
                var cornerGround = new[] { shape.H00, shape.H01, shape.H11, shape.H10 };
                bool anyWet = false;
                for (int c = 0; c < 4; c++)
                    anyWet |= depth[tx + cornerX[c], ty + cornerY[c]] > 0f;
                if (!anyWet) continue;

                tileWet[t] = true;
                for (int c = 0; c < 4; c++)
                {
                    int vx = tx + cornerX[c], vy = ty + cornerY[c];
                    float surface = depth[vx, vy] > 0f
                        ? surfaceHeight[vx, vy]
                        : Mathf.Min(NearbySurface(vx, vy, ground, surfaceHeight, depth), cornerGround[c]);
                    cornerSurface[t * 4 + c] = surface;
                    cornerAbove[t * 4 + c] = (surface - cornerGround[c]) * CityScale.MetersPerHeightStep;
                }
                float h00 = cornerAbove[t * 4], h01 = cornerAbove[t * 4 + 1], h11 = cornerAbove[t * 4 + 2], h10 = cornerAbove[t * 4 + 3];
                float eastward = (h10 - h00 + h11 - h01) / 2f;
                float northward = (h01 - h00 + h11 - h10) / 2f;
                float slope = Mathf.Sqrt(eastward * eastward + northward * northward);
                for (int c = 0; c < 4; c++)
                {
                    int v = vertexSize.Index(tx + cornerX[c], ty + cornerY[c]);
                    slopeSum[v] += slope;
                    slopeCount[v]++;
                }
            }

            // Then the mesh.
            var vertices = new List<Vector3>();
            var above = new List<Vector2>();
            var cornersLow = new List<Vector2>();
            var cornersHigh = new List<Vector2>();
            var inTile = new List<Vector2>();
            var triangles = new List<int>();
            for (int ty = 0; ty < tiles.Y; ty++)
            for (int tx = 0; tx < tiles.X; tx++)
            {
                int t = tiles.Index(tx, ty);
                if (!tileWet[t]) continue;

                var low = new Vector2(WaterValue(tx, ty, ground, surfaceHeight, depth), WaterValue(tx + 1, ty, ground, surfaceHeight, depth));
                var high = new Vector2(WaterValue(tx, ty + 1, ground, surfaceHeight, depth), WaterValue(tx + 1, ty + 1, ground, surfaceHeight, depth));
                int first = vertices.Count;
                for (int c = 0; c < 4; c++)
                {
                    int vx = tx + cornerX[c], vy = ty + cornerY[c];
                    int v = vertexSize.Index(vx, vy);
                    vertices.Add(TerrainSpace.Position(vx, vy, cornerSurface[t * 4 + c]));
                    above.Add(new Vector2(cornerAbove[t * 4 + c], slopeSum[v] / slopeCount[v]));
                    cornersLow.Add(low);
                    cornersHigh.Add(high);
                    inTile.Add(new Vector2(cornerX[c], cornerY[c]));
                }

                // The terrain's own split, so the two surfaces are flat over the same triangles. Perimeter order runs
                // clockwise seen from above, so both pairs face up.
                if (shapes[t].SplitsAlong00To11)
                {
                    triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                }
                else
                {
                    triangles.AddRange(new[] { first, first + 1, first + 3, first + 1, first + 2, first + 3 });
                }
            }

            var mesh = new Mesh { name = "Water" };
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, above);
            mesh.SetUVs(1, cornersLow);
            mesh.SetUVs(2, cornersHigh);
            mesh.SetUVs(3, inTile);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // The vertex's water value, in metres: its depth where it is wet; where it is dry, how far the nearby water's
        // surface (NearbySurface) lies above its ground, but no more than 0. The same whichever tile asks, so the field
        // the shader blends from these is continuous across tiles, and it uses the same nearby surface as the mesh's
        // dry corners, so the field and the mesh agree at every corner.
        private static float WaterValue(int vx, int vy, HeightMap ground, FloatMap surfaceHeight, FloatMap depth)
        {
            if (depth[vx, vy] > 0f) return depth[vx, vy];
            float nearby = NearbySurface(vx, vy, ground, surfaceHeight, depth);
            return Mathf.Min(0f, (nearby - ground[vx, vy]) * CityScale.MetersPerHeightStep);
        }

        // The highest water surface, in height steps, among the wet vertices that share a tile with dry vertex
        // (vx, vy); its own ground where none does.
        private static float NearbySurface(int vx, int vy, HeightMap ground, FloatMap surfaceHeight, FloatMap depth)
        {
            float nearby = float.MinValue;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = vx + dx, ny = vy + dy;
                if (ground.InBounds(nx, ny) && depth[nx, ny] > 0f) nearby = Mathf.Max(nearby, surfaceHeight[nx, ny]);
            }
            return nearby == float.MinValue ? ground[vx, vy] : nearby;
        }
    }
}
