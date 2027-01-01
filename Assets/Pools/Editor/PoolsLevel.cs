using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using M = Pools.EditorTools.PoolsAssets.M;

namespace Pools.EditorTools
{
    /// <summary>
    /// The playable building. A: corridor with puddle, bend and foot bath. B: main hall with the large pool. C: deep tank
    /// and the flooded passage that returns to B. One unit is a metre, every dimension is a multiple of the 0.15 m tile.
    /// </summary>
    public static class PoolsLevel
    {
        public const string ScenePath = PoolsAssets.Root + "/Scenes/Poolrooms.unity";

        // ---- design dimensions (own design values, recorded in Docs/ART_BIBLE.md) --------------------------------
        public const float Level = -0.21f, Riser = 0.15f, Tread = 0.30f;
        public static readonly Vector3 Spawn = new Vector3(-8.1f, 0f, -7.05f);
        const float HallX = 21f, HallZ = 36f, HallY = 9f, AisleX = 3.6f, AisleY = 3.6f;
        const float PoolX0 = 4.5f, PoolX1 = 16.5f, PoolZ0 = 6f, PoolZ1 = 30f, Shallow = -1.35f, Deep = -3.0f;
        const float TankX0 = 3f, TankX1 = 12f, TankZ0 = 42.6f, TankZ1 = 50.4f, TankY = -4.8f, RoomCZ0 = 39.6f, RoomCZ1 = 52.2f, RoomCY = 5.4f;
        const float TunX0 = 7.5f, TunX1 = 9.9f, TunY0 = -3.0f, TunY1 = -0.9f;
        static readonly float[] Lanes = { 7.35f, 10.35f, 13.35f }; const float LaneW = 0.30f;
        static readonly float[] WindowZ = { 3.6f, 8.4f, 13.2f, 18.0f, 22.8f, 27.6f, 32.4f };

        [MenuItem("Pools/3. Build Level (preview bake settings)")] static void BuildPreview() => Build(true);
        [MenuItem("Pools/3. Build Level (final bake settings)")] static void BuildFinal() => Build(false);

        public static void Build(bool preview)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var p = new PoolsParts("Poolrooms"); Shell(p.Grid);
            p.BuildShell(r => r == "B_Hall" ? 1f : r == "A" ? 1.3f : r == "Tunnel" || r == "Passage" ? 1.2f : 1f, r => r == "B_Hall");
            Lights(p); Fittings(p); Water(p); Probes(p);
            PoolsTestSection.MakeView(p, Spawn + Vector3.up * 1.62f, Spawn + new Vector3(3f, 1.5f, 0f));
            PoolsGameplay.Build(p);
            Object.FindAnyObjectByType<WaterSystem>().Upload();
            EditorSceneManager.SaveScene(scene, ScenePath);
            PoolsLighting.Apply(scene, 28f, preview);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static bool In(float v, float a, float b) => v > a - 1e-3f && v < b + 1e-3f;

