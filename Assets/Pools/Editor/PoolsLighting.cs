using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Pools.EditorTools
{
    public static class PoolsLighting
    {
        public static void AddProbeVolume(Transform parent, Bounds b)
        {
            var g = new GameObject("Adaptive Probe Volume"); g.transform.SetParent(parent, false); g.transform.position = b.center;
            var v = g.AddComponent<ProbeVolume>(); v.mode = ProbeVolume.Mode.Local; v.size = b.size; v.fillEmptySpaces = false;
        }

        /// <summary>Preview keeps the same light setup and only lowers sample counts and texel density.</summary>
        public static LightingSettings Apply(Scene scene, float texelsPerMetre, bool preview = false)
        {
            if (preview) texelsPerMetre *= 0.5f;
            RenderSettings.skybox = null; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.black; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.reflectionIntensity = 1; RenderSettings.fog = false; RenderSettings.sun = null;
            string path = $"{PoolsAssets.Settings}/{(string.IsNullOrEmpty(scene.name) ? "Level" : scene.name)}_Lighting.lighting";
            var s = new LightingSettings { name = Path.GetFileNameWithoutExtension(path), bakedGI = true, realtimeGI = false, autoGenerate = false, lightmapper = LightingSettings.Lightmapper.ProgressiveGPU, mixedBakeMode = MixedLightingMode.IndirectOnly,
                directSampleCount = preview ? 32 : 64, indirectSampleCount = preview ? 192 : 768, environmentSampleCount = 16, lightProbeSampleCountMultiplier = 2f, maxBounces = 8, minBounces = 3, lightmapResolution = texelsPerMetre, lightmapPadding = 4, lightmapMaxSize = 2048, directionalityMode = LightmapsMode.CombinedDirectional,
                lightmapCompression = LightmapCompression.HighQuality, ao = false, filteringMode = LightingSettings.FilterMode.Advanced, denoiserTypeDirect = LightingSettings.DenoiserType.OpenImage, denoiserTypeIndirect = LightingSettings.DenoiserType.OpenImage, filterTypeDirect = LightingSettings.FilterType.None, filterTypeIndirect = LightingSettings.FilterType.None };
            if (AssetDatabase.LoadAssetAtPath<LightingSettings>(path) is LightingSettings old) { EditorUtility.CopySerialized(s, old); s = old; } else AssetDatabase.CreateAsset(s, path);
            Lightmapping.SetLightingSettingsForScene(scene, s); return s;
        }

        /// <summary>"OK ..." only when lightmaps, adaptive probe cells and every reflection probe of the open scene really exist.</summary>
        public static string Verify()
        {
            int lm = LightmapSettings.lightmaps.Length, missing = 0, probes = 0;
            foreach (var p in Object.FindObjectsByType<ReflectionProbe>()) { probes++; if (p.bakedTexture == null) missing++; }
            string dir = Path.ChangeExtension(SceneManager.GetActiveScene().path, null); long cells = 0;
            if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*CellData.bytes")) cells += new FileInfo(f).Length;
            bool ok = lm > 0 && missing == 0 && probes > 0 && cells > 0;
            return $"{(ok ? "OK" : "INCOMPLETE")} lightmaps {lm}, reflection probes {probes - missing}/{probes}, APV cell bytes {cells}";
        }

        [MenuItem("Pools/Bake Open Scene")]
        public static void Bake() { if (!Lightmapping.BakeAsync()) Debug.LogError("Bake did not start"); }
    }
}
