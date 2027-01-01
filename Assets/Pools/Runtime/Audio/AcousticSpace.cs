using System;
using UnityEngine;

namespace Pools
{
    /// <summary>Room acoustics and the openings between rooms. Pure data plus geometry; no Unity audio objects.</summary>
    [CreateAssetMenu(menuName = "Pools/Acoustic Space")]
    public sealed class AcousticSpace : ScriptableObject
    {
        [Serializable] public struct Zone
        {
            public string name; public Vector3 min, max;
            [Tooltip("s")] public float decay; [Range(0.1f, 2f)] public float decayHF;
            [Tooltip("mB")] public float room, roomHF, reflections, reverb; [Tooltip("s")] public float reflectionsDelay, reverbDelay;
            [Range(0, 1)] public float airHall, airCorridor, airTank, lapping;
        }
        [Serializable] public struct Portal { public int a, b; public Vector3 centre; }

        public Zone[] zones = Array.Empty<Zone>(); public Portal[] portals = Array.Empty<Portal>();

        /// <summary>Distance from p to a zone box (0 inside).</summary>
        public float Distance(int zone, Vector3 p) { var z = zones[zone]; return Vector3.Distance(p, Vector3.Max(z.min, Vector3.Min(z.max, p))); }

        public int ZoneOf(Vector3 p) { int best = 0; float d = float.MaxValue; for (int i = 0; i < zones.Length; i++) { float q = Distance(i, p); if (q < d) { d = q; best = i; } } return best; }

        public struct Path { public Vector3 Towards; public float Length, Bend; public int Portals; }

        /// <summary>Shortest way for sound from s to the listener through the openings. Towards = first opening (or the source).</summary>
        public Path Trace(Vector3 listener, Vector3 source)
        {
            var best = new Path { Length = float.MaxValue, Towards = source }; Walk(listener, listener, Vector3.zero, source, ZoneOf(listener), ZoneOf(source), 0, 0, 0, Vector3.zero, 0, ref best);
            return best.Length == float.MaxValue ? new Path { Towards = source, Length = Vector3.Distance(listener, source), Bend = 1, Portals = 3 } : best;
        }

        void Walk(Vector3 listener, Vector3 at, Vector3 dir, Vector3 source, int zone, int goal, uint visited, float length, float bend, Vector3 first, int portalsUsed, ref Path best)
        {
            if (length >= best.Length) return;
            if (zone == goal)
            {
                Vector3 leg = source - at; float total = length + leg.magnitude; float b = bend + (portalsUsed > 0 ? Turn(dir, leg) : 0);
                if (total < best.Length) best = new Path { Length = total, Towards = portalsUsed > 0 ? first : source, Bend = Mathf.Clamp01(b), Portals = portalsUsed }; return;
            }
            visited |= 1u << zone;
            for (int i = 0; i < portals.Length; i++)
            {
                var p = portals[i]; int next = p.a == zone ? p.b : p.b == zone ? p.a : -1; if (next < 0 || (visited & (1u << next)) != 0) continue;
                Vector3 leg = p.centre - at; Walk(listener, p.centre, leg, source, next, goal, visited, length + leg.magnitude, bend + (portalsUsed > 0 ? Turn(dir, leg) : 0), portalsUsed > 0 ? first : p.centre, portalsUsed + 1, ref best);
            }
        }

        /// <summary>0 straight through an opening, 1 a full U turn.</summary>
        static float Turn(Vector3 a, Vector3 b) => a.sqrMagnitude < 0.01f || b.sqrMagnitude < 0.01f ? 0 : (1 - Vector3.Dot(a.normalized, b.normalized)) * 0.5f;
    }
}