        static void Shell(GridArchitect g)
        {
            // ---- A: two corridor legs, 2.10 m x 2.70 m
            g.Air(-9f, 0, -8.1f, 8.1f, 2.7f, -6f).Air(6f, 0, -6f, 8.1f, 2.7f, 0);
            g.Air(6f, -0.15f, -2.4f, 8.1f, 0, -1.2f);                                                       // foot bath
            g.Air(6.6f, 2.7f, -4.95f, 7.5f, 3.3f, -3.45f);                                                     // daylight shaft behind the bend
            // ---- B: nave, low aisle behind the colonnade, skylight recess
            g.Air(0, 0, 0, AisleX, AisleY, HallZ).Air(AisleX, 0, 0, HallX, HallY, HallZ).Air(8.4f, HallY, 3.6f, 12.6f, 10.2f, 32.4f);
            for (int k = 1; k < 6; k++) { float z = 3.6f + 4.8f * k; g.Solid(8.4f, 9.6f, z - 0.15f, 12.6f, 10.2f, z + 0.15f); }      // beams between the roof lights
            g.TrimToSmallerChart = q => Mathf.Abs(q.x - HallX) < 0.02f && q.y > 0.8f && q.y < 7f;
            g.Air(PoolX0, Shallow, PoolZ0, PoolX1, 0, 12f).Air(PoolX0, Deep, 12f, PoolX1, 0, PoolZ1);
            for (int i = 0; i < 8; i++) g.Solid(PoolX0, Shallow, PoolZ0 + Tread * i, 8.1f, -Riser * (i + 1), PoolZ0 + Tread * (i + 1));
            foreach (float z in WindowZ)
            {
                g.Solid(3.0f, 0, z - 0.3f, 3.6f, AisleY, z + 0.3f);                                          // colonnade, same 4.80 m bay as the windows
                g.Air(HallX, 0.9f, z - 0.45f, HallX + 0.6f, 6.9f, z + 0.45f); g.Cut(1, 6.45f);
                g.ArchHead("B_Hall", "B_Hall", null, (int)M.Wall, (int)M.Wall, 0, z, 0.45f, 6.45f, HallX, HallX + 0.6f, true, false);
            }
            // ---- passage B - C (barrel vault) and room C
            g.Air(1.5f, 0, HallZ, 3.6f, 2.7f, RoomCZ0).Cut(1, 1.65f);
            g.ArchHead("Passage", "B_Hall", "C_Hall", (int)M.Wall, (int)M.WallC, 2, 2.55f, 1.05f, 1.65f, HallZ, RoomCZ0, true, true);
            g.Air(0, 0, RoomCZ0, TankX1, RoomCY, RoomCZ1).Air(TankX0, TankY, TankZ0, TankX1, 0, TankZ1);
            for (int i = 0; i < 13; i++) g.Solid(TankX0 + Tread * i, TankY, 48.6f, TankX0 + Tread * (i + 1), -Riser * (i + 1), TankZ1);
            g.Solid(6.9f, TankY, 48.6f, 8.7f, -2.1f, TankZ1);                                                // landing
            g.Air(TunX0, TunY0, PoolZ1, TunX1, TunY1, TankZ0);                                               // flooded passage

            // material bands
            g.Cut(1, -0.45f, 0.45f).Cut(0, 4.05f, 4.20f, 8.55f, 8.85f).Cut(2, 7.2f, 8.7f, 28.8f, -6.6f);
            foreach (float x in Lanes) g.Cut(0, x - LaneW / 2, x + LaneW / 2);
            g.Cut(0, 0.45f, 0.60f, 6.6f).Cut(2, -6.3f, -6.15f);                                              // floor drain beside the puddle, cove

            g.MaterialOf = (c, n) =>
            {
                bool up = n.y > 0, down = n.y < 0;
                if (c.z < -0.001f)                                              // A
                {
                    if (c.x > 6.6f && c.z < -6.6f + 1e-3f && n.y == 0 && (c.z < -8.09f || c.x > 8.09f)) return -1;   // replaced by the cove
                    if (down || c.y > 2.7f) return (int)M.Ceiling;
                    if (up) return c.y < -0.01f ? (int)M.Basin : In(c.x, 0.45f, 0.60f) && In(c.z, -6.3f, -6.15f) ? (int)M.Grate : (int)M.Floor;
                    return c.y < 0.45f ? (int)M.Mosaic : (int)M.CorridorWall;
                }
                if (c.y < TunY1 + 1e-3f && In(c.x, TunX0, TunX1) && In(c.z, PoolZ1, TankZ0) && !(In(c.z, PoolZ1, PoolZ1) && n.z < 0) && !(In(c.z, TankZ0, TankZ0) && n.z > 0)) // tunnel
                    return up && In(c.x, 8.55f, 8.85f) ? (int)M.Lane : (int)M.Basin;
                if (c.z < HallZ + 1e-3f && !(c.z > HallZ - 1e-3f && n.y != 0))                                // B
                {
                    if (c.y < -1e-3f)
                    {
                        if (In(c.z, 12f, 24f) && up && c.y < Shallow - 0.1f) return -1;                       // under the slope
                        if (Mathf.Abs(c.z - 12f) < 1e-3f && n.z > 0) return -1;
                        bool stair = c.x < 8.1f - 1e-3f && c.z > PoolZ0 + 1e-3f && c.z < 8.7f;
                        if (n.y == 0 && c.y > -0.45f && !(stair && n.z > 0)) return (int)M.Mosaic;
                        if (up && c.y < Shallow + 1e-3f && c.z > 8.7f && c.z < 28.8f) foreach (float x in Lanes) if (In(c.x, x - LaneW / 2, x + LaneW / 2)) return (int)M.Lane;
                        return (int)M.Basin;
                    }
                    if (c.y > HallY + 1e-3f) return (int)M.White;
                    if (down) return (int)M.Ceiling;
                    if (up) return In(c.x, 4.05f, 4.20f) && In(c.z, PoolZ0, PoolZ1) ? (int)M.Grate : (int)M.Floor;
                    return (int)M.Wall;
                }
                if (c.z < RoomCZ0 - 1e-3f) return up ? (int)M.Floor : (int)M.WallC;                          // passage
                if (c.y < -1e-3f)                                                                            // C tank
                {
                    bool stair = c.z > 48.6f + 1e-3f && c.x < 6.95f && c.x > TankX0 + 1e-3f;
                    return n.y == 0 && c.y > -0.45f && !(stair && n.x > 0) ? (int)M.Mosaic : (int)M.BasinC;
                }
                if (down) return (int)M.Ceiling;
                return up ? (int)M.Floor : c.y < 0.45f ? (int)M.Mosaic : (int)M.WallC;
            };
            g.RegionOf = (a, f, n) => a.z < 0 ? "A" : a.y < TunY1 && a.z > PoolZ1 && a.z < TankZ0 ? "Tunnel" : a.z < HallZ ? (a.y < 0 ? "B_Basin" : "B_Hall") : a.z < RoomCZ0 ? "Passage" : a.y < 0 ? "C_Tank" : "C_Hall";

            // ---- curved parts
            foreach (var (y0, y1, m) in new[] { (0f, 0.45f, M.Mosaic), (0.45f, 2.7f, M.CorridorWall) })
                g.Patches.Add(new GridArchitect.Patch { Region = "A", Material = (int)m, NI = 20, NJ = 1, F = (i, j) => { float t = i / 20f, a = (t - 1f) * Mathf.PI * 0.5f, y = j == 0 ? y0 : y1; var r = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); return (new Vector3(6.6f, y, -6.6f) + r * 1.5f, -r, new Vector2(6.6f + 2.4f * t, y), new Vector2(2.356f * t, y)); } });
            foreach (float z in new[] { 10.8f, 15.6f, 20.4f, 25.2f })
            {
                float floor = z < 12f ? Shallow : Mathf.Lerp(Shallow, Deep, Mathf.Clamp01((z - 12f) / 12f)) - 0.1f;
                Column(g, "B_Columns", "B_Columns", 14.85f, z, 0.30f, floor, HallY, M.MosaicPale);
            }
            Column(g, "C_Tank", "C_Hall", 5.4f, 45.6f, 0.30f, TankY, RoomCY); Column(g, "C_Tank", "C_Hall", 9.6f, 45.6f, 0.30f, TankY, RoomCY);
            var xs = new List<float> { PoolX0, PoolX1 }; foreach (float x in Lanes) { xs.Add(x - LaneW / 2); xs.Add(x + LaneW / 2); } xs.Sort();
            for (int k = 0; k < xs.Count - 1; k++)
            {
                float x0 = xs[k], x1 = xs[k + 1]; Vector3 n = new Vector3(0, 12f, Shallow - Deep).normalized;
                g.Patches.Add(new GridArchitect.Patch { Region = "B_Basin", Material = (int)(k % 2 == 1 ? M.Lane : M.Basin), NI = 1, NJ = 10, F = (i, j) => { float x = i == 0 ? x0 : x1, z = 12f + 1.2f * j; return (new Vector3(x, Mathf.Lerp(Shallow, Deep, j / 10f), z), n, new Vector2(x, z), new Vector2(x, z)); } });
            }
        }

