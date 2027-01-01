using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using Pools.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Pools.Tests
{
    /// <summary>Checks on the saved scene and its assets. Nothing is rebuilt or repaired here.</summary>
    public sealed class SceneAssetTests
    {
        const string ScenePath = "Assets/Pools/Scenes/Poolrooms.unity";

        [OneTimeSetUp] public void Open() { if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath); }

        static IEnumerable<T> All<T>() where T : Component => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));

        [Test] public void NoMissingScriptsOrReferences()
        {
            var bad = new List<string>();
            foreach (var t in All<Transform>())
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0) bad.Add(t.name + ": missing script");
                foreach (var c in t.GetComponents<Component>())
                {
                    if (c == null) continue; var it = new SerializedObject(c).GetIterator();
                    while (it.NextVisible(true)) if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == null && it.objectReferenceEntityIdValue != EntityId.None) bad.Add($"{t.name}.{c.GetType().Name}.{it.propertyPath}");
                }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test] public void EveryRendererHasMeshAndMaterials()
        {
            var bad = new List<string>(); int n = 0;
            foreach (var r in All<MeshRenderer>()) { n++; var f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) bad.Add(r.name + ": mesh"); else if (r.sharedMaterials.Length < f.sharedMesh.subMeshCount) bad.Add(r.name + ": fewer materials than submeshes"); if (r.sharedMaterials.Length == 0 || r.sharedMaterials.Any(m => m == null)) bad.Add(r.name + ": material"); }
            Assert.Greater(n, 20); Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test] public void MaterialInputsAreComplete()
        {
            var bad = new List<string>(); var mats = All<MeshRenderer>().SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray(); int tiled = 0;
            foreach (var m in mats)
            {
                if (m.shader == null || !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader") { bad.Add(m.name + ": shader"); continue; }
                if (m.shader.name != "Pools/Surface") continue;
                var maps = new[] { "_BaseMap", "_BumpMap", "_MaskMap" }.Select(p => m.GetTexture(p)).ToArray(); int set = maps.Count(t => t != null);
                if (set != 0 && set != 3) bad.Add($"{m.name}: {set} of 3 maps"); if (set == 3) tiled++;
                if (set == 0 && m.HasProperty("_GroutColor") && (Vector4)m.GetColor("_GroutColor") != (Vector4)m.GetColor("_BaseColor")) bad.Add(m.name + ": untextured material with its own joint colour (would render as joint everywhere)");
            }
            Assert.Greater(tiled, 5); Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test] public void DataMapsAreLinear()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Pools/Art/Textures" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g); var i = (TextureImporter)AssetImporter.GetAtPath(p); bool colour = p.Contains("_BaseColor");
                Assert.AreEqual(colour, i.sRGBTexture && i.textureType == TextureImporterType.Default, p); if (p.Contains("_Normal")) Assert.AreEqual(TextureImporterType.NormalMap, i.textureType, p); Assert.IsTrue(i.mipmapEnabled, p);
            }
        }

        /// <summary>Rasterizes every lightmapped triangle at lightmap resolution: each texel centre may belong to one triangle only.</summary>
        [Test] public void LightmapChartsDoNotOverlap()
        {
            var maps = LightmapSettings.lightmaps; Assert.Greater(maps.Length, 0, "no lightmaps"); var owner = maps.Select(m => new int[m.lightmapColor.width * m.lightmapColor.height]).ToArray();
            var names = new List<string> { "" }; long covered = 0, clash = 0; string first = "";
            foreach (var r in All<MeshRenderer>())
            {
                if (r.lightmapIndex < 0 || r.lightmapIndex >= maps.Length) continue; var mesh = r.GetComponent<MeshFilter>().sharedMesh; var uv = mesh.uv2; Assert.AreEqual(mesh.vertexCount, uv.Length, r.name + " has no lightmap UVs");
                int w = maps[r.lightmapIndex].lightmapColor.width, h = maps[r.lightmapIndex].lightmapColor.height; var so = r.lightmapScaleOffset; names.Add(r.name); int id = names.Count - 1; var o = owner[r.lightmapIndex]; var tri = mesh.triangles;
                for (int t = 0; t < tri.Length; t += 3)
                {
                    Vector2 P(int i) { var u = uv[tri[i]]; return new Vector2((u.x * so.x + so.z) * w, (u.y * so.y + so.w) * h); }
                    Vector2 a = P(t), b = P(t + 1), c = P(t + 2); float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); if (Mathf.Abs(area) < 1e-7f) continue; if (area < 0) { var s = b; b = c; c = s; }
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)))), y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f); const float e = 0.01f;   // strictly inside: shared edges of neighbours are no overlap
                        if (Edge(a, b, p) <= e || Edge(b, c, p) <= e || Edge(c, a, p) <= e) continue;
                        covered++; ref int q = ref o[y * w + x]; if (q != 0) { clash++; if (first.Length == 0) first = $"{names[q]} / {r.name} at ({x}, {y})"; } q = id;
                    }
                }
            }
            Assert.Greater(covered, 100000); Assert.AreEqual(0, clash, $"{clash} of {covered} texels claimed twice, first {first}");
        }
        static float Edge(Vector2 a, Vector2 b, Vector2 p) { var d = b - a; return (d.x * (p.y - a.y) - d.y * (p.x - a.x)) / Mathf.Max(d.magnitude, 1e-6f); }

        [Test] public void BakeIsComplete() => StringAssert.StartsWith("OK", PoolsLighting.Verify());

        [Test] public void EveryReflectionProbeStaysInItsRoom()
        {
            var probes = All<ReflectionProbe>().ToArray(); Assert.GreaterOrEqual(probes.Length, 4);
            foreach (var p in probes) { Assert.NotNull(p.bakedTexture, p.name); Assert.IsTrue(p.bounds.Contains(p.transform.position), p.name + " sits outside its own box"); Assert.IsTrue(p.boxProjection, p.name); Assert.Less(p.blendDistance, 0.1f, p.name + ": URP fades a probe out inside its box, walls would lose their reflection"); }
        }

        [Test] public void EveryOpenWaterBodyHasOneSurfaceAtItsLevel()
        {
            var bodies = All<WaterBody>().ToArray(); Assert.GreaterOrEqual(bodies.Length, 4); var water = All<MeshRenderer>().Where(r => r.sharedMaterial != null && r.sharedMaterial.shader.name == "Pools/Water Surface").ToArray();
            foreach (var b in bodies)
            {
                var own = water.Where(r => b.InFootprint(r.bounds.center.x, r.bounds.center.z) && Mathf.Abs(r.bounds.center.y - b.level) < 0.1f).ToArray();
                Assert.AreEqual(b.openSurface ? 1 : 0, own.Length, b.name); Assert.Less(b.min.y, b.level); foreach (var r in own) Assert.IsNull(r.GetComponent<Collider>(), b.name + " water must not be solid");
            }
        }

        [Test] public void RenderSettingsAreTheAgreedOnes()
        {
            var a = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; Assert.AreEqual(1f, a.renderScale); Assert.IsTrue(a.upscalingFilter == UpscalingFilterSelection.Auto || a.upscalingFilter == UpscalingFilterSelection.Linear);
            Assert.AreEqual(LightProbeSystem.ProbeVolumes, a.lightProbeSystem); Assert.AreEqual(ColorSpace.Linear, PlayerSettings.colorSpace);
            Assert.IsFalse(PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64)); Assert.AreEqual(new[] { GraphicsDeviceType.Direct3D12 }, PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64)); Assert.IsTrue(PlayerSettings.enableFrameTimingStats);
            var v = All<Volume>().Single(x => x.isGlobal); Assert.IsTrue(v.sharedProfile.TryGet(out Tonemapping t)); Assert.AreEqual(TonemappingMode.AgX, t.mode.value); Assert.IsFalse(v.sharedProfile.Has<Bloom>() && v.sharedProfile.TryGet(out Bloom b) && b.intensity.value > 0.3f);
        }

        [Test] public void OnlyTheGameSceneIsBuilt() { var s = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray(); Assert.AreEqual(new[] { ScenePath }, s); }

        [Test] public void VersionsAreLocked()
        {
            Assert.AreEqual("6000.7.1f1", Application.unityVersion); StringAssert.Contains("6000.7.1f1", File.ReadAllText("ProjectSettings/ProjectVersion.txt")); Assert.IsTrue(File.Exists("Packages/packages-lock.json"));
            StringAssert.Contains("\"com.unity.render-pipelines.universal\": \"17.7.0\"", File.ReadAllText("Packages/manifest.json"));
        }

        [Test] public void ReferencePhotographsStayOutsideTheProject()
        {
            string refs = Path.GetFullPath("../References"); Assert.IsTrue(Directory.Exists(refs)); var hashes = new HashSet<string>(Directory.GetFiles(refs, "*", SearchOption.AllDirectories).Select(Sha));
            foreach (var f in Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta"))) Assert.IsFalse(hashes.Contains(Sha(f)), f + " is a reference file");
        }

        [Test] public void ManifestDescribesEveryArtFile()
        {
            var rows = File.ReadAllLines("ASSET_MANIFEST.csv").Where(l => l.Length > 0).Select(Split).ToArray(); var head = rows[0]; int C(string n) { int i = System.Array.IndexOf(head, n); Assert.GreaterOrEqual(i, 0, n); return i; }
            int path = C("path"), source = C("source_url_or_generator"), author = C("author"), license = C("license"), evidence = C("license_evidence"), date = C("date"), sha = C("file_sha256"), change = C("transformations"); var known = new Dictionary<string, string[]>();
            foreach (var r in rows.Skip(1)) { Assert.AreEqual(head.Length, r.Length, string.Join("|", r)); known.Add(r[path], r); foreach (int c in new[] { source, author, license, evidence, date, sha, change }) Assert.IsNotEmpty(r[c], $"{r[path]}: {head[c]}"); Assert.IsTrue(File.Exists(r[path]), r[path] + " is listed but missing"); Assert.AreEqual(r[sha], Sha(r[path]), r[path] + " changed after the manifest was written"); }
            var missing = Directory.GetFiles("Assets/Pools/Art", "*", SearchOption.AllDirectories).Select(f => f.Replace('\\', '/')).Where(f => !f.EndsWith(".meta") && !known.ContainsKey(f)).ToArray(); Assert.IsEmpty(missing, string.Join("\n", missing));
        }
        static string Sha(string f) { using var s = SHA256.Create(); using var i = File.OpenRead(f); return string.Concat(s.ComputeHash(i).Select(b => b.ToString("x2"))); }
        static string[] Split(string line)
        {
            var o = new List<string>(); var b = new StringBuilder(); bool q = false;
            for (int i = 0; i < line.Length; i++) { char c = line[i]; if (c == '"') { if (q && i + 1 < line.Length && line[i + 1] == '"') { b.Append('"'); i++; } else q = !q; } else if (c == ',' && !q) { o.Add(b.ToString()); b.Clear(); } else b.Append(c); }
            o.Add(b.ToString()); return o.ToArray();
        }

        [Test] public void GpuAndCpuShareTheWaveLayout()
        {
            string h = File.ReadAllText("Assets/Pools/Shaders/PoolsWater.hlsl"); StringAssert.Contains($"#define POOLS_SWELL {WaterWaves.SwellCount}\n", h.Replace("\r", "")); StringAssert.Contains($"#define POOLS_WAVES {WaterWaves.Count}\n", h.Replace("\r", ""));
            StringAssert.Contains($"#define POOLS_MAX_BODIES {WaterSystem.MaxBodies}\n", h.Replace("\r", "")); StringAssert.Contains($"#define POOLS_MAX_RIPPLES {WaterSystem.MaxRipples}\n", h.Replace("\r", "")); Assert.Less(WaterWaves.MaxHeight, 0.12f);
        }
    }
}
