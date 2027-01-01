using UnityEngine;

namespace Pools
{
    /// <summary>A looping source that stays in the world. <see cref="AudioDirector"/> moves its voice to where it is heard from.</summary>
    public sealed class SoundEmitter : MonoBehaviour
    {
        public AudioClip clip; [Range(0, 1)] public float volume = 0.3f; public float minDistance = 0.8f, maxDistance = 30f; public bool underwater;
        [Tooltip("When the two ends differ the source is a line; the nearest point is heard.")] public Vector3 lineA, lineB;
        public Vector3 PositionFor(Vector3 listener)
        {
            Vector3 ab = lineB - lineA; if (ab.sqrMagnitude < 0.01f) return transform.position;
            return lineA + ab * Mathf.Clamp01(Vector3.Dot(listener - lineA, ab) / ab.sqrMagnitude);
        }
    }
}
