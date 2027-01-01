using System.Collections.Generic;
using UnityEngine;

namespace Pools
{
    /// <summary>
    /// Data of one body of water: where the water is, its still level and its optics. Every consumer
    /// (surface shader, tile shader, underwater pass, player, audio) reads this component and nothing else.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class WaterBody : MonoBehaviour
    {
        [Tooltip("World space box that contains the water. Max.y is ignored for open bodies (the level is the top).")]
        public Vector3 min, max;
        [Tooltip("Still water level, world Y.")] public float level;
        [Tooltip("False for a fully flooded passage: the ceiling is geometry, there is no free surface.")] public bool openSurface = true;
        [Tooltip("Scales ambient waves. 1 = lively indoor pool.")] public float waveScale = 1f;

        [Header("Optics (per metre)")]
        public Vector3 absorption = new Vector3(0.34f, 0.072f, 0.045f);
        public float scattering = 0.035f;
        [ColorUsage(false, true)] public Color inscatter = new Color(0.10f, 0.20f, 0.21f);

        [Header("Air volume above the surface (reflection ray proxy)")]
        public Vector3 roomMin, roomMax;

        static readonly List<WaterBody> s_Bodies = new List<WaterBody>();
        /// <summary>A list, not an interface: foreach over an interface allocates an enumerator every frame.</summary>
        public static List<WaterBody> All => s_Bodies;
        public int Index => s_Bodies.IndexOf(this);

        void OnEnable() { if (!s_Bodies.Contains(this)) s_Bodies.Add(this); s_Bodies.Sort((a, b) => string.CompareOrdinal(a.name, b.name)); }
        void OnDisable() => s_Bodies.Remove(this);

        public float SurfaceHeight(float x, float z, float time) => openSurface ? level + WaterWaves.Height(x, z, time, waveScale) : level;

        public bool InFootprint(float x, float z) => x >= min.x && x <= max.x && z >= min.z && z <= max.z;

        /// <summary>True when the point is in the water at this moment (same height function as the renderer).</summary>
        public bool Contains(Vector3 p, float time)
        {
            if (!InFootprint(p.x, p.z) || p.y < min.y - 0.05f) return false;
            return openSurface ? p.y < SurfaceHeight(p.x, p.z, time) : p.y < max.y;
        }

        /// <summary>The body whose water column covers (x, z) and reaches y. Dry rooms next to a pool never match.</summary>
        public static WaterBody Find(Vector3 p, float margin = 0.6f)
        {
            foreach (var b in s_Bodies)
                if (b.InFootprint(p.x, p.z) && p.y >= b.min.y - 0.3f && p.y <= (b.openSurface ? b.level : b.max.y) + margin) return b;
            return null;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.7f, 0.8f, 0.5f);
            var top = openSurface ? level : max.y;
            Gizmos.DrawWireCube(new Vector3((min.x + max.x) / 2, (min.y + top) / 2, (min.z + max.z) / 2), new Vector3(max.x - min.x, top - min.y, max.z - min.z));
        }
    }
}
