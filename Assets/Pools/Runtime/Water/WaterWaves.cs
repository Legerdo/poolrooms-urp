using UnityEngine;

namespace Pools
{
    /// <summary>
    /// The one wave definition. The same constants are uploaded to the GPU (PoolsWater.hlsl) and evaluated here,
    /// so the rendered surface height and the height used for entry / exit tests cannot drift apart.
    /// Deep water dispersion, isotropic directions, fixed seed.
    /// </summary>
    public static class WaterWaves
    {
        public const int SwellCount = 10;    // displaces the mesh and decides entry / exit
        public const int DetailCount = 22;   // slope only
        public const int CapillaryCount = 10; // slope only, 0.14 m and shorter: breaks up hard reflection outlines near the viewer
        public const int Count = SwellCount + DetailCount + CapillaryCount;

        // x = kx, y = kz, z = omega, w = phase
        public static readonly Vector4[] Direction = new Vector4[Count];
        // x = height amplitude (m), y = |k|, z = slope amplitude
        public static readonly Vector4[] Amplitude = new Vector4[Count];

        static WaterWaves()
        {
            var rng = new System.Random(6000);
            for (int i = 0; i < SwellCount + DetailCount; i++)
            {
                bool swell = i < SwellCount;
                float t = swell ? i / (float)(SwellCount - 1) : (i - SwellCount) / (float)(DetailCount - 1);
                float jitter = 1f + 0.12f * ((float)rng.NextDouble() - 0.5f);
                float lambda = (swell ? Mathf.Lerp(4.2f, 1.15f, Mathf.Pow(t, 0.8f)) : 1.05f * Mathf.Pow(0.16f / 1.05f, t)) * jitter;
                float k = 2f * Mathf.PI / lambda;
                // golden angle spacing keeps the sum free of a dominant direction
                float a = i * 2.39996323f + 0.35f * ((float)rng.NextDouble() - 0.5f);
                float slope = swell ? Mathf.Lerp(0.0055f, 0.0150f, t) : Mathf.Lerp(0.0165f, 0.0042f, Mathf.Pow(t, 0.7f));
                float omega = Mathf.Sqrt(9.81f * k + 7.3e-5f * k * k * k);
                Direction[i] = new Vector4(Mathf.Cos(a) * k, Mathf.Sin(a) * k, omega, (float)rng.NextDouble() * 2f * Mathf.PI);
                Amplitude[i] = new Vector4(slope / k, k, slope, 0f);
            }
            for (int i = SwellCount + DetailCount; i < Count; i++)
            {
                float t = (i - SwellCount - DetailCount) / (float)(CapillaryCount - 1), lambda = 0.14f * Mathf.Pow(0.045f / 0.14f, t) * (1f + 0.12f * ((float)rng.NextDouble() - 0.5f));
                float k = 2f * Mathf.PI / lambda, a = i * 2.39996323f + 0.35f * ((float)rng.NextDouble() - 0.5f), slope = Mathf.Lerp(0.0028f, 0.0016f, t);
                Direction[i] = new Vector4(Mathf.Cos(a) * k, Mathf.Sin(a) * k, Mathf.Sqrt(9.81f * k + 7.3e-5f * k * k * k), (float)rng.NextDouble() * 2f * Mathf.PI);
                Amplitude[i] = new Vector4(slope / k, k, slope, 0f);
            }
        }

        /// <summary>Vertical displacement in metres relative to the still level, for a body with the given wave scale.</summary>
        public static float Height(float x, float z, float time, float scale)
        {
            float h = 0f;
            for (int i = 0; i < SwellCount; i++)
            {
                Vector4 d = Direction[i];
                h += Amplitude[i].x * Mathf.Sin(d.x * x + d.y * z - d.z * time + d.w);
            }
            return h * scale;
        }

        /// <summary>Upper bound of |Height| for a wave scale of 1.</summary>
        public static float MaxHeight
        {
            get { float s = 0f; for (int i = 0; i < SwellCount; i++) s += Amplitude[i].x; return s; }
        }
    }
}
