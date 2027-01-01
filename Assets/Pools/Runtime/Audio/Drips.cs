using System;
using UnityEngine;

namespace Pools
{
    /// <summary>Condensation falling into the water: each drop is one water event, so its ring and its sound coincide.</summary>
    public sealed class Drips : MonoBehaviour
    {
        [Serializable] public struct Spot { public Vector3 position; public float meanInterval, strength; public WaterBody body; }
        public Spot[] spots = Array.Empty<Spot>(); float[] m_Next; System.Random m_Random = new System.Random(4242);

        void Start() { m_Next = new float[spots.Length]; for (int i = 0; i < m_Next.Length; i++) m_Next[i] = Time.time + Interval(i); }
        float Interval(int i) => spots[i].meanInterval * (0.45f + 1.1f * (float)m_Random.NextDouble());

        void Update()
        {
            for (int i = 0; i < spots.Length; i++)
            {
                if (Time.time < m_Next[i]) continue; m_Next[i] = Time.time + Interval(i); var s = spots[i]; if (WaterSystem.Instance == null) continue;
                Vector3 p = s.position + new Vector3((float)m_Random.NextDouble() - 0.5f, 0, (float)m_Random.NextDouble() - 0.5f) * 0.10f; WaterSystem.Instance.Disturb(WaterEventKind.Drip, p, s.strength, s.body);
            }
        }
    }
}
