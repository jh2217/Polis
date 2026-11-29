using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.City;
using Polis.Sim.Grids;
using Polis.Unity.Rendering;
using UnityEngine;

namespace Polis.Unity.Tests.Rendering
{
    public class WaterMeshBuilderTests
    {
        // A 4 by 4 tile map of ground 2 steps high, dry, with the given vertices lowered to `ground` steps and wet to
        // `surface` steps: its ground, the water's surface in height steps, and the water's depth in metres.
        private static (HeightMap ground, FloatMap surface, FloatMap depth) Water(params (int x, int y, int ground, float surface)[] wet)
        {
            var ground = new HeightMap(4, 4);
            var surface = new FloatMap(4, 4);
            var depth = new FloatMap(4, 4);
            for (int i = 0; i < ground.Data.Length; i++)
            {
                ground.Data[i] = 2;
                surface.Data[i] = 2f;
            }
            foreach (var (x, y, g, s) in wet)
            {
                ground[x, y] = g;
                surface[x, y] = s;
                depth[x, y] = (s - g) * CityScale.MetersPerHeightStep;
            }
            return (ground, surface, depth);
        }

        private static void WithMesh((HeightMap ground, FloatMap surface, FloatMap depth) water, System.Action<Mesh> check)
        {
            var mesh = WaterMeshBuilder.Build(water.ground, water.surface, water.depth);
            try
            {
                check(mesh);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        private static bool At(Vector3 vertex, int x, int y) =>
            Mathf.Approximately(vertex.x, x) && Mathf.Approximately(vertex.z, y);

        [Test]
        public void Build_DryGround_IsEmpty()
        {
            WithMesh(Water(), mesh => Assert.AreEqual(0, mesh.vertexCount));
        }

        [Test]
        public void Build_OneWetVertex_CoversTheFourTilesAroundIt_FacingUp()
        {
            WithMesh(Water((2, 2, 1, 1.5f)), mesh =>
            {
                Assert.AreEqual(4 * 4, mesh.vertexCount);
                Assert.AreEqual(4 * 6, mesh.triangles.Length);
                foreach (var n in mesh.normals) Assert.Greater(n.y, 0.99f);
            });
        }

        [Test]
        public void Build_TheWaterRunsLevelIntoItsBank_WithItsHeightAboveTheGroundAtEveryCorner()
        {
            // A pit one step deep holding water 1 m deep: its surface, at 1.5 steps, runs on into the bank at 2 steps,
            // so at the bank's corners it lies 1 m under the ground.
            WithMesh(Water((2, 2, 1, 1.5f)), mesh =>
            {
                var level = TerrainSpace.Position(0, 0, 1.5f).y;
                var vertices = mesh.vertices;
                var uvs = mesh.uv;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Assert.AreEqual(level, vertices[i].y, 1e-5f, $"vertex {i} at {vertices[i]}");
                    Assert.AreEqual(At(vertices[i], 2, 2) ? 1f : -1f, uvs[i].x, 1e-5f, $"height above the ground of vertex {i} at {vertices[i]}");
                }
            });
        }

        [Test]
        public void Build_EveryVertexCarriesHowSteeplyTheDepthChangesAcrossTheGround()
        {
            // Around the pit, each tile's height above the ground rises from -1 m to 1 m from its far corner to the pit:
            // 1 m per tile along each axis, so the square root of 2 metres per tile.
            WithMesh(Water((2, 2, 1, 1.5f)), mesh =>
            {
                foreach (var uv in mesh.uv) Assert.AreEqual(Mathf.Sqrt(2f), uv.y, 1e-5f);
            });
        }

        [Test]
        public void Build_TheSlopeAtAVertex_IsTheSameInEveryTileAroundIt()
        {
            // A bend of river: tiles around it slope differently, but a vertex they share carries one value.
            WithMesh(Water((1, 1, 1, 1.5f), (1, 2, 1, 1.5f), (2, 2, 1, 1.25f), (3, 2, 0, 1f)), mesh =>
            {
                var vertices = mesh.vertices;
                var uvs = mesh.uv;
                for (int i = 0; i < vertices.Length; i++)
                for (int j = i + 1; j < vertices.Length; j++)
                    if (Mathf.Approximately(vertices[i].x, vertices[j].x) && Mathf.Approximately(vertices[i].z, vertices[j].z))
                        Assert.AreEqual(uvs[i].y, uvs[j].y, 1e-6f, $"at {vertices[i]}");
            });
        }

        [Test]
        public void Build_DryGroundBelowTheWater_MeetsItAtTheGround_NotUnderASheetOfIt()
        {
            // The pit at (2, 2) holds water to 1.5 steps, but across its diagonal, which water does not pass, the dry
            // ground at (3, 1) lies lower, at 0 steps. The water comes down to that ground rather than hang above it.
            var water = Water((2, 2, 1, 1.5f));
            water.ground[3, 1] = 0;
            water.surface[3, 1] = 0f;

            WithMesh(water, mesh =>
            {
                var vertices = mesh.vertices;
                var uvs = mesh.uv;
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (At(vertices[i], 2, 2)) continue;
                    Assert.LessOrEqual(uvs[i].x, 0f, $"dry vertex {i} at {vertices[i]} lies under water");
                    if (At(vertices[i], 3, 1)) Assert.AreEqual(TerrainSpace.Position(3, 1, 0f).y, vertices[i].y, 1e-5f);
                }
            });
        }

