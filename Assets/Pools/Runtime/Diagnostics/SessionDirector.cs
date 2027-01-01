using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pools
{
    /// <summary>
    /// Start-up options. Without arguments this is the plain game. Arguments (all optional):
    /// -poolsRoute, -poolsBench folder, -poolsSeconds n, -poolsWarmup n, -poolsRecord folder, -poolsFfmpeg path,
    /// -poolsReflection probe|ssr|planar, -poolsFps n (0 = uncapped, VSync off), -poolsMenuShot file.
    /// </summary>
    [DefaultExecutionOrder(-400)]
    public sealed class SessionDirector : MonoBehaviour
    {
        public PlayerMotor player; public PoolsView view; public SettingsMenu menu;
        RouteDriver m_Route; FrameStats m_Stats; string m_Folder; bool m_Measuring; float m_Seconds = 300, m_Warmup = 30, m_Started; public RouteDriver Route => m_Route;

        static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i < 0 ? null : i + 1 < a.Length && !a[i + 1].StartsWith("-pools") ? a[i + 1] : ""; }
        static float Number(string name, float fallback) => float.TryParse(Arg(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;

        void Start()
        {
            switch (Arg("-poolsReflection")) { case "probe": view.SetReflection(ReflectionMode.ProbeOnly); break; case "ssr": view.SetReflection(ReflectionMode.ScreenSpace); break; case "planar": view.SetReflection(ReflectionMode.Planar); break; }
            float fps = Number("-poolsFps", -1); if (fps >= 0) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = fps > 0 ? Mathf.RoundToInt(fps) : -1; }
            if (!string.IsNullOrEmpty(Arg("-poolsMenuShot"))) { menu.CaptureCursor = false; menu.Show(true); StartCoroutine(MenuShot(Arg("-poolsMenuShot"))); return; }
            string bench = Arg("-poolsBench"), record = Arg("-poolsRecord"); if (Arg("-poolsRoute") == null && bench == null && record == null) return;
            menu.CaptureCursor = false; menu.Show(false); m_Route = new RouteDriver(RouteDriver.Standard) { Loop = bench != null }; player.Input = m_Route; m_Route.Hold = !string.IsNullOrEmpty(record); m_Folder = bench ?? record;
            if (bench != null) { m_Seconds = Number("-poolsSeconds", 300); m_Warmup = Number("-poolsWarmup", 30); m_Stats = new FrameStats(); StartCoroutine(Bench()); }
            else { if (!string.IsNullOrEmpty(record)) RouteRecorder.PrepareSound(); StartCoroutine(Once(record)); }   // before AudioDirector creates its voices
        }

        void Update() { if (m_Measuring) m_Stats.Sample(player.transform.position); else if (m_Stats != null) FrameTimingManager.CaptureFrameTimings(); }

        IEnumerator Bench()
        {
            // warm up on the real route, then start the clock at the next lap boundary so that every lap inside the window is complete
            float launch = Time.realtimeSinceStartup; File.WriteAllText(Path.Combine(Directory.CreateDirectory(m_Folder).FullName, "launch.txt"), $"first frame ready after {launch:0.00} s");
            while (m_Route.Laps < 1 || Time.realtimeSinceStartup - launch < m_Warmup) { if (m_Route.Failure != null) { Finish("warmup failed"); yield break; } yield return null; }
            int firstLap = m_Route.Laps; m_Started = Time.realtimeSinceStartup; m_Measuring = true; File.WriteAllText(Path.Combine(m_Folder, "measuring.txt"), DateTime.Now.ToString("o")); int lap = firstLap;
            while (m_Route.Failure == null) { if (m_Route.Laps != lap) { lap = m_Route.Laps; if (Time.realtimeSinceStartup - m_Started >= m_Seconds) break; } yield return null; }
            m_Measuring = false; Finish(m_Route.Failure == null ? $"completed {m_Route.Laps - firstLap} laps" : "failed");
        }

        /// <summary>One picture of the opened settings menu, to check its font in the built player.</summary>
        IEnumerator MenuShot(string file) { while (!SplashScreen.isFinished) yield return null; yield return new WaitForSecondsRealtime(1); ScreenCapture.CaptureScreenshot(file); yield return new WaitForSecondsRealtime(1); Application.Quit(0); }

        IEnumerator Once(string record)
        {
            RouteRecorder r = null; if (!string.IsNullOrEmpty(record)) { while (!SplashScreen.isFinished) yield return null; m_Route.Hold = false; r = gameObject.AddComponent<RouteRecorder>(); r.Begin(record, Arg("-poolsFfmpeg") ?? "ffmpeg"); }
            while (!m_Route.Finished && m_Route.Failure == null) yield return null;
            float end = Time.time + 1.0f; while (Time.time < end) yield return null;
            if (r != null) { r.End(); if (r.Failure != null) { Debug.LogError("POOLS RECORD incomplete: " + r.Failure); Application.Quit(4); yield break; } } m_Folder ??= ""; Finish(m_Route.Failure == null ? "completed 1 lap" : "failed");
        }

        void Finish(string result)
        {
            string log = string.Join("\n", m_Route.Log);
            if (!string.IsNullOrEmpty(m_Folder))
            {
                Directory.CreateDirectory(m_Folder); File.WriteAllText(Path.Combine(m_Folder, "route.txt"), result + "\n" + log + "\n");
                m_Stats?.Write(m_Folder, $"\"result\": \"{result}\", \"failure\": {(m_Route.Failure == null ? "null" : "\"" + m_Route.Failure + "\"")}, \"gpu\": \"{SystemInfo.graphicsDeviceName}\", \"api\": \"{SystemInfo.graphicsDeviceType}\", \"cpu\": \"{SystemInfo.processorType.Trim()}\", \"resolution\": \"{Screen.width}x{Screen.height}\", \"renderScale\": {((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline).renderScale.ToString(CultureInfo.InvariantCulture)}, \"developmentBuild\": {(Debug.isDebugBuild ? "true" : "false")}, \"vSync\": {QualitySettings.vSyncCount}, \"targetFps\": {Application.targetFrameRate}, \"reflection\": \"{view.reflection}\", \"swimStateChanges\": {player.StateChanges}, \"submergeChanges\": {player.SubmergeChanges}");
            }
            Debug.Log("POOLS ROUTE " + result + "\n" + log); Application.Quit(m_Route.Failure == null ? 0 : 3);
        }
    }
}
