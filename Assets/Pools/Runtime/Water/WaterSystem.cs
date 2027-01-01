using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pools
{
    public enum WaterEventKind { Step, Wade, Enter, Exit, Submerge, Surface, Drip }

    /// <summary>One disturbance of a water surface. Ripples, sound and player state all originate from this record.</summary>
    public readonly struct WaterEvent
    {
        public readonly WaterEventKind Kind; public readonly Vector3 Position; public readonly float Strength; public readonly WaterBody Body; public readonly float Time;
        public WaterEvent(WaterEventKind kind, Vector3 position, float strength, WaterBody body, float time) { Kind = kind; Position = position; Strength = strength; Body = body; Time = time; }
    }

    /// <summary>Owns water time, the ripple ring buffer and the upload of all shared shader globals.</summary>
    [ExecuteAlways, DefaultExecutionOrder(-500), DisallowMultipleComponent]
    public sealed class WaterSystem : MonoBehaviour
    {
        public const int MaxBodies = 8, MaxRipples = 32, MaxPuddles = 8;
        const float RippleLife = 6f;

        public static WaterSystem Instance { get; private set; }
        /// <summary>Raised once per disturbance, after the ripple was registered.</summary>
        public static event Action<WaterEvent> Disturbed;

        [Tooltip("Thin films of water on dry floors. xy = centre XZ, z = radius, w = amount.")]
        public Vector4[] puddles = Array.Empty<Vector4>();
        [Range(0, 1.5f)] public float causticStrength = 0.55f;
        [Range(0, 1f)] public float ceilingCausticStrength = 0.16f;

        /// <summary>Water clock. Driven by game time so captures at a fixed step are reproducible.</summary>
        public float WaterTime { get; private set; }

        readonly Vector4[] m_Min = new Vector4[MaxBodies], m_Max = new Vector4[MaxBodies], m_Absorb = new Vector4[MaxBodies], m_Scatter = new Vector4[MaxBodies];
        readonly Vector4[] m_Ripples = new Vector4[MaxRipples], m_RippleData = new Vector4[MaxRipples], m_Puddles = new Vector4[MaxPuddles];
        int m_Next;

        static class ID
        {
            public static readonly int BodyCount = Shader.PropertyToID("_PoolsBodyCount"), BodyMin = Shader.PropertyToID("_PoolsBodyMin"), BodyMax = Shader.PropertyToID("_PoolsBodyMax"),
                Absorb = Shader.PropertyToID("_PoolsBodyAbsorb"), Scatter = Shader.PropertyToID("_PoolsBodyScatter"), Time = Shader.PropertyToID("_PoolsTime"),
                WaveDir = Shader.PropertyToID("_PoolsWaveDir"), WaveAmp = Shader.PropertyToID("_PoolsWaveAmp"), Ripples = Shader.PropertyToID("_PoolsRipples"), RippleData = Shader.PropertyToID("_PoolsRippleData"),
                RippleCount = Shader.PropertyToID("_PoolsRippleCount"), Puddles = Shader.PropertyToID("_PoolsPuddles"), PuddleCount = Shader.PropertyToID("_PoolsPuddleCount"), Caustics = Shader.PropertyToID("_PoolsCaustics");
        }

        void OnEnable()
        {
            Instance = this;
            ClearRipples();
            Upload();
        }

        void OnDisable() { if (Instance == this) Instance = null; }

        public void ClearRipples()
        {
            for (int i = 0; i < MaxRipples; i++) m_Ripples[i] = new Vector4(0, 0, -1000f, 0);
        }

        public void ResetClock(float time = 0f) { WaterTime = time; ClearRipples(); }

        void Update()
        {
            if (Application.isPlaying) WaterTime += Time.deltaTime;
        }

        void LateUpdate() => Upload();

        /// <summary>Registers a disturbance: one ripple packet on the GPU and one notification for sound.</summary>
        public void Disturb(WaterEventKind kind, Vector3 position, float strength, WaterBody body)
        {
            strength = Mathf.Clamp01(strength);
            float level = body != null ? body.level : position.y;
            m_Ripples[m_Next] = new Vector4(position.x, position.z, WaterTime, Mathf.Lerp(0.0008f, 0.0075f, strength));
            m_RippleData[m_Next] = new Vector4(level, Mathf.Lerp(0.075f, 0.30f, strength), body != null ? 1f : 0f, 0f);
            m_Next = (m_Next + 1) % MaxRipples;
            Disturbed?.Invoke(new WaterEvent(kind, position, strength, body, WaterTime));
        }

        public int ActiveRipples
        {
            get { int n = 0; foreach (var r in m_Ripples) if (WaterTime - r.z < RippleLife && r.w > 0) n++; return n; }
        }

        public void Upload()
        {
            int n = Mathf.Min(WaterBody.All.Count, MaxBodies);
            for (int i = 0; i < n; i++)
            {
                var b = WaterBody.All[i];
                m_Min[i] = new Vector4(b.min.x, b.min.y, b.min.z, b.level);
                m_Max[i] = new Vector4(b.max.x, b.openSurface ? b.level : b.max.y, b.max.z, b.openSurface ? b.waveScale : 0f);
                m_Absorb[i] = new Vector4(b.absorption.x, b.absorption.y, b.absorption.z, b.scattering);
                Color s = b.inscatter;   // authored in linear HDR
                m_Scatter[i] = new Vector4(s.r, s.g, s.b, b.openSurface ? 1f : 0f);
            }
            Shader.SetGlobalInteger(ID.BodyCount, n);
            Shader.SetGlobalVectorArray(ID.BodyMin, m_Min); Shader.SetGlobalVectorArray(ID.BodyMax, m_Max);
            Shader.SetGlobalVectorArray(ID.Absorb, m_Absorb); Shader.SetGlobalVectorArray(ID.Scatter, m_Scatter);
            Shader.SetGlobalFloat(ID.Time, WaterTime);
            Shader.SetGlobalVectorArray(ID.WaveDir, WaterWaves.Direction); Shader.SetGlobalVectorArray(ID.WaveAmp, WaterWaves.Amplitude);
            Shader.SetGlobalVectorArray(ID.Ripples, m_Ripples); Shader.SetGlobalVectorArray(ID.RippleData, m_RippleData);
            Shader.SetGlobalInteger(ID.RippleCount, Application.isPlaying && ActiveRipples > 0 ? MaxRipples : 0);
            int p = Mathf.Min(puddles.Length, MaxPuddles);
            for (int i = 0; i < p; i++) m_Puddles[i] = puddles[i];
            Shader.SetGlobalVectorArray(ID.Puddles, m_Puddles); Shader.SetGlobalInteger(ID.PuddleCount, p);
            Shader.SetGlobalVector(ID.Caustics, new Vector4(causticStrength, ceilingCausticStrength, 0, 0));
        }

        /// <summary>True when a dry floor point is covered by a puddle film (used for footsteps).</summary>
        public bool InPuddle(Vector3 p)
        {
            foreach (var q in puddles)
                if ((new Vector2(p.x, p.z) - new Vector2(q.x, q.y)).sqrMagnitude < q.z * q.z * 0.8f) return true;
            return false;
        }
    }
}
