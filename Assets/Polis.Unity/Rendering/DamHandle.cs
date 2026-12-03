using Polis.Sim.City;
using UnityEngine;

namespace Polis.Unity.Rendering
{
    /// <summary>Marks the block drawn for a dam (DamView), so that what the pointer hits can be traced back to the dam.</summary>
    public sealed class DamHandle : MonoBehaviour
    {
        /// <summary>The dam the block stands for.</summary>
        public Dam Dam { get; set; }
    }
}
