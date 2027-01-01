using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Pools
{
    public enum ReflectionMode { ProbeOnly = 0, ScreenSpace = 1, Planar = 2 }

    /// <summary>Per-frame view setup: reflection technique for water, planar image, near plane.</summary>
    [RequireComponent(typeof(Camera)), DefaultExecutionOrder(500)]
    public sealed class PoolsView : MonoBehaviour
    {
        public ReflectionMode reflection = ReflectionMode.Planar;
        public PlanarReflection planar;
        public RefractionView refraction;
        public Volume volume;

        static readonly int k_Mode = Shader.PropertyToID("_PoolsReflectionMode");
        static readonly Plane[] s_Planes = new Plane[6];
        Camera m_Camera;
        ScreenSpaceReflectionVolumeSettings m_Ssr;

        public Camera Camera => m_Camera;

        void OnEnable()
        {
            m_Camera = GetComponent<Camera>();
            if (volume != null) volume.profile.TryGet(out m_Ssr);   // instanced profile: the asset is never written
            Apply();
        }

        public void SetReflection(ReflectionMode mode) { reflection = mode; Apply(); }

        void Apply()
        {
            Shader.SetGlobalInteger(k_Mode, (int)reflection);
            if (m_Ssr != null)
            {
                // Water only needs to be in the SSR depth when it receives SSR; with planar it still appears in tile reflections.
                m_Ssr.mode.Override(reflection == ReflectionMode.ProbeOnly ? ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled : ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesAndTransparents);
            }
        }

        void LateUpdate()
        {
            bool visible = false; WaterBody nearest = null; float best = float.MaxValue, level = planar != null ? planar.planeHeight : refraction != null ? refraction.planeHeight : 0f;
            GeometryUtility.CalculateFrustumPlanes(m_Camera, s_Planes);
            foreach (var b in WaterBody.All)
            {
                if (!b.openSurface || Mathf.Abs(b.level - level) > 0.02f) continue;
                var bounds = new Bounds(); bounds.SetMinMax(new Vector3(b.min.x, b.level - 0.1f, b.min.z), new Vector3(b.max.x, b.level + 0.1f, b.max.z));
                if (GeometryUtility.TestPlanesAABB(s_Planes, bounds)) { visible = true; float d = bounds.SqrDistance(m_Camera.transform.position); if (d < best) { best = d; nearest = b; } }
            }
            if (planar != null) planar.UpdateForFrame(visible && reflection == ReflectionMode.Planar);
            if (refraction != null) refraction.UpdateForFrame(nearest);
        }
    }
}
