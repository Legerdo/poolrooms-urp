using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using M = Pools.EditorTools.PoolsAssets.M;

namespace Pools.EditorTools
{
    /// <summary>Scene level parts shared by the test section and the full level.</summary>
    public sealed class PoolsParts
    {
        public readonly string MeshFolder; public readonly Transform Root; public readonly List<Material> Mats; public readonly GridArchitect Grid;
        int m_Index;

        public PoolsParts(string sceneName)
        {
            MeshFolder = $"{PoolsAssets.Art}/Meshes/{sceneName}"; if (AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.DeleteAsset(MeshFolder); Directory.CreateDirectory(MeshFolder); AssetDatabase.Refresh();
            Root = new GameObject("Level").transform; Mats = PoolsAssets.All(); Grid = new GridArchitect { Materials = Mats };
        }

        public GameObject Go(string name, Transform parent = null) { var g = new GameObject(name); g.transform.SetParent(parent != null ? parent : Root, false); return g; }
        public Mesh Save(Mesh m) { AssetDatabase.CreateAsset(m, $"{MeshFolder}/{m.name}.asset"); return m; }

        public GameObject MeshObject(string name, Mesh mesh, Material[] mats, bool lightmapped, float lightmapScale, Transform parent = null, bool collide = true)
        {
            Save(mesh); var g = Go(name, parent); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = ShadowCastingMode.On;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
            r.receiveGI = lightmapped ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes; r.scaleInLightmap = lightmapScale; r.stitchLightmapSeams = true;
            if (collide) g.AddComponent<MeshCollider>().sharedMesh = mesh;
            return g;
        }

        /// <summary>noStitch: regions whose lightmap seams are left alone. Stitching averages the texels on both sides of a seam, which puts
        /// the radiance of a window niche on the edge of the wall around it as a bright line.</summary>
        public void BuildShell(System.Func<string, float> lightmapScale, System.Predicate<string> noStitch = null)
        {
            var parent = Go("Shell").transform;
            foreach (var kv in Grid.Build()) { var g = MeshObject(kv.Key, kv.Value.mesh, kv.Value.materials, true, lightmapScale(kv.Key), parent); if (noStitch != null && noStitch(kv.Key)) g.GetComponent<MeshRenderer>().stitchLightmapSeams = false; }
        }

        /// <summary>Luminous panel: visible emitter, metal frame and a baked area light of the same shape and radiance.</summary>
        public void Panel(Transform parent, Vector3 centre, Vector3 normal, Vector3 up, float width, float height, Color radiance, float frame = 0.03f, float bakeScale = 1f)
        {
            int i = m_Index++; var rot = Quaternion.LookRotation(normal, up); var g = Go($"Light {i:00}", parent); g.transform.SetPositionAndRotation(centre, rot);
            var b = new PartMesh(); b.Box(new Vector3(0, 0, -0.01f), new Vector3(width, height, 0.02f), 0);
            var mat = PoolsAssets.Emissive($"M_Emit_{ColorUtility.ToHtmlStringRGB(radiance / Mathf.Max(radiance.maxColorComponent, 1e-3f))}_{Mathf.RoundToInt(radiance.maxColorComponent * 10)}", radiance);
            var panel = Go("Emitter", g.transform); panel.AddComponent<MeshFilter>().sharedMesh = Save(b.ToMesh($"Emitter_{i:00}")); var r = panel.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveGI = ReceiveGI.LightProbes;
            GameObjectUtility.SetStaticEditorFlags(panel, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
            if (frame > 0)
            {
                var f = new PartMesh(); float w2 = width / 2 + frame / 2, h2 = height / 2 + frame / 2, d = 0.03f;
                f.Box(new Vector3(0, h2, 0), new Vector3(width + 2 * frame, frame, d), 0); f.Box(new Vector3(0, -h2, 0), new Vector3(width + 2 * frame, frame, d), 0); f.Box(new Vector3(w2, 0, 0), new Vector3(frame, height, d), 0); f.Box(new Vector3(-w2, 0, 0), new Vector3(frame, height, d), 0);
                var fg = Go("Frame", g.transform); fg.AddComponent<MeshFilter>().sharedMesh = Save(f.ToMesh($"Frame_{i:00}")); var fr = fg.AddComponent<MeshRenderer>(); fr.sharedMaterial = Mats[(int)M.Metal]; fr.receiveGI = ReceiveGI.LightProbes;
                GameObjectUtility.SetStaticEditorFlags(fg, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
            }
            var lg = Go("Area", g.transform); lg.transform.SetPositionAndRotation(centre + normal * 0.022f, rot); var l = lg.AddComponent<Light>();
            l.type = LightType.Rectangle; l.areaSize = new Vector2(width, height); l.color = radiance / radiance.maxColorComponent; l.intensity = radiance.maxColorComponent * bakeScale; l.lightmapBakeType = LightmapBakeType.Baked; l.shadows = LightShadows.Soft; l.range = 60; l.bounceIntensity = 1; l.useColorTemperature = false;
        }

        /// <summary>Stainless rail along a polyline with rounded bends; posts with base flanges at the given points.</summary>
        public void Rail(Transform parent, string name, Vector3[] path, float radius, (Vector3 top, Vector3 foot)[] posts)
        {
            var b = new PartMesh(); b.Tube(PartMesh.Round(path, 0.09f, 7), radius, 14, 0);
            foreach (var (end, next) in new[] { (path[0], path[1]), (path[path.Length - 1], path[path.Length - 2]) }) if (Mathf.Abs(next.x - end.x) + Mathf.Abs(next.z - end.z) < 1e-3f && next.y > end.y) b.Disc(end, Vector3.up, radius * 2.3f, 0.014f, 18, 0);
            foreach (var (top, foot) in posts) { b.Tube(new List<Vector3> { foot, top }, radius * 0.86f, 12, 0); b.Disc(foot, Vector3.up, radius * 2.1f, 0.014f, 18, 0); }
            var g = MeshObject(name, b.ToMesh(name), new[] { Mats[(int)M.Metal] }, false, 0, parent, true);
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
        }

        public WaterBody Body(Transform parent, string name, Vector3 min, Vector3 max, float level, bool open, float waves, Vector3 roomMin, Vector3 roomMax, Vector3 basinMin, Vector3 basinMax, System.Action<WaterBody> tune = null)
        {
            var g = Go(name, parent); var w = g.AddComponent<WaterBody>(); w.min = min; w.max = max; w.level = level; w.openSurface = open; w.waveScale = waves; w.roomMin = roomMin; w.roomMax = roomMax; tune?.Invoke(w);
            if (!open) return w;
            string mp = $"{PoolsAssets.Mat}/M_Water_{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp); if (m == null) { m = new Material(Shader.Find("Pools/Water Surface")); AssetDatabase.CreateAsset(m, mp); }
            m.SetVector("_RoomMin", roomMin); m.SetVector("_RoomMax", roomMax); m.SetVector("_BasinMin", basinMin); m.SetVector("_BasinMax", basinMax); m.SetFloat("_BodyIndexHint", level); EditorUtility.SetDirty(m);
            float sx = max.x - min.x, sz = max.z - min.z; int nx = Mathf.Max(2, Mathf.CeilToInt(sx / 0.2f)), nz = Mathf.Max(2, Mathf.CeilToInt(sz / 0.2f));
            var v = new List<Vector3>(); var t = new List<int>();
            for (int z = 0; z <= nz; z++) for (int x = 0; x <= nx; x++) v.Add(new Vector3(min.x + sx * x / nx, level, min.z + sz * z / nz));
            for (int z = 0; z < nz; z++) for (int x = 0; x < nx; x++) { int a = z * (nx + 1) + x; t.AddRange(new[] { a, a + nx + 1, a + 1, a + 1, a + nx + 1, a + nx + 2 }); }
            var mesh = new Mesh { name = "Water_" + name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); var bb = mesh.bounds; bb.Expand(new Vector3(0, 0.3f, 0)); mesh.bounds = bb;
            var s = Go("Surface", g.transform); s.layer = 4; s.AddComponent<MeshFilter>().sharedMesh = Save(mesh); var r = s.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off;
            return w;
        }

        /// <summary>min/max are the wall planes. URP fades a probe to zero over blendDistance inside its box, so a box that ends on the
        /// walls leaves the walls themselves without reflections: it is pushed behind them and fades inside the masonry.</summary>
        public ReflectionProbe Probe(Transform parent, string name, Vector3 position, Vector3 min, Vector3 max, int resolution, int importance, float blend = 0.02f)
        {
            min -= Vector3.one * (blend + 0.01f); max += Vector3.one * (blend + 0.01f);
            var g = Go(name, parent); g.transform.position = position; var p = g.AddComponent<ReflectionProbe>(); p.mode = ReflectionProbeMode.Baked; p.boxProjection = true; p.center = (min + max) / 2 - position; p.size = max - min; p.resolution = resolution; p.importance = importance; p.blendDistance = blend;
            p.hdr = true; p.nearClipPlane = 0.05f; p.farClipPlane = 90; p.clearFlags = ReflectionProbeClearFlags.SolidColor; p.backgroundColor = Color.black; return p;
        }
    }

    /// <summary>Small mesh assembler for fittings (boxes, tubes, discs, torus).</summary>
    public sealed class PartMesh
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector4> t = new List<Vector4>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<List<int>> tris = new List<List<int>>();
        List<int> Sub(int i) { while (tris.Count <= i) tris.Add(new List<int>()); return tris[i]; }
        int Add(Vector3 p, Vector3 normal, Vector3 tangent, Vector2 u) { v.Add(p); n.Add(normal); t.Add(new Vector4(tangent.x, tangent.y, tangent.z, 1)); uv.Add(u); return v.Count - 1; }
        void Quad(int a, int b, int c, int d, int s) { var l = Sub(s); Vector3 g = Vector3.Cross(v[b] - v[a], v[c] - v[a]); bool f = Vector3.Dot(g, n[a] + n[b] + n[c]) >= 0; if (f) l.AddRange(new[] { a, b, c, a, c, d }); else l.AddRange(new[] { a, c, b, a, d, c }); }

        public void Box(Vector3 c, Vector3 size, int s)
        {
            foreach (var d in GridArchitect.Dirs)
            {
                Vector3 N = d, U = d.x != 0 ? Vector3.forward : Vector3.right, V = d.y != 0 ? Vector3.forward : Vector3.up, h = size / 2; Vector3 o = c + Vector3.Scale(N, h), a = Vector3.Scale(U, h), b = Vector3.Scale(V, h);
                float w = Vector3.Dot(a, U) * 2, hh = Vector3.Dot(b, V) * 2;
                Quad(Add(o - a - b, N, U, Vector2.zero), Add(o + a - b, N, U, new Vector2(w, 0)), Add(o + a + b, N, U, new Vector2(w, hh)), Add(o - a + b, N, U, new Vector2(0, hh)), s);
            }
        }

        public static List<Vector3> Round(Vector3[] p, float r, int seg)
        {
            var o = new List<Vector3> { p[0] };
            for (int i = 1; i < p.Length - 1; i++)
            {
                Vector3 a = (p[i - 1] - p[i]), b = (p[i + 1] - p[i]); float d = Mathf.Min(r, Mathf.Min(a.magnitude, b.magnitude) * 0.49f); a.Normalize(); b.Normalize();
                if (Vector3.Dot(a, b) < -0.9995f) { o.Add(p[i]); continue; }
                Vector3 s = p[i] + a * d, e = p[i] + b * d; for (int k = 0; k <= seg; k++) { float q = k / (float)seg; o.Add(Vector3.Lerp(Vector3.Lerp(s, p[i], q), Vector3.Lerp(p[i], e, q), q)); }
            }
            o.Add(p[p.Length - 1]); return o;
        }

        public void Tube(List<Vector3> p, float r, int sides, int s)
        {
            Vector3 dir = (p[1] - p[0]).normalized, side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized; int prev = -1; float len = 0;
            for (int i = 0; i < p.Count; i++)
            {
                Vector3 d = i == 0 ? p[1] - p[0] : i == p.Count - 1 ? p[i] - p[i - 1] : (p[i] - p[i - 1]).normalized + (p[i + 1] - p[i]).normalized; d.Normalize(); if (i > 0) len += (p[i] - p[i - 1]).magnitude;
                side = (side - d * Vector3.Dot(side, d)).normalized; Vector3 up = Vector3.Cross(d, side); int first = v.Count;
                for (int k = 0; k <= sides; k++) { float a = k / (float)sides * Mathf.PI * 2; Vector3 N = side * Mathf.Cos(a) + up * Mathf.Sin(a); Add(p[i] + N * r, N, d, new Vector2(len, a * r)); }
                if (prev >= 0) for (int k = 0; k < sides; k++) Quad(prev + k, prev + k + 1, first + k + 1, first + k, s);
                prev = first;
            }
            Cap(p[0], -(p[1] - p[0]).normalized, r, sides, s); Cap(p[p.Count - 1], (p[p.Count - 1] - p[p.Count - 2]).normalized, r, sides, s);
        }

        void Cap(Vector3 c, Vector3 N, float r, int sides, int s)
        {
            Vector3 a = Vector3.Cross(N, Mathf.Abs(N.y) > 0.9f ? Vector3.right : Vector3.up).normalized, b = Vector3.Cross(N, a); int o = Add(c, N, a, Vector2.zero);
            for (int k = 0; k <= sides; k++) { float q = k / (float)sides * Mathf.PI * 2; Add(c + (a * Mathf.Cos(q) + b * Mathf.Sin(q)) * r, N, a, Vector2.zero); }
            var l = Sub(s); for (int k = 1; k <= sides; k++) { if (Vector3.Dot(Vector3.Cross(v[o + k] - v[o], v[o + k + 1] - v[o]), N) >= 0) l.AddRange(new[] { o, o + k, o + k + 1 }); else l.AddRange(new[] { o, o + k + 1, o + k }); }
        }

        public void Disc(Vector3 c, Vector3 axis, float r, float h, int sides, int s) => Tube(new List<Vector3> { c, c + axis * h }, r, sides, s);

        public void Torus(float R, float r, int seg, int sides, int s)
        {
            for (int i = 0; i <= seg; i++) for (int k = 0; k <= sides; k++)
            {
                float a = i / (float)seg * Mathf.PI * 2, b = k / (float)sides * Mathf.PI * 2; Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), N = o * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b); Add(o * R + N * r, N, new Vector3(-o.z, 0, o.x), new Vector2(a * R, b * r));
                if (i > 0 && k > 0) { int w = sides + 1, q = v.Count - 1; Quad(q - w - 1, q - w, q, q - 1, s); }
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); m.SetNormals(n); m.SetTangents(t); m.SetUVs(0, uv); m.subMeshCount = tris.Count; for (int i = 0; i < tris.Count; i++) m.SetTriangles(tris[i], i); m.RecalculateBounds(); return m;
        }
    }
}
