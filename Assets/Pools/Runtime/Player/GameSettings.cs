using UnityEngine;

namespace Pools
{
    public static class GameSettings
    {
        public const float DefaultFov = 68f;
        public static float Sensitivity { get => PlayerPrefs.GetFloat("sensitivity", 1f); set => PlayerPrefs.SetFloat("sensitivity", Mathf.Clamp(value, 0.1f, 4f)); }
        /// <summary>Vertical field of view in degrees.</summary>
        public static float Fov { get => PlayerPrefs.GetFloat("fov", DefaultFov); set => PlayerPrefs.SetFloat("fov", Mathf.Clamp(value, 50f, 95f)); }
        public static float Volume { get => PlayerPrefs.GetFloat("volume", 0.9f); set => PlayerPrefs.SetFloat("volume", Mathf.Clamp01(value)); }
    }
}
