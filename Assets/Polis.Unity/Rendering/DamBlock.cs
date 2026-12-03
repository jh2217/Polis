using Polis.Sim.City;
using UnityEngine;

namespace Polis.Unity.Rendering
{
    /// <summary>
    /// The block a dam is drawn as: one stretched cube along its line, a tile wide, from the bottom of the map up to
    /// the crest, in the map's space (TerrainSpace). The terrain under it keeps its raised ridge, which the block
    /// stands on and shows as an embankment either side.
    /// </summary>
    public readonly struct DamBlock
    {
        /// <summary>How wide the block is across the dam, in tiles.</summary>
        public const float Width = 1f;

        /// <summary>The middle of the block.</summary>
        public readonly Vector3 Center;

        /// <summary>Turns the block's forward (z) axis along the dam's line.</summary>
        public readonly Quaternion Rotation;

        /// <summary>The block's size along x (across the dam), y (height) and z (along the dam), in world units.</summary>
        public readonly Vector3 Size;

        /// <summary>
        /// The block for a dam from start to end with the crest at `crest` height steps. It runs half a tile past each
        /// end vertex, so the end vertices are covered. With start and end the same vertex it is a short block there
        /// (a marker).
        /// </summary>
        public DamBlock((int x, int y) start, (int x, int y) end, float crest)
        {
            var a = TerrainSpace.Position(start.x, start.y, 0f);
            var b = TerrainSpace.Position(end.x, end.y, 0f);
            var along = b - a;
            float length = along.magnitude;
            float height = TerrainSpace.Position(0f, 0f, crest).y;
            Center = (a + b) * 0.5f + Vector3.up * (height * 0.5f);
            Rotation = length > 0f ? Quaternion.LookRotation(along) : Quaternion.identity;
            Size = new Vector3(Width, height, length + 1f);
        }

        /// <summary>The block for a built dam.</summary>
        public DamBlock(Dam dam) : this(dam.Start, dam.End, dam.Crest)
        {
        }
    }
}
