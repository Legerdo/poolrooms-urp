using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Pools.EditorTools
{
    /// <summary>Render pipeline assets, texture import rules and materials. Re-runnable.</summary>
    public static class PoolsAssets
    {
        public const string Root = "Assets/Pools", Settings = Root + "/Settings", Art = Root + "/Art", Tex = Art + "/Textures", Mat = Art + "/Materials";
        public const string PipelinePath = Settings + "/Pools_URP.asset", MainRendererPath = Settings + "/Pools_Renderer.asset", MirrorRendererPath = Settings + "/Pools_Renderer_Mirror.asset", ProfilePath = Settings + "/Pools_Look.asset";

        [MenuItem("Pools/1. Configure Project")]
        public static void Configure()
        {
            Directory.CreateDirectory(Settings); Directory.CreateDirectory(Mat);
            ConfigurePipeline(); ImportTextures(); BuildMaterials(); BuildProfile();
            AssetDatabase.SaveAssets();
        }

        static T LoadOrCopy<T>(string path, string from) where T : Object
        {
            if (AssetDatabase.LoadAssetAtPath<T>(path) == null) AssetDatabase.CopyAsset(from, path);
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        static void Set(SerializedObject so, string prop, object value)
        {
            var p = so.FindProperty(prop); if (p == null) throw new System.Exception($"{so.targetObject.name}: no property {prop}");
            switch (value)
            {
                case bool b: if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = b; else p.intValue = b ? 1 : 0; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case Object o: p.objectReferenceValue = o; break;
            }
        }

        static T Feature<T>(UniversalRendererData data) where T : ScriptableRendererFeature
        {
            var f = data.rendererFeatures.OfType<T>().FirstOrDefault(); if (f != null) return f;
            f = ScriptableObject.CreateInstance<T>(); f.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(f, data);
            data.rendererFeatures.Add(f); AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out long id);
            var so = new SerializedObject(data); var map = so.FindProperty("m_RendererFeatureMap"); so.Update(); map.arraySize = data.rendererFeatures.Count; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id; so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data); return f;
        }

        static void ConfigurePipeline()
        {
            var main = LoadOrCopy<UniversalRendererData>(MainRendererPath, "Assets/Settings/PC_Renderer.asset");
            Feature<ScreenSpaceReflectionRendererFeature>(main).afterOpaque = false;
            Feature<UnderwaterFeature>(main).shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/PoolsUnderwater.shader");
            main.renderingMode = RenderingMode.ForwardPlus; EditorUtility.SetDirty(main);

            bool fresh = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(MirrorRendererPath) == null;
            var mirror = LoadOrCopy<UniversalRendererData>(MirrorRendererPath, "Assets/Settings/PC_Renderer.asset");
            if (fresh)
            {
                foreach (var f in mirror.rendererFeatures.ToArray()) Object.DestroyImmediate(f, true);
                mirror.rendererFeatures.Clear(); var ms = new SerializedObject(mirror); ms.FindProperty("m_RendererFeatureMap").arraySize = 0; ms.ApplyModifiedPropertiesWithoutUndo();
            }
            mirror.renderingMode = RenderingMode.ForwardPlus; EditorUtility.SetDirty(mirror);

            var rp = LoadOrCopy<UniversalRenderPipelineAsset>(PipelinePath, "Assets/Settings/PC_RPAsset.asset");
            var so = new SerializedObject(rp); var list = so.FindProperty("m_RendererDataList"); list.arraySize = 2;
            list.GetArrayElementAtIndex(0).objectReferenceValue = main; list.GetArrayElementAtIndex(1).objectReferenceValue = mirror;
            Set(so, "m_DefaultRendererIndex", 0); Set(so, "m_RequireDepthTexture", true); Set(so, "m_RequireOpaqueTexture", true); Set(so, "m_OpaqueDownsampling", 0);
            Set(so, "m_SupportsHDR", true); Set(so, "m_MSAA", 1); Set(so, "m_RenderScale", 1f); Set(so, "m_LightProbeSystem", 1);
            Set(so, "m_MainLightShadowsSupported", false); Set(so, "m_AdditionalLightShadowsSupported", false); Set(so, "m_SoftShadowsSupported", false); Set(so, "m_SupportsLightCookies", false); Set(so, "m_SupportsLightLayers", false);
            Set(so, "m_ReflectionProbeBlending", true); Set(so, "m_ReflectionProbeBoxProjection", true); Set(so, "m_ReflectionProbeAtlas", true);
            Set(so, "m_SupportDataDrivenLensFlare", false); Set(so, "m_SupportScreenSpaceLensFlare", false); Set(so, "m_UseAdaptivePerformance", false); Set(so, "m_ColorGradingMode", 1);
            so.ApplyModifiedPropertiesWithoutUndo();

            GraphicsSettings.defaultRenderPipeline = rp;
            // Windows only project: one quality level, so no mobile pipeline asset or its shader variants end up in the build
            var q = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]); var levels = q.FindProperty("m_QualitySettings");
            for (int i = levels.arraySize - 1; i >= 0; i--) if (levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "Mobile") levels.DeleteArrayElementAtIndex(i);
            levels.GetArrayElementAtIndex(0).FindPropertyRelative("name").stringValue = "PC";
            levels.GetArrayElementAtIndex(0).FindPropertyRelative("customRenderPipeline").objectReferenceValue = rp; levels.GetArrayElementAtIndex(0).FindPropertyRelative("vSyncCount").intValue = 1;
            levels.GetArrayElementAtIndex(0).FindPropertyRelative("anisotropicTextures").intValue = 2;
            q.FindProperty("m_CurrentQuality").intValue = 0; q.ApplyModifiedPropertiesWithoutUndo(); QualitySettings.SetQualityLevel(0);

            PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.companyName = "Independent"; PlayerSettings.productName = "Poolrooms"; PlayerSettings.runInBackground = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12 });
            PlayerSettings.enableFrameTimingStats = true; PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.defaultIsNativeResolution = true; PlayerSettings.resizableWindow = true;
        }

        static void ImportTextures()
        {
            foreach (var path in Directory.GetFiles(Tex, "*.png").Select(p => p.Replace('\\', '/')))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path); if (ti == null) continue;
                bool normal = path.Contains("_Normal"), mask = path.Contains("_Mask");
                var want = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7; var cur = ti.GetPlatformTextureSettings("Standalone");
                if (cur.overridden && cur.format == want && ti.anisoLevel == 16 && ti.sRGBTexture == (!normal && !mask) && ti.textureType == (normal ? TextureImporterType.NormalMap : TextureImporterType.Default)) continue;
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.sRGBTexture = !normal && !mask;
                ti.alphaSource = mask ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None; ti.alphaIsTransparency = false;
                ti.mipmapEnabled = true; ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter; ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 16; ti.maxTextureSize = 2048; ti.wrapMode = TextureWrapMode.Repeat;
                var ps = ti.GetPlatformTextureSettings("Standalone"); ps.overridden = true; ps.maxTextureSize = 2048; ps.format = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7; ti.SetPlatformTextureSettings(ps);
                ti.SaveAndReimport();
            }
        }

        static Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/{n}.png");
        static Color S(float r, float g, float b) => new Color(r, g, b);      // sRGB authored

        public static Material Surface(string name, string set, float metresU, float metresV, Color a, Color b, Color grout, float tile, float variation, float tilt, float smooth, float water, float metallic = 0, float bump = 1)
        {
            string path = $"{Mat}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); var shader = Shader.Find("Pools/Surface");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            if (set != null) { m.SetTexture("_BaseMap", T($"T_{set}_BaseColor")); m.SetTexture("_BumpMap", T($"T_{set}_Normal")); m.SetTexture("_MaskMap", T($"T_{set}_Mask")); }
            m.SetTextureScale("_BaseMap", new Vector2(1f / metresU, 1f / metresV));
            m.SetColor("_BaseColor", a); m.SetColor("_BaseColorB", b); m.SetColor("_GroutColor", grout);
            m.SetFloat("_TileSize", tile); m.SetFloat("_ColorVariation", variation); m.SetFloat("_TileTilt", tilt); m.SetFloat("_SmoothnessScale", smooth); m.SetFloat("_WaterContact", water); m.SetFloat("_Metallic", metallic); m.SetFloat("_BumpScale", bump);
            if (set == null) m.SetColor("_GroutColor", a);       // no mask map: the default white mask reads as "joint everywhere"
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(m); return m;
        }

        public static Material Emissive(string name, Color radiance)
        {
            var m = Surface(name, null, 1, 1, Color.black, Color.black, Color.black, 0, 0, 0, 0.3f, 0); m.SetColor("_EmissionColor", radiance); return m;
        }

        public enum M { Wall, Floor, Basin, Mosaic, Ceiling, Lane, Grate, WallC, BasinC, CorridorWall, Metal, Rubber, Door, MosaicWhite, White, MosaicPale, Count }
        public static List<Material> All()
        {
            var l = new List<Material>(); for (M m = 0; m < M.Count; m++) l.Add(AssetDatabase.LoadAssetAtPath<Material>($"{Mat}/M_{m}.mat")); return l;
        }

        static void BuildMaterials()
        {
            Color grout = S(0.70f, 0.695f, 0.66f), groutCool = S(0.66f, 0.72f, 0.72f);
            Surface("M_Wall", "Tile15", 1.2f, 1.2f, S(0.868f, 0.862f, 0.832f), S(0.842f, 0.840f, 0.812f), grout, 0.15f, 0.05f, 0.0055f, 1f, 1f);
            Surface("M_Floor", "Tile15", 1.2f, 1.2f, S(0.802f, 0.808f, 0.782f), S(0.768f, 0.779f, 0.756f), S(0.58f, 0.57f, 0.54f), 0.15f, 0.06f, 0.0040f, 0.76f, 0.5f);
            Surface("M_Basin", "Tile15", 1.2f, 1.2f, S(0.755f, 0.835f, 0.840f), S(0.715f, 0.815f, 0.825f), groutCool, 0.15f, 0.06f, 0.0055f, 1f, 1f);
            Surface("M_Mosaic", "Mosaic5", 0.8f, 0.8f, S(0.035f, 0.250f, 0.330f), S(0.090f, 0.420f, 0.470f), S(0.42f, 0.47f, 0.47f), 0.05f, 0.45f, 0.012f, 1f, 1f);
            Surface("M_MosaicPale", "Mosaic5", 0.8f, 0.8f, S(0.300f, 0.560f, 0.590f), S(0.420f, 0.670f, 0.680f), S(0.60f, 0.66f, 0.66f), 0.05f, 0.22f, 0.008f, 1f, 1f);
            Surface("M_MosaicWhite", "Mosaic5", 0.8f, 0.8f, S(0.868f, 0.862f, 0.832f), S(0.826f, 0.830f, 0.805f), grout, 0.05f, 0.07f, 0.008f, 1f, 1f);
            Surface("M_Ceiling", "Concrete", 4f, 2f, S(0.760f, 0.755f, 0.735f), S(0.760f, 0.755f, 0.735f), grout, 0f, 0f, 0f, 0.35f, 1f, 0f, 0.3f);
            Surface("M_White", null, 1, 1, S(0.900f, 0.895f, 0.875f), S(0.900f, 0.895f, 0.875f), Color.white, 0f, 0f, 0f, 0.35f, 0f);
            Surface("M_Lane", "Mosaic5", 0.8f, 0.8f, S(0.030f, 0.060f, 0.140f), S(0.060f, 0.110f, 0.230f), S(0.33f, 0.37f, 0.40f), 0.05f, 0.35f, 0.010f, 1f, 1f);
            Surface("M_Grate", "Grate", 0.15f, 0.15f, Color.white, Color.white, Color.white, 0f, 0f, 0f, 1f, 0f);
            Surface("M_WallC", "Tile15", 1.2f, 1.2f, S(0.820f, 0.848f, 0.826f), S(0.792f, 0.828f, 0.806f), S(0.62f, 0.66f, 0.63f), 0.15f, 0.06f, 0.0060f, 1f, 1f);
            Surface("M_BasinC", "Tile15", 1.2f, 1.2f, S(0.700f, 0.840f, 0.830f), S(0.650f, 0.810f, 0.805f), S(0.56f, 0.65f, 0.64f), 0.15f, 0.07f, 0.0065f, 1f, 1f);
            Surface("M_CorridorWall", "Tile15", 1.2f, 1.2f, S(0.880f, 0.880f, 0.848f), S(0.856f, 0.860f, 0.828f), S(0.68f, 0.67f, 0.62f), 0.15f, 0.06f, 0.0060f, 1f, 0f);
            Surface("M_Metal", null, 1, 1, S(0.80f, 0.79f, 0.77f), S(0.80f, 0.79f, 0.77f), Color.white, 0f, 0f, 0f, 0.84f, 0f, 1f);
            Surface("M_Rubber", null, 1, 1, S(0.86f, 0.40f, 0.30f), S(0.86f, 0.40f, 0.30f), Color.white, 0f, 0f, 0f, 0.62f, 0f);
            Surface("M_Door", null, 1, 1, S(0.62f, 0.66f, 0.64f), S(0.62f, 0.66f, 0.64f), Color.white, 0f, 0f, 0f, 0.55f, 0f);
        }

        static void BuildProfile()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath); if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, ProfilePath); }
            X C<X>() where X : VolumeComponent { if (!p.TryGet(out X c)) { c = p.Add<X>(false); AssetDatabase.AddObjectToAsset(c, p); } c.active = true; EditorUtility.SetDirty(c); return c; }

            C<Tonemapping>().mode.Override(TonemappingMode.AgX);
            var ca = C<ColorAdjustments>(); ca.postExposure.Override(1.20f); ca.contrast.Override(28f); ca.saturation.Override(8f);
            var bloom = C<Bloom>(); bloom.threshold.Override(1.3f); bloom.intensity.Override(0.30f); bloom.scatter.Override(0.72f); bloom.highQualityFiltering.Override(true);
            var ssr = C<ScreenSpaceReflectionVolumeSettings>(); ssr.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesAndTransparents);
            ssr.resolution.Override(ScreenSpaceReflectionVolumeSettings.Resolution.Full); ssr.upscalingMethod.Override(ScreenSpaceReflectionVolumeSettings.UpscalingMethod.Bilateral); ssr.marchingMethod.Override(ScreenSpaceReflectionVolumeSettings.MarchingMethod.Hierarchical);
            ssr.maxRaySteps.Override(128); ssr.objectThickness.Override(0.01f); ssr.hitRefinementSteps.Override(5); ssr.finalThicknessMultiplier.Override(0.16f); ssr.maxRayLength.Override(40f);
            ssr.minimumSmoothness.Override(0.45f); ssr.smoothnessFadeStart.Override(0.65f); ssr.screenEdgeFadeDistance.Override(0.12f); ssr.reflectSky.Override(false); ssr.temporalFiltering.Override(false);
            var ao = C<ScreenSpaceAmbientOcclusionVolumeOverride>(); var so = new SerializedObject(ao);
            void V(string n, object v) { var q = so.FindProperty(n); if (q == null) { Debug.LogWarning("AO property missing " + n); return; } q.FindPropertyRelative("m_OverrideState").boolValue = true; var x = q.FindPropertyRelative("m_Value"); if (v is int i) { if (x.propertyType == SerializedPropertyType.Enum) x.enumValueIndex = i; else x.intValue = i; } else if (v is float f) x.floatValue = f; else if (v is bool b) x.boolValue = b; }
            V("m_Mode", 1); V("m_Intensity", 0.55f); V("m_Radius", 0.35f); V("m_DirectLightingStrength", 0f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(p);
        }
    }
}
