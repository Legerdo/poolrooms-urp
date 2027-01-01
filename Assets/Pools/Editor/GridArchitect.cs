using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pools.EditorTools
{
    /// <summary>
    /// Builds the building shell from an ordered list of axis aligned air / solid boxes (metres, multiples of the
    /// 0.15 m tile). Faces are the air/solid boundary of one global cell grid, so vertices are shared everywhere (no
    /// T-junctions), joints run continuously from wall to floor to stair, and every convex edge gets a real rounded
    /// trim. UV0 = metres, UV1 = packed, non overlapping lightmap charts.
    /// </summary>
    public sealed class GridArchitect
    {
        public delegate int MaterialRule(Vector3 faceCentre, Vector3Int normal);      // index into Materials, -1 = no face
        public delegate string RegionRule(Vector3 airCellCentre, Vector3 faceCentre, Vector3Int normal);

        struct Op { public Vector3 Min, Max; public bool Solid; }
        readonly List<Op> m_Ops = new List<Op>();
        readonly SortedSet<int>[] m_Cuts = { new SortedSet<int>(), new SortedSet<int>(), new SortedSet<int>() };
        const float Snap = 1000f;                       // millimetre keys

        public float EdgeRadius = 0.012f;
        public int EdgeSegments = 4;                    // even: each half belongs to one of the two adjoining charts
        public float LightmapPadding = 0.14f;           // metres around each chart
        public List<Material> Materials = new List<Material>();
        public MaterialRule MaterialOf;
        public RegionRule RegionOf;

        public static readonly Vector3Int[] Dirs = { new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

        public GridArchitect Air(float x0, float y0, float z0, float x1, float y1, float z1) => Add(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), false);
        public GridArchitect Solid(float x0, float y0, float z0, float x1, float y1, float z1) => Add(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), true);
        GridArchitect Add(Vector3 a, Vector3 b, bool solid)
        {
            m_Ops.Add(new Op { Min = a, Max = b, Solid = solid });
            for (int i = 0; i < 3; i++) { m_Cuts[i].Add(K(a[i])); m_Cuts[i].Add(K(b[i])); }
            return this;
        }
        public GridArchitect Cut(int axis, params float[] at) { foreach (var v in at) m_Cuts[axis].Add(K(v)); return this; }
        static int K(float v) => Mathf.RoundToInt(v * Snap);

        // ---- output accumulation ------------------------------------------------------------------------------
        sealed class Chart { public int Axis; public Vector2 Min = Vector2.positiveInfinity, Max = Vector2.negativeInfinity, Origin; public void Add(Vector2 p) { Min = Vector2.Min(Min, p); Max = Vector2.Max(Max, p); } }
        sealed class Region
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Vector4> T = new List<Vector4>();
            public readonly List<Vector2> UV = new List<Vector2>(), LM = new List<Vector2>(); public readonly List<Chart> VC = new List<Chart>();
            public readonly Dictionary<int, List<int>> Tris = new Dictionary<int, List<int>>(); public readonly List<Chart> Charts = new List<Chart>();
            public List<int> Sub(int m) { if (!Tris.TryGetValue(m, out var l)) Tris[m] = l = new List<int>(); return l; }
        }

        /// <summary>World planar mapping that is continuous around corners for the 0.15 m module.</summary>
        public static Vector2 PlanarUV(Vector3 p, int axis) => axis == 1 ? new Vector2(p.x, p.z) : axis == 0 ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
        static Vector4 TangentOf(Vector3Int n)
        {
            Vector3 t = n.x != 0 ? Vector3.forward : Vector3.right, b = n.y != 0 ? Vector3.forward : Vector3.up;
            return new Vector4(t.x, t.y, t.z, Vector3.Dot(Vector3.Cross((Vector3)n, t), b) > 0 ? 1f : -1f);
        }

        int Vert(Region r, Vector3 p, Vector3 normal, Vector3Int mapN, Chart c, Vector3 lmPos)
        {
            int axis = mapN.x != 0 ? 0 : mapN.y != 0 ? 1 : 2;
            r.V.Add(p); r.N.Add(normal); r.T.Add(TangentOf(mapN)); r.UV.Add(PlanarUV(p, axis)); r.LM.Add(PlanarUV(lmPos, c.Axis)); r.VC.Add(c);
            return r.V.Count - 1;
        }

        static void Tri(Region r, int m, int a, int b, int c, Vector3 facing)
        {
            if ((r.V[b] - r.V[a]).sqrMagnitude < 1e-12f || (r.V[c] - r.V[a]).sqrMagnitude < 1e-12f || (r.V[c] - r.V[b]).sqrMagnitude < 1e-12f) return;
            var l = r.Sub(m);
            if (Vector3.Dot(Vector3.Cross(r.V[b] - r.V[a], r.V[c] - r.V[a]), facing) >= 0) { l.Add(a); l.Add(b); l.Add(c); } else { l.Add(a); l.Add(c); l.Add(b); }
        }

        /// <summary>Free quad (slopes, arches). Corner order a-b-c-d around the quad; uv axis chosen by the caller.</summary>
        public struct FreeQuad { public Vector3 A, B, C, D; public Vector3Int MapNormal; public int Material; public string Region; public Vector3 Facing; public Vector3? NA, NB, NC, ND; }
        public readonly List<FreeQuad> FreeQuads = new List<FreeQuad>();

        /// <summary>Curved patch (vaults, round columns, coves, slopes) with its own lightmap chart. f(i, j) returns position, normal,
        /// uv in metres and lightmap position in metres; i runs along +uv.x or -uv.x, j along uv.y.</summary>
        public struct Patch { public string Region; public int Material, NI, NJ; public Func<int, int, (Vector3 p, Vector3 n, Vector2 uv, Vector2 lm)> F; }
        public readonly List<Patch> Patches = new List<Patch>();
        /// <summary>Flat polygon fan around the first point (arch spandrels).</summary>
        public struct Fan { public string Region; public int Material; public Vector3[] P; public Vector3Int Normal; }
        public readonly List<Fan> Fans = new List<Fan>();

        static void Emit(Region r, Patch q)
        {
            var c = new Chart { Axis = 0 }; r.Charts.Add(c); int first = r.V.Count;
            for (int j = 0; j <= q.NJ; j++) for (int i = 0; i <= q.NI; i++)
            {
                var a = q.F(i, j); var iu = i < q.NI ? q.F(i + 1, j) : q.F(i - 1, j); var jv = j < q.NJ ? q.F(i, j + 1) : q.F(i, j - 1);
                Vector3 T = (iu.p - a.p) * Mathf.Sign(iu.uv.x - a.uv.x), B = (jv.p - a.p) * Mathf.Sign(jv.uv.y - a.uv.y); T = (T - a.n * Vector3.Dot(T, a.n)).normalized;
                r.V.Add(a.p); r.N.Add(a.n); r.T.Add(new Vector4(T.x, T.y, T.z, Vector3.Dot(Vector3.Cross(a.n, T), B) > 0 ? 1f : -1f)); r.UV.Add(a.uv); r.LM.Add(a.lm); r.VC.Add(c); c.Add(a.lm);
            }
            for (int j = 0; j < q.NJ; j++) for (int i = 0; i < q.NI; i++) { int o = first + j * (q.NI + 1) + i, u = o + q.NI + 1; Vector3 f = r.N[o] + r.N[u + 1]; Tri(r, q.Material, o, o + 1, u + 1, f); Tri(r, q.Material, o, u + 1, u, f); }
        }

        /// <summary>
        /// Semicircular head on a rectangular opening that was already cut with Air(...) up to spring + R. depthAxis 0: the wall lies in
        /// x, 2: in z. caps: the opening meets a visible wall plane at d0 / d1. Register <see cref="Hidden"/> faces through SkipBoxes.
        /// </summary>
        public void ArchHead(string soffitRegion, string capRegion0, string capRegion1, int material, int soffitMaterial, int depthAxis, float hc, float R, float spring, float d0, float d1, bool cap0, bool cap1)
        {
            const int S = 32; float e = EdgeRadius; Vector3 At(float h, float y, float d) => depthAxis == 0 ? new Vector3(d, y, h) : new Vector3(h, y, d);
            float quarter = Mathf.Max(1, Mathf.Round(R * Mathf.PI * 0.5f / 0.15f)) * 0.15f; Vector3 Dv = At(0, 0, 1);
            float a0 = d0 + (cap0 ? e : 0), a1 = d1 - (cap1 ? e : 0); int nd = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / 1.2f));
            Patches.Add(new Patch { Region = soffitRegion, Material = soffitMaterial, NI = nd, NJ = S, F = (i, j) => { float t = Mathf.PI * j / S, d = Mathf.Lerp(a0, a1, i / (float)nd); Vector3 rad = At(Mathf.Cos(t), Mathf.Sin(t), 0); return (At(hc, spring, d) + rad * R, -rad, new Vector2(d, spring + quarter * 2 * j / S), new Vector2(d, R * t)); } });
            for (int side = 0; side < 2; side++)
            {
                if (side == 0 ? !cap0 : !cap1) continue; float d = side == 0 ? d0 : d1, sg = side == 0 ? 1 : -1; string reg = side == 0 ? capRegion0 : capRegion1;
                Patches.Add(new Patch { Region = reg, Material = material, NI = EdgeSegments, NJ = S, F = (i, j) => { float t = Mathf.PI * j / S, f = Mathf.PI * 0.5f * i / EdgeSegments; Vector3 rad = At(Mathf.Cos(t), Mathf.Sin(t), 0), n = -rad * Mathf.Cos(f) - Dv * (sg * Mathf.Sin(f)); return (At(hc, spring, d + sg * e) + rad * (R + e) + n * e, n, new Vector2(d - sg * e * f, spring + quarter * 2 * j / S), new Vector2(e * 3 * i / EdgeSegments, R * t)); } });
                for (int half = 0; half < 2; half++)
                {
                    float hs = half == 0 ? 1 : -1; var pts = new List<Vector3> { At(hc + hs * (R + e), spring + R + e, d) };
                    for (int k = 0; k <= S / 2; k++) { float t = Mathf.PI * k / S; pts.Add(At(hc + hs * Mathf.Cos(t) * (R + e), spring + Mathf.Sin(t) * (R + e), d)); }
                    Fans.Add(new Fan { Region = reg, Material = material, P = pts.ToArray(), Normal = Vector3Int.RoundToInt(-Dv * sg) });
                }
            }
            Vector3 lo = At(hc - R, spring, d0), hi = At(hc + R, spring + R, d1); SkipBoxes.Add((lo, hi, depthAxis));
        }

        /// <summary>Faces of the grid that an arch head covers: jambs above the spring line and the flat top.</summary>
        public readonly List<(Vector3 min, Vector3 max, int depthAxis)> SkipBoxes = new List<(Vector3, Vector3, int)>();
        bool Skipped(Vector3 c, Vector3Int n)
        {
            foreach (var (lo, hi, axis) in SkipBoxes) if (n[axis] == 0 && c.x > lo.x - 1e-3f && c.x < hi.x + 1e-3f && c.y > lo.y + 1e-3f && c.y < hi.y + 1e-3f && c.z > lo.z - 1e-3f && c.z < hi.z + 1e-3f) return true;
            return false;
        }

        public Dictionary<string, (Mesh mesh, Material[] materials)> Build()
        {
            int[][] cut = m_Cuts.Select(s => s.ToArray()).ToArray();
            int nx = cut[0].Length - 1, ny = cut[1].Length - 1, nz = cut[2].Length - 1;
            float C(int axis, int i) => cut[axis][i] / Snap;
            var air = new bool[nx, ny, nz];
            for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) for (int z = 0; z < nz; z++)
            {
                var c = new Vector3((C(0, x) + C(0, x + 1)) / 2, (C(1, y) + C(1, y + 1)) / 2, (C(2, z) + C(2, z + 1)) / 2);
                bool a = false;
                foreach (var o in m_Ops) if (c.x > o.Min.x && c.x < o.Max.x && c.y > o.Min.y && c.y < o.Max.y && c.z > o.Min.z && c.z < o.Max.z) a = !o.Solid;
                air[x, y, z] = a;
            }
            bool Air(Vector3Int i) => i.x >= 0 && i.y >= 0 && i.z >= 0 && i.x < nx && i.y < ny && i.z < nz && air[i.x, i.y, i.z];
            Vector3 P(Vector3Int v) => new Vector3(C(0, v.x), C(1, v.y), C(2, v.z));

            // faces keyed by (air cell, direction towards the solid). Normal = -direction.
            var faces = new Dictionary<(Vector3Int, int), (int mat, string region)>();
            for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) for (int z = 0; z < nz; z++)
            {
                var c = new Vector3Int(x, y, z); if (!air[x, y, z]) continue;
                for (int d = 0; d < 6; d++)
                {
                    if (Air(c + Dirs[d])) continue;
                    Vector3 cc = (P(c) + P(c + Vector3Int.one)) / 2, fc = cc; int ax = d / 2; fc[ax] = C(ax, c[ax] + (d % 2 == 0 ? 1 : 0));
                    int m = Skipped(fc, -Dirs[d]) ? -1 : MaterialOf(fc, -Dirs[d]); if (m < 0) continue;
                    faces[(c, d)] = (m, RegionOf(cc, fc, -Dirs[d]));
                }
            }

            // corner vertices of a face, and which in-plane directions are convex edges
            static Vector3Int CornerOf(Vector3Int cell, int d, int su, int sv)
            {
                int ax = d / 2, u = (ax + 1) % 3, v = (ax + 2) % 3; var r = cell;
                if (d % 2 == 0) r[ax] += 1; r[u] += su; r[v] += sv; return r;
            }
            bool Convex(Vector3Int cell, int d, int e) => Air(cell + Dirs[e]) && Air(cell + Dirs[e] + Dirs[d]);
            bool Flat(Vector3Int cell, int d, int e) => Air(cell + Dirs[e]) && !Air(cell + Dirs[e] + Dirs[d]);

            var offset = new Dictionary<(Vector3Int, int), int>();        // (vertex, facing d) -> bit mask of convex directions
            foreach (var (cell, d) in faces.Keys)
            {
                int ax = d / 2, u = (ax + 1) % 3, v = (ax + 2) % 3;
                foreach (int a in new[] { u, v }) for (int s = 0; s < 2; s++)
                {
                    int e = a * 2 + (s == 1 ? 0 : 1);
                    if (!Convex(cell, d, e)) continue;
                    for (int t = 0; t < 2; t++)
                    {
                        var key = (a == u ? CornerOf(cell, d, s, t) : CornerOf(cell, d, t, s), d);
                        offset.TryGetValue(key, out int bits); offset[key] = bits | (1 << e);
                    }
                }
            }
            Vector3 Offset(Vector3Int vert, int d)
            {
                offset.TryGetValue((vert, d), out int bits); Vector3 o = Vector3.zero;
                for (int e = 0; e < 6; e++) if ((bits & (1 << e)) != 0) o -= (Vector3)Dirs[e] * EdgeRadius;
                return o;
            }

            // charts: flood fill over flat neighbours inside one region
            var regions = new Dictionary<string, Region>();
            Region R(string n) { if (!regions.TryGetValue(n, out var r)) regions[n] = r = new Region(); return r; }
            var chartOf = new Dictionary<(Vector3Int, int), Chart>();
            foreach (var start in faces.Keys)
            {
                if (chartOf.ContainsKey(start)) continue;
                var chart = new Chart { Axis = start.Item2 / 2 }; R(faces[start].region).Charts.Add(chart);
                var q = new Queue<(Vector3Int, int)>(); q.Enqueue(start); chartOf[start] = chart;
                while (q.Count > 0)
                {
                    var (cell, d) = q.Dequeue();
                    for (int s = 0; s < 2; s++) for (int t = 0; t < 2; t++) chart.Add(PlanarUV(P(CornerOf(cell, d, s, t)), chart.Axis));
                    for (int e = 0; e < 6; e++)
                    {
                        if (e / 2 == d / 2 || !Flat(cell, d, e)) continue;
                        var nk = (cell + Dirs[e], d);
                        if (faces.TryGetValue(nk, out var nf) && nf.region == faces[start].region && !chartOf.ContainsKey(nk)) { chartOf[nk] = chart; q.Enqueue(nk); }
                    }
                }
            }

            var octants = new HashSet<Vector3Int>();
            foreach (var kv in faces)
            {
                var (cell, d) = kv.Key; var (mat, region) = kv.Value; var r = R(region); var chart = chartOf[kv.Key];
                Vector3Int n = -Dirs[d]; int ax = d / 2, u = (ax + 1) % 3, v = (ax + 2) % 3;
                var vi = new Vector3Int[4]; var id = new int[4];
                for (int k = 0; k < 4; k++)
                {
                    vi[k] = CornerOf(cell, d, k == 1 || k == 2 ? 1 : 0, k >= 2 ? 1 : 0);
                    Vector3 p = P(vi[k]) + Offset(vi[k], d); id[k] = Vert(r, p, n, n, chart, p);
                }
                Tri(r, mat, id[0], id[1], id[2], n); Tri(r, mat, id[0], id[2], id[3], n);

                // rounded trim on convex edges, emitted once per edge
                foreach (int a in new[] { u, v }) for (int s = 0; s < 2; s++)
                {
                    int e = a * 2 + (s == 1 ? 0 : 1); if (!Convex(cell, d, e)) continue;
                    // the other face: seen from the air cell beyond the edge, its solid lies towards -e, its normal is +e
                    int d2 = e ^ 1; var other = (cell + Dirs[e] + Dirs[d], d2);
                    if (!faces.TryGetValue(other, out var of) || d > d2) { if (faces.ContainsKey(other)) continue; }
                    bool hasOther = faces.ContainsKey(other);
                    Chart c2 = hasOther ? chartOf[other] : chart; int m2 = hasOther ? of.mat : mat;
                    if (hasOther && of.region != region) c2 = chart;
                    Vector3Int va = a == u ? CornerOf(cell, d, s, 0) : CornerOf(cell, d, 0, s), vb = a == u ? CornerOf(cell, d, s, 1) : CornerOf(cell, d, 1, s);
                    Vector3Int n2 = Dirs[e];
                    Strip(r, P(va), Offset(va, d), Offset(va, d2), P(vb), Offset(vb, d), Offset(vb, d2), n, n2, chart, c2, mat, m2);

                    foreach (var vert in new[] { va, vb })
                    {
                        // three convex edges meeting: close the corner with a sphere octant
                        offset.TryGetValue((vert, d), out int bits); int third = -1, count = 0;
                        for (int k = 0; k < 6; k++) if ((bits & (1 << k)) != 0) { count++; if (k != e) third = k; }
                        if (count != 2 || third < 0 || !octants.Add(vert)) continue;
                        Vector3 mid = P(vert);
                        // outward corner only if the solid occupies exactly one octant
                        Vector3Int solidCell = new Vector3Int(vert.x - (Dirs[e].x + Dirs[third].x - Dirs[d].x > 0 ? 1 : 0), vert.y - (Dirs[e].y + Dirs[third].y - Dirs[d].y > 0 ? 1 : 0), vert.z - (Dirs[e].z + Dirs[third].z - Dirs[d].z > 0 ? 1 : 0));
                        int solids = 0;
                        for (int ox = -1; ox <= 0; ox++) for (int oy = -1; oy <= 0; oy++) for (int oz = -1; oz <= 0; oz++) if (!Air(vert + new Vector3Int(ox, oy, oz))) solids++;
                        if (solids != 1 || Air(solidCell)) { octants.Remove(vert); continue; }
                        Octant(r, mid, n, n2, Dirs[third], chart, mat);
                    }
                }
            }

            foreach (var f in FreeQuads)
            {
                var r = R(f.Region); int axis = f.MapNormal.x != 0 ? 0 : f.MapNormal.y != 0 ? 1 : 2; var chart = new Chart { Axis = axis }; r.Charts.Add(chart);
                var ps = new[] { f.A, f.B, f.C, f.D }; var ns = new[] { f.NA, f.NB, f.NC, f.ND }; var id = new int[4];
                Vector3 gn = Vector3.Cross(f.B - f.A, f.C - f.A).normalized; if (Vector3.Dot(gn, f.Facing) < 0) gn = -gn;
                for (int k = 0; k < 4; k++) { chart.Add(PlanarUV(ps[k], axis)); id[k] = Vert(r, ps[k], ns[k] ?? gn, f.MapNormal, chart, ps[k]); }
                Tri(r, f.Material, id[0], id[1], id[2], f.Facing); Tri(r, f.Material, id[0], id[2], id[3], f.Facing);
            }

            foreach (var q in Patches) Emit(R(q.Region), q);
            foreach (var f in Fans)
            {
                var r = R(f.Region); int axis = f.Normal.x != 0 ? 0 : f.Normal.y != 0 ? 1 : 2; var chart = new Chart { Axis = axis }; r.Charts.Add(chart); var id = new int[f.P.Length];
                for (int k = 0; k < f.P.Length; k++) { chart.Add(PlanarUV(f.P[k], axis)); id[k] = Vert(r, f.P[k], f.Normal, f.Normal, chart, f.P[k]); }
                for (int k = 1; k < f.P.Length - 1; k++) Tri(r, f.Material, id[0], id[k], id[k + 1], f.Normal);
            }

            var result = new Dictionary<string, (Mesh, Material[])>();
            foreach (var kv in regions.OrderBy(k => k.Key, StringComparer.Ordinal)) result[kv.Key] = Finish(kv.Key, kv.Value);
            return result;
        }

        /// <summary>Edges whose rounded trim is baked with the smaller of the two faces. Beside a light opening the trim is far brighter than
        /// the wall: sharing the wall's chart would bleed a bright line onto it.</summary>
        public System.Predicate<Vector3> TrimToSmallerChart = _ => false;

        void Strip(Region r, Vector3 a, Vector3 a1, Vector3 a2, Vector3 b, Vector3 b1, Vector3 b2, Vector3Int n1, Vector3Int n2, Chart c1, Chart c2, int m1, int m2)
        {
            static Vector3 Common(Vector3 p, Vector3 q) { var c = Vector3.zero; for (int i = 0; i < 3; i++) if (Mathf.Approximately(p[i], q[i])) c[i] = p[i]; return c; }
            Vector3 ca = Common(a1, a2), cb = Common(b1, b2); Vector3 facing = (Vector3)n1 + n2;
            int half = EdgeSegments / 2; bool first = true, second = true;
            if (c1 != c2 && TrimToSmallerChart((a + b) / 2)) { Vector2 q1 = c1.Max - c1.Min, q2 = c2.Max - c2.Min; if (q1.x * q1.y < q2.x * q2.y) second = false; else first = false; }
            for (int side = 0; side < 2; side++)
            {
                int prevA = -1, prevB = -1; bool on1 = second ? first && side == 0 : true; Chart c = on1 ? c1 : c2; int m = side == 0 ? m1 : m2; Vector3Int map = side == 0 ? n1 : n2;
                for (int k = 0; k <= half; k++)
                {
                    float t = (side * half + k) / (float)EdgeSegments * Mathf.PI * 0.5f; float s1 = 1 - Mathf.Sin(t), s2 = 1 - Mathf.Cos(t);
                    Vector3 pa = a + ca + (a1 - ca) * s1 + (a2 - ca) * s2, pb = b + cb + (b1 - cb) * s1 + (b2 - cb) * s2;
                    Vector3 n = (Vector3)n1 * Mathf.Cos(t) + (Vector3)n2 * Mathf.Sin(t);
                    int ia = Vert(r, pa, n, map, c, on1 ? a + a1 : a + a2), ib = Vert(r, pb, n, map, c, on1 ? b + b1 : b + b2);
                    if (k > 0) { Tri(r, m, prevA, prevB, ib, facing); Tri(r, m, prevA, ib, ia, facing); }
                    prevA = ia; prevB = ib;
                }
            }
        }

        void Octant(Region r, Vector3 v, Vector3 n1, Vector3 n2, Vector3 n3, Chart chart, int mat)
        {
            Vector3 c = v - (n1 + n2 + n3) * EdgeRadius; int S = EdgeSegments; var ids = new int[S + 1][];
            Vector3Int map = Vector3Int.RoundToInt(n1);
            for (int i = 0; i <= S; i++)
            {
                ids[i] = new int[i + 1]; float a = i / (float)S * Mathf.PI * 0.5f;
                for (int j = 0; j <= i; j++)
                {
                    float w = i == 0 ? 0 : j / (float)i * Mathf.PI * 0.5f;
                    Vector3 n = (n1 * Mathf.Cos(a) + (n2 * Mathf.Cos(w) + n3 * Mathf.Sin(w)) * Mathf.Sin(a)).normalized;
                    ids[i][j] = Vert(r, c + n * EdgeRadius, n, map, chart, v - (n2 + n3) * EdgeRadius);
                }
            }
            Vector3 f = n1 + n2 + n3;
            for (int i = 1; i <= S; i++) for (int j = 0; j < i; j++) { Tri(r, mat, ids[i - 1][j], ids[i][j], ids[i][j + 1], f); if (j < i - 1) Tri(r, mat, ids[i - 1][j], ids[i][j + 1], ids[i - 1][j + 1], f); }
        }

        (Mesh, Material[]) Finish(string name, Region r)
        {
            // shelf packing in metres, one uniform scale for the whole mesh
            float area = 0, widest = 0; foreach (var c in r.Charts) { Vector2 s = c.Max - c.Min + Vector2.one * 2 * LightmapPadding; area += s.x * s.y; widest = Mathf.Max(widest, s.x); }
            float bestSize = float.MaxValue; Dictionary<Chart, Vector2> best = null;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float width = Mathf.Max(widest, Mathf.Sqrt(area) * (0.9f + attempt * 0.05f)); var pos = new Dictionary<Chart, Vector2>(); float x = 0, y = 0, row = 0;
                foreach (var c in r.Charts.OrderByDescending(c => c.Max.y - c.Min.y).ThenByDescending(c => c.Max.x - c.Min.x))
                {
                    Vector2 s = c.Max - c.Min + Vector2.one * 2 * LightmapPadding;
                    if (x + s.x > width + 1e-3f) { x = 0; y += row; row = 0; }
                    pos[c] = new Vector2(x, y); x += s.x; row = Mathf.Max(row, s.y);
                }
                float size = Mathf.Max(width, y + row); if (size < bestSize) { bestSize = size; best = pos; }
            }
            var lm = new List<Vector2>(r.LM.Count);
            for (int i = 0; i < r.LM.Count; i++) { var c = r.VC[i]; lm.Add((r.LM[i] - c.Min + best[c] + Vector2.one * LightmapPadding) / bestSize); }

            var mesh = new Mesh { name = name, indexFormat = r.V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(r.V); mesh.SetNormals(r.N); mesh.SetTangents(r.T); mesh.SetUVs(0, r.UV); mesh.SetUVs(1, lm);
            var subs = r.Tris.Where(t => t.Value.Count > 0).OrderBy(t => t.Key).ToArray(); mesh.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) mesh.SetTriangles(subs[i].Value, i);
            mesh.RecalculateBounds();
            return (mesh, subs.Select(s => Materials[s.Key]).ToArray());
        }
    }
}
