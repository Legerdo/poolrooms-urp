using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pools.EditorTools
{
    /// <summary>Frozen comparison viewpoints. Do not edit a set after its baseline is captured: add a new one.</summary>
    public static class PoolsShots
    {
        static ShotCapture.Shot S(string n, float x, float y, float z, float lx, float ly, float lz, float fov = 70, float t = 20) => new ShotCapture.Shot { name = n, position = new Vector3(x, y, z), lookAt = new Vector3(lx, ly, lz), fov = fov, time = t };

        public static readonly Dictionary<string, ShotCapture.Shot[]> Sets = new Dictionary<string, ShotCapture.Shot[]>
        {
            ["BTest"] = new[]
            {
                S("01_overview", 1.5f, 1.62f, 1.5f, 7f, 0f, 9f),
                S("02_lateral_a", 1.0f, 1.62f, 4.5f, 8f, -0.4f, 7.5f),
                S("03_lateral_b", 1.0f, 1.62f, 6.0f, 8f, -0.4f, 9.0f),
                S("04_lateral_c", 1.0f, 1.62f, 7.5f, 8f, -0.4f, 10.5f),
                S("05_stairs", 4.8f, 1.62f, 1.2f, 4.9f, -1.0f, 5.5f),
                S("06_grazing", 6.5f, 0.05f, 4.0f, 6.0f, -0.1f, 12f),
                S("07_underwater", 7.8f, -1.3f, 11.0f, 4.8f, -1.1f, 4.0f),
                S("08_look_up", 6.3f, -1.9f, 8.1f, 6.3f, 6f, 8.9f, 80),
            },
            ["Level"] = new[]
            {
                S("A1_start", -8.1f, 1.62f, -7.05f, 0f, 1.25f, -7.05f),
                S("A2_puddle", -1.2f, 1.62f, -6.9f, 2.2f, 0.0f, -7.0f),
                S("A3_bend", 5.4f, 1.62f, -7.2f, 7.4f, 1.3f, -4.0f),
                S("A4_exit", 7.05f, 1.62f, -4.2f, 7.3f, 1.5f, 6f),
                S("B1_reveal", 7.05f, 1.62f, 0.9f, 10.2f, 1.2f, 18f),
                S("B2_west_edge", 4.0f, 1.62f, 10.2f, 14f, -0.4f, 17f),
                S("B3_lateral_exit", 4.0f, 1.62f, 15.0f, 10.5f, -0.9f, 12.2f),
                S("B4_aisle", 1.5f, 1.62f, 3.0f, 3.2f, 1.3f, 20f),
                S("B5_north", 18.6f, 1.62f, 33.6f, 7f, 1.0f, 12f),
                S("B6_water_level", 9.0f, 0.02f, 9.6f, 11f, 0.25f, 26f),
                S("B7_stairs", 6.3f, 1.62f, 4.2f, 7.0f, -1.2f, 9.5f),
                S("B8_deep", 10.2f, -1.9f, 19.5f, 8.7f, -2.0f, 30f),
                S("C1_passage", 2.55f, 1.62f, 36.6f, 5.0f, 0.6f, 46f),
                S("C2_tank", 1.5f, 1.62f, 49.5f, 9.5f, -1.2f, 45f),
                S("C3_stairs", 2.1f, 1.62f, 49.5f, 7.0f, -1.8f, 49.2f),
                S("C4_under", 7.8f, -2.2f, 49.0f, 8.7f, -2.4f, 42.6f),
                S("C5_look_up", 8.4f, -3.3f, 46.8f, 8.1f, 3f, 45.4f, 80),
                S("C6_tunnel", 8.7f, -1.9f, 41.4f, 8.7f, -2.0f, 30f),
                S("C7_line", 6.0f, -0.20f, 47.4f, 9.5f, -0.5f, 43.0f),
            },
            // spots named by the independent review of Level/12_release
            ["Detail"] = new[]
            {
                S("D1_window", 18.6f, 1.62f, 11.4f, 21.3f, 6.0f, 13.2f, 45),
                S("D2_rail_b", 6.0f, 1.62f, 5.0f, 7.95f, -0.45f, 7.7f, 45),
                S("D3_foot_bath", 7.05f, 1.62f, -4.2f, 7.05f, -0.15f, -1.7f, 60),
                S("D4_skylight", 10.5f, 1.62f, 2.0f, 10.5f, 8.2f, 14f),
                S("D5_pillar", 12.0f, 1.62f, 4.8f, 14.85f, -0.6f, 10.8f, 50),
                S("D6_water_near", 3.9f, 1.62f, 14.0f, 8.0f, -0.21f, 14.6f, 60),
                S("D7_rail_c", 2.1f, 1.62f, 49.5f, 5.85f, -0.7f, 48.75f, 35),
                S("D8_ceiling_a", -4.5f, 1.62f, -7.05f, 0f, 2.6f, -7.05f),
            },
        };

        /// <summary>Play mode only. Returns immediately; "done.txt" appears in the folder when every shot is written.</summary>
        public static string Capture(string set, string folder, string mode = "Planar", string only = "")
        {
            var view = Object.FindAnyObjectByType<PoolsView>(); if (view == null || !Application.isPlaying) return "no view or not playing";
            foreach (var m in Object.FindObjectsByType<PlayerMotor>()) m.enabled = false;      // fixed comparison viewpoints only, never a movement check
            foreach (var m in Object.FindObjectsByType<SettingsMenu>()) m.enabled = false;
            view.SetReflection((ReflectionMode)System.Enum.Parse(typeof(ReflectionMode), mode));
            string dir = System.IO.Path.Combine("Captures", folder); System.IO.Directory.CreateDirectory(dir); string done = System.IO.Path.Combine(dir, "done.txt"); System.IO.File.Delete(done);
            var shots = Sets[set].Where(s => only.Length == 0 || only.Split(',').Any(o => s.name.StartsWith(o))).ToArray();
            view.StartCoroutine(ShotCapture.Run(view.GetComponent<Camera>(), shots, dir, 2560, 1440, 28, () => System.IO.File.WriteAllText(done, set + " " + mode + " " + System.DateTime.Now.ToString("s"))));
            return "capturing " + shots.Length;
        }
    }
}