        static void Column(GridArchitect g, string wetRegion, string dryRegion, float x, float z, float R, float y0, float y1, M wet = M.MosaicWhite)
        {
            const int S = 48; float girth = Mathf.Round(2 * Mathf.PI * R / 0.05f) * 0.05f;
            foreach (var (a, b, m) in new[] { (y0, -0.45f, wet), (-0.45f, 0f, M.Mosaic), (0f, y1, M.MosaicWhite) })
            {
                int nj = Mathf.Max(1, Mathf.CeilToInt((b - a) / 1.5f));
                g.Patches.Add(new GridArchitect.Patch { Region = b > 0 ? dryRegion : wetRegion, Material = (int)m, NI = S, NJ = nj, F = (i, j) => { float t = i / (float)S, q = t * Mathf.PI * 2, y = Mathf.Lerp(a, b, j / (float)nj); var r = new Vector3(Mathf.Cos(q), 0, Mathf.Sin(q)); return (new Vector3(x, y, z) + r * R, r, new Vector2(girth * t, y), new Vector2(2 * Mathf.PI * R * t, y)); } });
            }
        }

        static void Lights(PoolsParts p)
        {
            var t = p.Go("Lights").transform; Color warm = new Color(1f, 0.958f, 0.868f), day = new Color(1f, 0.972f, 0.915f), cool = new Color(0.93f, 1f, 0.97f), pool = new Color(0.94f, 1f, 0.98f);
            foreach (float x in new[] { -6.6f, -1.8f, 3.0f }) p.Panel(t, new Vector3(x, 2.685f, -7.05f), Vector3.down, Vector3.right, 0.30f, 1.20f, warm * 13f);
            p.Panel(t, new Vector3(7.05f, 3.285f, -4.2f), Vector3.down, Vector3.forward, 0.84f, 1.44f, day * 11f);
            for (int i = 0; i < 6; i++) p.Panel(t, new Vector3(10.5f, 10.17f, 6.0f + 4.8f * i), Vector3.down, Vector3.forward, 3.9f, 4.35f, day * 2.0f);
            foreach (float z in WindowZ) p.Panel(t, new Vector3(HallX + 0.585f, 3.9f, z), Vector3.left, Vector3.up, 0.9f, 6.0f, day * 9f, 0f);
            foreach (float x in new[] { 5.4f, 7.5f, 9.6f }) foreach (float z in new[] { 44.1f, 47.1f }) p.Panel(t, new Vector3(x, RoomCY - 0.015f, z), Vector3.down, Vector3.forward, 0.6f, 0.6f, cool * 26f);
            foreach (float z in new[] { 44.1f, 47.1f }) p.Panel(t, new Vector3(TankX1 - 0.015f, -2.1f, z), Vector3.left, Vector3.up, 0.30f, 0.30f, pool * 45f);
            foreach (float z in new[] { 32.4f, 36.3f, 40.2f }) p.Panel(t, new Vector3(TunX1 - 0.015f, -1.95f, z), Vector3.left, Vector3.up, 0.90f, 0.15f, pool * 16f);
            foreach (float x in new[] { 5.85f, 12.0f, 15.0f }) p.Panel(t, new Vector3(x, -1.65f, PoolZ1 - 0.015f), Vector3.back, Vector3.up, 0.30f, 0.30f, pool * 45f);
        }

