using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using M = Pools.EditorTools.PoolsAssets.M;

namespace Pools.EditorTools
{
    /// <summary>Reduced slice of room B: one pillar row, ceiling slot, real pool edge and submerged stair in one view.</summary>
    public static class PoolsTestSection
    {
        public const string ScenePath = PoolsAssets.Root + "/Scenes/B_TestSection.unity";

        [MenuItem("Pools/2. Build B Test Section")]
        public static void Build() => Build(false);
        public static void Build(bool preview)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var p = new PoolsParts("B_TestSection"); var g = p.Grid;
            const float L = -0.21f;
            g.Air(0, 0, 0, 10.8f, 6, 14.4f).Air(3.6f, -2.4f, 3f, 9f, 0, 12f);
            for (int i = 0; i < 12; i++) g.Solid(3.6f, -2.4f, 3f + 0.3f * i, 6f, -0.15f * (i + 1), 3.3f + 0.3f * i);
            g.Solid(2.1f, 0, 7.8f, 2.7f, 6, 8.4f).Solid(7.2f, -2.4f, 7.8f, 7.8f, 6, 8.4f);
            g.Air(4.8f, 6, 3.6f, 7.2f, 7.2f, 10.8f);
            g.Cut(1, -0.45f).Cut(0, 3.3f, 3.45f, 6.6f, 6.9f).Cut(2, 3.9f, 11.1f);
            g.MaterialOf = (c, n) =>
            {
                if (c.y > 5.9f) return (int)M.Ceiling;
                if (c.y < -0.001f && c.y > -0.45f && n.y == 0 && !(c.x < 6f && c.z < 6.6f && c.x > 3.6f && n.z > 0 && c.z > 3.01f)) return (int)M.Mosaic;
                if (n.y > 0 && Mathf.Abs(c.y) < 0.01f) return c.x > 3.3f && c.x < 3.45f && c.z > 3 && c.z < 12 ? (int)M.Grate : (int)M.Floor;
                if (c.y < 0) return n.y > 0 && c.y < -2.3f && c.x > 6.6f && c.x < 6.9f && c.z > 3.9f && c.z < 11.1f ? (int)M.Lane : (int)M.Basin;
                return (int)M.Wall;
            };
            g.RegionOf = (a, f, n) => a.y < 0 ? "Basin" : "Hall";
            foreach (float z in new[] { 2.4f, 7.2f, 12f }) g.Air(10.8f, 0.9f, z - 0.3f, 11.25f, 3.9f, z + 0.3f);
            p.BuildShell(r => 1f);

            var lights = p.Go("Lights").transform; var white = new Color(1f, 0.972f, 0.905f) * 9f;
            for (int i = 0; i < 2; i++) p.Panel(lights, new Vector3(6f, 7.17f, 5.4f + 3.6f * i), Vector3.down, Vector3.forward, 1.8f, 3.0f, white);
            for (int i = 0; i < 3; i++) p.Panel(lights, new Vector3(11.235f, 2.4f, 2.4f + 4.8f * i), Vector3.left, Vector3.up, 0.57f, 2.97f, new Color(1f, 0.965f, 0.89f) * 11f);

            p.Rail(p.Root, "Stair Rail", new[] { new Vector3(6.0f - 0.15f, 0.0f, 2.7f), new Vector3(5.85f, 0.9f, 2.7f), new Vector3(5.85f, 0.9f, 3.0f), new Vector3(5.85f, -0.75f, 6.3f), new Vector3(5.85f, -1.65f, 6.3f) }, 0.021f, new[] { (new Vector3(5.85f, 0.45f, 3.9f), new Vector3(5.85f, -0.6f, 3.9f)) });

            var water = p.Go("Water").transform;
            p.Body(water, "B Pool", new Vector3(3.6f, -2.4f, 3f), new Vector3(9f, L, 12f), L, true, 1f, new Vector3(0, L, 0), new Vector3(10.8f, 6.6f, 14.4f), new Vector3(3.6f, -2.4f, 3f), new Vector3(9f, L, 12f));
            var sys = p.Go("Water System").AddComponent<WaterSystem>();

            p.Probe(p.Root, "Probe Hall", new Vector3(5.4f, 2.4f, 5.4f), new Vector3(0, -0.3f, 0), new Vector3(10.8f, 6f, 14.4f), 512, 1);
            PoolsLighting.AddProbeVolume(p.Root, new Bounds(new Vector3(5.4f, 2.4f, 7.2f), new Vector3(11.4f, 10.5f, 15f)));
            MakeView(p, new Vector3(1.5f, 1.62f, 1.5f), new Vector3(7f, 0f, 9f));
            sys.Upload();
            PoolsLighting.Apply(scene, 20f, preview);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        public static PoolsView MakeView(PoolsParts p, Vector3 eye, Vector3 look)
        {
            var vg = new GameObject("Look"); var vol = vg.AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PoolsAssets.ProfilePath);
            var cg = new GameObject("Main Camera") { tag = "MainCamera" }; cg.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            var cam = cg.AddComponent<Camera>(); cam.nearClipPlane = 0.04f; cam.farClipPlane = 120; cam.fieldOfView = 70; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.allowMSAA = false;
            var d = cam.GetUniversalAdditionalCameraData(); d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.TemporalAntiAliasing; d.antialiasingQuality = AntialiasingQuality.High; d.dithering = true;
            var ts = d.taaSettings; ts.quality = TemporalAAQuality.VeryHigh; ts.contrastAdaptiveSharpening = 0.15f; d.taaSettings = ts;
            cg.AddComponent<AudioListener>();
            var pg = new GameObject("Water Views"); var pr = pg.AddComponent<PlanarReflection>(); pr.source = cam; pr.planeHeight = -0.21f; pr.cullingMask = ~(1 << 4);
            var view = cg.AddComponent<PoolsView>(); view.planar = pr; var rv = pg.AddComponent<RefractionView>(); rv.source = cam; rv.planeHeight = pr.planeHeight; rv.cullingMask = pr.cullingMask; view.refraction = rv; view.volume = vol; return view;
        }
    }
}
