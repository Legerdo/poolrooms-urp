using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Pools
{
    /// <summary>
    /// One mirrored camera for one horizontal plane. The main pool and the deep tank are connected vessels with the same
    /// level, so a single image serves both. The camera uses a rotated (not mirrored) basis, which flips the image
    /// vertically instead of flipping triangle winding; the projection matrix hides that from the shader.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlanarReflection : MonoBehaviour
    {
        public Camera source;
        public float planeHeight;
        [Tooltip("Index of the light renderer (no SSR, no AO, no underwater pass) in the URP asset.")] public int rendererIndex = 1;
        [Range(0.25f, 1f)] public float resolutionScale = 0.75f;
        [Tooltip("Extra field of view so that wave-bent rays stay inside the image.")] public float fovScale = 1.12f;
        public LayerMask cullingMask = ~0;
        public bool active = true;

        static readonly int k_Tex = Shader.PropertyToID("_PoolsPlanarTexture"), k_VP = Shader.PropertyToID("_PoolsPlanarVP"), k_Params = Shader.PropertyToID("_PoolsPlanarParams");
        Camera m_Camera; RenderTexture m_Texture;

        public RenderTexture Texture => m_Texture;
        public Camera ReflectionCamera => m_Camera;

        void OnEnable()
        {
            var go = new GameObject("Planar Reflection Camera") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            m_Camera = go.AddComponent<Camera>();
            m_Camera.enabled = false; m_Camera.allowMSAA = true; m_Camera.clearFlags = CameraClearFlags.SolidColor; m_Camera.backgroundColor = Color.black;
            var data = m_Camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None; data.renderShadows = false;
            data.requiresColorOption = CameraOverrideOption.Off; data.requiresDepthOption = CameraOverrideOption.Off;
            data.SetRenderer(rendererIndex);
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(k_Params, Vector4.zero);
            if (m_Camera != null) Destroy(m_Camera.gameObject);
            Release();
        }

        void Release()
        {
            if (m_Texture == null) return;
            if (m_Camera != null) m_Camera.targetTexture = null;
            m_Texture.Release(); Destroy(m_Texture); m_Texture = null;
        }

        void EnsureTexture(int w, int h)
        {
            if (m_Texture != null && m_Texture.width == w && m_Texture.height == h) return;
            Release();
            m_Texture = new RenderTexture(new RenderTextureDescriptor(w, h, GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormat.D32_SFloat) { msaaSamples = 4, useMipMap = true, autoGenerateMips = true })
            { name = "Pools Planar Reflection", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            m_Texture.Create();
        }

        /// <summary>Called by the view after the main camera reached its final pose for the frame.</summary>
        public void UpdateForFrame(bool planeVisible)
        {
            bool on = active && planeVisible && source != null;
            m_Camera.enabled = on;
            if (!on) { Shader.SetGlobalVector(k_Params, Vector4.zero); return; }

            int w = Mathf.Max(64, Mathf.RoundToInt(source.pixelWidth * resolutionScale)), h = Mathf.Max(64, Mathf.RoundToInt(source.pixelHeight * resolutionScale));
            EnsureTexture(w, h);

            Vector3 p = source.transform.position, f = source.transform.forward, u = source.transform.up;
            bool below = p.y < planeHeight;
            p.y = 2f * planeHeight - p.y; f.y = -f.y; u.y = -u.y;
            var t = m_Camera.transform;
            t.SetPositionAndRotation(p, Quaternion.LookRotation(f, -u));

            float half = Mathf.Tan(source.fieldOfView * 0.5f * Mathf.Deg2Rad) * fovScale;
            m_Camera.fieldOfView = 2f * Mathf.Atan(half) * Mathf.Rad2Deg;
            m_Camera.aspect = source.aspect; m_Camera.nearClipPlane = 0.03f; m_Camera.farClipPlane = source.farClipPlane;
            m_Camera.cullingMask = cullingMask; m_Camera.targetTexture = m_Texture; m_Camera.depth = source.depth - 10f;

            m_Camera.ResetProjectionMatrix();
            Matrix4x4 unclipped = m_Camera.projectionMatrix;
            // keep only the side the viewer is on: what lies beyond the mirror belongs to the refracted image
            Vector3 n = below ? Vector3.down : Vector3.up;
            Matrix4x4 view = m_Camera.worldToCameraMatrix;
            Vector3 cp = view.MultiplyPoint(new Vector3(0f, planeHeight - n.y * 0.02f, 0f)), cn = view.MultiplyVector(n).normalized;
            if (Mathf.Abs(Vector3.Dot(cp, cn)) > 0.02f) m_Camera.projectionMatrix = m_Camera.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));

            Shader.SetGlobalTexture(k_Tex, m_Texture);
            Shader.SetGlobalMatrix(k_VP, unclipped * view);     // GL convention: uv = ndc * 0.5 + 0.5 in texture space
            Shader.SetGlobalVector(k_Params, new Vector4(1f, planeHeight, below ? 1f : 0f, 4f));
        }
    }
}