        static void Fittings(PoolsParts p)
        {
            var t = p.Go("Fittings").transform; const float r = 0.021f;
            // B entry stair, both sides
            foreach (float x in new[] { 7.95f, 4.65f })
                p.Rail(t, $"B Stair Rail {x:0.0}", new[] { new Vector3(x, 0, 5.55f), new Vector3(x, 0.9f, 5.55f), new Vector3(x, 0.9f, 6.0f), new Vector3(x, -0.30f, 8.4f), new Vector3(x, -1.35f, 8.4f) }, r, new[] { (new Vector3(x, 0.30f, 7.2f), new Vector3(x, -0.75f, 7.2f)) });
            // C stair along the open side, continuing as guard rail on the west edge
            float zr = 48.75f;
            p.Rail(t, "C Stair Rail", new[] { new Vector3(2.55f, 0, zr), new Vector3(2.55f, 0.9f, zr), new Vector3(3.0f, 0.9f, zr), new Vector3(6.9f, -1.05f, zr), new Vector3(8.4f, -1.05f, zr), new Vector3(8.4f, -2.1f, zr) }, r, new[] { (new Vector3(4.35f, 0.225f, zr), new Vector3(4.35f, -0.75f, zr)), (new Vector3(5.85f, -0.525f, zr), new Vector3(5.85f, -1.50f, zr)) });
            var posts = new List<(Vector3, Vector3)>(); foreach (float z in new[] { 44.25f, 45.75f, 47.1f }) posts.Add((new Vector3(2.85f, 0.9f, z), new Vector3(2.85f, 0, z)));
            p.Rail(t, "C Guard Rail", new[] { new Vector3(2.85f, 0, 42.75f), new Vector3(2.85f, 0.9f, 42.75f), new Vector3(2.85f, 0.9f, 48.45f), new Vector3(2.85f, 0, 48.45f) }, r, posts.ToArray());
            p.Rail(t, "C Guard Rail Mid", new[] { new Vector3(2.85f, 0.45f, 42.75f), new Vector3(2.85f, 0.45f, 48.45f) }, r * 0.75f, new (Vector3, Vector3)[0]);

            // glazing bars: one upright and four transoms per window, in front of the diffusing glass
            foreach (float z in WindowZ)
            {
                var bars = new PartMesh(); float x = HallX + 0.545f; bars.Box(new Vector3(x, 3.9f, z), new Vector3(0.05f, 6.0f, 0.04f), 0);
                foreach (float y in new[] { 2.1f, 3.3f, 4.5f, 5.7f }) bars.Box(new Vector3(x, y, z), new Vector3(0.05f, 0.04f, 0.9f), 0);
                var o = p.MeshObject($"Window Bars {z:0.0}", bars.ToMesh($"Window Bars {z:0.0}"), new[] { p.Mats[(int)M.Door] }, false, 0, t, false);
                GameObjectUtility.SetStaticEditorFlags(o, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
            }

            // closed steel door behind the player
            var d = new PartMesh(); d.Box(new Vector3(-8.985f, 1.035f, -7.05f), new Vector3(0.05f, 2.07f, 0.96f), 0); d.Box(new Vector3(-8.955f, 1.035f, -7.05f), new Vector3(0.02f, 2.03f, 0.90f), 0);
            d.Box(new Vector3(-8.97f, 1.06f, -7.56f), new Vector3(0.09f, 2.12f, 0.06f), 0); d.Box(new Vector3(-8.97f, 1.06f, -6.54f), new Vector3(0.09f, 2.12f, 0.06f), 0); d.Box(new Vector3(-8.97f, 2.10f, -7.05f), new Vector3(0.09f, 0.06f, 1.08f), 0);
            d.Tube(new List<Vector3> { new Vector3(-8.945f, 1.02f, -6.72f), new Vector3(-8.89f, 1.02f, -6.72f), new Vector3(-8.89f, 1.02f, -6.86f) }, 0.010f, 12, 1);
            p.MeshObject("Door", d.ToMesh("Door"), new[] { p.Mats[(int)M.Door], p.Mats[(int)M.Metal] }, false, 0, t);
        }

        static void Water(PoolsParts p)
        {
            var w = p.Go("Water").transform;
            p.Body(w, "B Pool", new Vector3(PoolX0, Deep, PoolZ0), new Vector3(PoolX1, Level, PoolZ1), Level, true, 1f, new Vector3(0, Level, 0), new Vector3(HallX, 9.6f, HallZ), new Vector3(PoolX0, Deep, PoolZ0), new Vector3(PoolX1, Level, PoolZ1));
            p.Body(w, "C Tank", new Vector3(TankX0, TankY, TankZ0), new Vector3(TankX1, Level, TankZ1), Level, true, 0.85f, new Vector3(0, Level, RoomCZ0), new Vector3(TankX1, RoomCY, RoomCZ1), new Vector3(TankX0, TankY, TankZ0), new Vector3(TankX1, Level, TankZ1), b => b.inscatter = new Color(0.055f, 0.125f, 0.125f));
            p.Body(w, "D Passage", new Vector3(TunX0, TunY0, PoolZ1), new Vector3(TunX1, TunY1, TankZ0), Level, false, 0f, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, b => b.inscatter = new Color(0.055f, 0.125f, 0.125f));
            p.Body(w, "E Foot Bath", new Vector3(6f, -0.15f, -2.4f), new Vector3(8.1f, -0.05f, -1.2f), -0.05f, true, 0.70f, new Vector3(6f, -0.05f, -6f), new Vector3(8.1f, 2.7f, 0f), new Vector3(6f, -0.15f, -2.4f), new Vector3(8.1f, -0.05f, -1.2f));
            var sys = p.Go("Water System").AddComponent<WaterSystem>(); sys.puddles = new[] { new Vector4(0.15f, -6.85f, 0.80f, 1f), new Vector4(1.25f, -7.05f, 0.85f, 1f), new Vector4(2.35f, -7.40f, 0.60f, 0.9f), new Vector4(7.2f, -0.35f, 0.5f, 0.8f), new Vector4(2.1f, 41.1f, 0.6f, 0.8f) };
        }

        static void Probes(PoolsParts p)
        {
            var t = p.Go("Reflection Probes").transform;
            p.Probe(t, "Probe A1", new Vector3(-1.5f, 1.5f, -7.05f), new Vector3(-9f, 0, -8.1f), new Vector3(8.1f, 2.7f, -6f), 256, 1);
            p.Probe(t, "Probe A2", new Vector3(7.05f, 1.5f, -3.6f), new Vector3(6f, -0.15f, -8.1f), new Vector3(8.1f, 2.7f, 0f), 256, 2);
            p.Probe(t, "Probe B Nave", new Vector3(10.5f, 3.3f, 18f), new Vector3(AisleX, -0.3f, 0), new Vector3(HallX, HallY, HallZ), 512, 1);
            p.Probe(t, "Probe B Aisle", new Vector3(1.5f, 1.8f, 18f), new Vector3(0, 0, 0), new Vector3(AisleX - 0.01f, AisleY, HallZ), 512, 2);
            p.Probe(t, "Probe Passage", new Vector3(2.55f, 1.5f, 37.8f), new Vector3(1.5f, 0, HallZ), new Vector3(3.6f, 2.7f, RoomCZ0), 128, 3);
            p.Probe(t, "Probe C", new Vector3(6f, 2.1f, 45.0f), new Vector3(0, -0.3f, RoomCZ0), new Vector3(TankX1, RoomCY, RoomCZ1), 512, 1);
            PoolsLighting.AddProbeVolume(p.Root, new Bounds(new Vector3(6.3f, 2.7f, 22.05f), new Vector3(31.5f, 15.6f, 61.5f)));
        }
    }
}
