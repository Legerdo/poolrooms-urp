using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Pools
{
    /// <summary>
    /// The submerged part of the nearest visible pool, drawn without anything above the water line from the point where the
    /// bent rays appear to come from: refraction makes them steeper than the line of sight, so traced back into the air they
    /// meet above the real eye. Drawn from there, the image contains what the rays hit, including the treads and floor that
    /// the real eye only sees because of the bend. Alpha stores the distance to that apparent eye; the water shader marches
    /// the exact rays through the image, which removes the remaining error of using a single point.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RefractionView : MonoBehaviour
    {
        const float Ior = 1.333f;
        public Camera source; public float planeHeight; public int rendererIndex = 1; public LayerMask cullingMask = ~0; public bool active = true;
        [Range(0.25f, 1.25f)] public float resolutionScale = 1f;
        [Tooltip("Extra frame around the visible water, in units of tan(angle). Covers the tilt of the waves.")] public float margin = 0.07f;

        static readonly int k_Tex = Shader.PropertyToID("_PoolsRefractTexture"), k_VP = Shader.PropertyToID("_PoolsRefractVP"), k_Params = Shader.PropertyToID("_PoolsRefractParams"), k_Eye = Shader.PropertyToID("_PoolsRefractEye");
        static readonly Vector3[] s_Dirs = new Vector3[512];
        Camera m_Camera; RenderTexture m_Texture; int m_Count;
        public RenderTexture Texture => m_Texture;
        public bool Rendering => m_Camera != null && m_Camera.enabled;

        void OnEnable()
        {
            var go = new GameObject("Refraction Camera") { hideFlags = HideFlags.DontSave }; go.transform.SetParent(transform, false); m_Camera = go.AddComponent<Camera>();
            m_Camera.enabled = false; m_Camera.allowMSAA = true; m_Camera.clearFlags = CameraClearFlags.SolidColor; m_Camera.backgroundColor = Color.clear;
            var data = m_Camera.GetUniversalAdditionalCameraData(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None; data.renderShadows = false; data.requiresColorOption = CameraOverrideOption.Off; data.requiresDepthOption = CameraOverrideOption.Off; data.SetRenderer(rendererIndex);
        }

        void OnDisable() { Shader.SetGlobalVector(k_Params, Vector4.zero); if (m_Camera != null) Destroy(m_Camera.gameObject); Release(); }
        void Release() { if (m_Texture == null) return; if (m_Camera != null) m_Camera.targetTexture = null; m_Texture.Release(); Destroy(m_Texture); m_Texture = null; }
        void Off() { m_Camera.enabled = false; Shader.SetGlobalVector(k_Params, Vector4.zero); }

        public void UpdateForFrame(WaterBody body)
        {
            float height = source != null && body != null ? source.transform.position.y - body.level : -1f;
            if (!active || body == null || height < -0.05f) { Off(); return; }
            planeHeight = body.level; var s = source.transform; Vector3 eye = s.position, f = s.forward; height = Mathf.Max(height, 0.03f);

            // apparent eye height for the middle of the water on screen
            float pitch = Mathf.Asin(Mathf.Clamp(-f.y, -1f, 1f)), half = source.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float low = Mathf.Clamp(pitch + half, 0.05f, Mathf.PI * 0.5f), high = Mathf.Clamp(pitch - half, 0.03f, low), mid = Mathf.Min((low + high) * 0.5f, 1.5f);
            float sinT = Mathf.Cos(mid) / Ior, tanT = sinT / Mathf.Sqrt(1f - sinT * sinT), lift = Mathf.Clamp(1f / (Mathf.Tan(mid) * Mathf.Max(tanT, 1e-4f)), Ior, 3.5f);
            Vector3 apparent = new Vector3(eye.x, planeHeight + Mathf.Max(height * lift, 0.10f), eye.z);

            // everything the bent rays can reach: a grid over the screen plus the visible outline of the pool
            m_Count = 0; float top = Mathf.Tan(half), right = top * source.aspect; Vector3 from = new Vector3(eye.x, planeHeight + height, eye.z);
            for (int j = 0; j <= 8; j++) for (int i = 0; i <= 12; i++)
            {
                Vector3 d = f + s.right * (right * (i / 6f - 1f)) + s.up * (top * (j / 4f - 1f)); if (d.y > -1e-4f) continue;
                Vector3 p = from + d * (height / -d.y); if (body.InFootprint(p.x, p.z)) AddRay(body, from, p, apparent);
            }
            for (int i = 0; i < 64; i++)
            {
                float k = (i % 16) / 16f; int side = i / 16;
                Vector3 p = new Vector3(side == 0 ? Mathf.Lerp(body.min.x, body.max.x, k) : side == 1 ? body.max.x : side == 2 ? Mathf.Lerp(body.max.x, body.min.x, k) : body.min.x, planeHeight, side == 0 ? body.min.z : side == 1 ? Mathf.Lerp(body.min.z, body.max.z, k) : side == 2 ? body.max.z : Mathf.Lerp(body.max.z, body.min.z, k));
                Vector3 v = source.WorldToViewportPoint(p); if (v.z > 0f && v.x > -0.03f && v.x < 1.03f && v.y > -0.03f && v.y < 1.03f) AddRay(body, from, p, apparent);
            }
            if (m_Count < 3) { Off(); return; }

            Vector3 mean = Vector3.zero; for (int i = 0; i < m_Count; i++) mean += s_Dirs[i].normalized;
            Vector3 ahead = Vector3.ProjectOnPlane(f.y < -0.9f ? s.up : f, Vector3.up).normalized; var rotation = Quaternion.LookRotation(mean.normalized, Vector3.up + ahead); var inverse = Quaternion.Inverse(rotation);
            Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
            for (int i = 0; i < m_Count; i++) { Vector3 d = inverse * s_Dirs[i]; if (d.z < 1e-4f) d.z = 1e-4f; Vector2 t = new Vector2(Mathf.Clamp(d.x / d.z, -4f, 4f), Mathf.Clamp(d.y / d.z, -4f, 4f)); lo = Vector2.Min(lo, t); hi = Vector2.Max(hi, t); }
            lo -= Vector2.one * margin; hi += Vector2.one * margin;

            int w = Mathf.Max(64, Mathf.RoundToInt(source.pixelWidth * resolutionScale)), h = Mathf.Max(64, Mathf.RoundToInt(source.pixelHeight * resolutionScale));
            if (m_Texture == null || m_Texture.width != w || m_Texture.height != h)
            {
                Release(); m_Texture = new RenderTexture(new RenderTextureDescriptor(w, h, GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormat.D32_SFloat) { msaaSamples = 4 }) { name = "Pools Submerged View", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; m_Texture.Create();
            }
            m_Camera.enabled = true; m_Camera.transform.SetPositionAndRotation(apparent, rotation); m_Camera.cullingMask = cullingMask; m_Camera.targetTexture = m_Texture; m_Camera.depth = source.depth - 9f;
            const float n = 0.03f; m_Camera.nearClipPlane = n; m_Camera.farClipPlane = source.farClipPlane;
            Matrix4x4 open = Matrix4x4.Frustum(lo.x * n, hi.x * n, lo.y * n, hi.y * n, n, source.farClipPlane); m_Camera.projectionMatrix = open; Matrix4x4 view = m_Camera.worldToCameraMatrix;
            Vector3 cp = view.MultiplyPoint(new Vector3(apparent.x, planeHeight + 0.02f, apparent.z)), cn = view.MultiplyVector(Vector3.down).normalized; m_Camera.projectionMatrix = m_Camera.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));
            Shader.SetGlobalTexture(k_Tex, m_Texture); Shader.SetGlobalMatrix(k_VP, open * view); Shader.SetGlobalVector(k_Eye, apparent); Shader.SetGlobalVector(k_Params, new Vector4(1f, planeHeight, body.Index, 0f));
        }

        void AddRay(WaterBody body, Vector3 eye, Vector3 p, Vector3 apparent)
        {
            if (m_Count + 2 > s_Dirs.Length) return;
            Vector3 d = (p - eye).normalized; float e = 1f / Ior, c = -d.y, k = Mathf.Sqrt(1f - e * e * (1f - c * c)); Vector3 t = d * e; t.y += e * c - k;
            float end = (body.min.y - planeHeight) / t.y;
            if (t.x != 0f) end = Mathf.Min(end, ((t.x > 0f ? body.max.x : body.min.x) - p.x) / t.x); if (t.z != 0f) end = Mathf.Min(end, ((t.z > 0f ? body.max.z : body.min.z) - p.z) / t.z);
            s_Dirs[m_Count++] = p - apparent; s_Dirs[m_Count++] = p + t * Mathf.Max(end, 0f) - apparent;
        }
    }
}