        // The water value a mesh vertex carries for its own corner of its tile: one of its tile's four, by its place.
        private static float OwnWaterValue(Mesh mesh, int i)
        {
            var inTile = new List<Vector2>();
            var low = new List<Vector2>();
            var high = new List<Vector2>();
            mesh.GetUVs(3, inTile);
            mesh.GetUVs(1, low);
            mesh.GetUVs(2, high);
            var corners = inTile[i].y < 0.5f ? low[i] : high[i];
            return inTile[i].x < 0.5f ? corners.x : corners.y;
        }

        [Test]
        public void Build_EveryVertexOfATile_CarriesTheTilesFourCornerValues()
        {
            WithMesh(Water((1, 2, 1, 2f), (2, 2, 1, 1.5f)), mesh =>
            {
                var low = new List<Vector2>();
                var high = new List<Vector2>();
                mesh.GetUVs(1, low);
                mesh.GetUVs(2, high);
                // Vertices come four to a tile.
                for (int i = 0; i < mesh.vertexCount; i += 4)
                for (int k = 1; k < 4; k++)
                {
                    Assert.AreEqual(low[i], low[i + k], $"tile of vertex {i}");
                    Assert.AreEqual(high[i], high[i + k], $"tile of vertex {i}");
                }
            });
        }

        [Test]
        public void Build_AVertexsWaterValue_IsItsDepth_OrHowFarItsGroundLiesAboveTheWater_InEveryTile()
        {
            // A pit with water 1 m deep, its surface at 1.5 steps, ringed by ground at 2 steps: 1 m above the water.
            WithMesh(Water((2, 2, 1, 1.5f)), mesh =>
            {
                var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                    Assert.AreEqual(At(vertices[i], 2, 2) ? 1f : -1f, OwnWaterValue(mesh, i), 1e-5f, $"vertex {i} at {vertices[i]}");
            });
        }

        [Test]
        public void Build_DryGroundAtTheWatersLevel_HasAWaterValueOfZero_NotAbove()
        {
            // A pit filled to its rim: water 2 m deep at 0 steps, its surface at 1 step, the rim's ground. Lower ground
            // across the diagonal, at (3, 1), still reads 0: water never shows as standing on dry ground.
            var water = Water((2, 2, 0, 1f));
            for (int i = 0; i < water.ground.Data.Length; i++)
                if (water.depth.Data[i] <= 0f) { water.ground.Data[i] = 1; water.surface.Data[i] = 1f; }
            water.ground[3, 1] = 0;
            water.surface[3, 1] = 0f;

            WithMesh(water, mesh =>
            {
                var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                    if (!At(vertices[i], 2, 2)) Assert.AreEqual(0f, OwnWaterValue(mesh, i), 1e-6f, $"vertex {i} at {vertices[i]}");
            });
        }

        [Test]
        public void Build_EveryVertex_SitsAtOneHeight_InEveryTileAroundIt()
        {
            // Two wet vertices at different surfaces: the dry vertices between and around them take the higher
            // nearby surface, capped at their ground, the same in each tile they belong to, so the surface has no seams.
            WithMesh(Water((1, 2, 1, 2f), (2, 2, 1, 1.5f), (2, 1, 0, 1f)), mesh =>
            {
                var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                for (int j = i + 1; j < vertices.Length; j++)
                    if (Mathf.Approximately(vertices[i].x, vertices[j].x) && Mathf.Approximately(vertices[i].z, vertices[j].z))
                        Assert.AreEqual(vertices[i].y, vertices[j].y, 1e-5f, $"at {vertices[i]}");
            });
        }

        [Test]
        public void Build_WetCorners_KeepTheirOwnSurface()
        {
            // A river sloping down east: two wet vertices at different surfaces.
            WithMesh(Water((1, 2, 1, 2f), (2, 2, 1, 1.5f)), mesh =>
            {
                foreach (var vertex in mesh.vertices)
                {
                    if (At(vertex, 1, 2)) Assert.AreEqual(TerrainSpace.Position(0, 0, 2f).y, vertex.y, 1e-5f);
                    if (At(vertex, 2, 2)) Assert.AreEqual(TerrainSpace.Position(0, 0, 1.5f).y, vertex.y, 1e-5f);
                }
            });
        }

        [Test]
        public void Build_SplitsEachTileAlongTheTerrainsDiagonal()
        {
            // The pit at (2, 2) is the corner (1, 1) of tile (1, 1): its diagonal from (1, 1) to (2, 2) differs by one
            // step and the other by none, so the terrain, and the water, split it from (2, 1) to (1, 2).
            var water = Water((2, 2, 1, 1.5f));
            Assert.IsFalse(TileShape.Of(water.ground, 1, 1).SplitsAlong00To11);

            WithMesh(water, mesh =>
            {
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    var a = vertices[triangles[t]];
                    var b = vertices[triangles[t + 1]];
                    var c = vertices[triangles[t + 2]];
                    var centre = (a + b + c) / 3f;
                    if (centre.x < 1f || centre.x > 2f || centre.z < 1f || centre.z > 2f) continue;
                    // Both triangles of tile (1, 1) have the diagonal's two ends among their corners.
                    Assert.IsTrue(At(a, 2, 1) || At(b, 2, 1) || At(c, 2, 1), $"triangle {t / 3} lacks (2, 1)");
                    Assert.IsTrue(At(a, 1, 2) || At(b, 1, 2) || At(c, 1, 2), $"triangle {t / 3} lacks (1, 2)");
                }
            });
        }
    }
}
