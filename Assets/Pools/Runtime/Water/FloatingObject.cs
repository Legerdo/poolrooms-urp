using UnityEngine;

namespace Pools
{
    /// <summary>Rides the same wave function as the surface and drifts on a slow closed path. Lit by adaptive probes only.</summary>
    public sealed class FloatingObject : MonoBehaviour
    {
        public WaterBody body; public Vector3 centre; public Vector2 drift = new Vector2(1.6f, 6f); public float draft = 0.02f, period = 210f;

        void LateUpdate()
        {
            if (body == null || WaterSystem.Instance == null) return; float t = WaterSystem.Instance.WaterTime, a = t / period * 2 * Mathf.PI;
            float x = centre.x + Mathf.Sin(a) * drift.x, z = centre.z + Mathf.Sin(a * 2f + 0.6f) * drift.y * 0.5f; const float e = 0.3f;
            float h = body.SurfaceHeight(x, z, t), hx = body.SurfaceHeight(x + e, z, t) - body.SurfaceHeight(x - e, z, t), hz = body.SurfaceHeight(x, z + e, t) - body.SurfaceHeight(x, z - e, t);
            transform.SetPositionAndRotation(new Vector3(x, h - draft, z), Quaternion.FromToRotation(Vector3.up, new Vector3(-hx, 2 * e, -hz)) * Quaternion.Euler(0, t * 1.7f, 0));
        }
    }
}
