using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Pools
{
    /// <summary>Per-frame timings of a release player, buffered without allocation and written once at the end.</summary>
    public sealed class FrameStats
    {
        const int Capacity = 400000; readonly float[] m_Frame = new float[Capacity], m_Gpu = new float[Capacity], m_Main = new float[Capacity], m_Render = new float[Capacity], m_Wait = new float[Capacity], m_Total = new float[Capacity], m_X = new float[Capacity], m_Z = new float[Capacity];
        readonly FrameTiming[] m_Latest = new FrameTiming[1]; public int Count { get; private set; } public int MissingTimings { get; private set; } int m_Gc0; long m_Heap0;

        public void Sample(Vector3 position)
        {
            FrameTimingManager.CaptureFrameTimings(); if (Count == 0) { m_Gc0 = GC.CollectionCount(0); m_Heap0 = GC.GetTotalMemory(false); } if (Count >= Capacity) return; int i = Count++; m_Frame[i] = Time.unscaledDeltaTime * 1000f; m_X[i] = position.x; m_Z[i] = position.z;
            if (FrameTimingManager.GetLatestTimings(1, m_Latest) == 0 || m_Latest[0].gpuFrameTime <= 0) { MissingTimings++; m_Gpu[i] = m_Main[i] = m_Render[i] = m_Wait[i] = m_Total[i] = float.NaN; return; }
            var t = m_Latest[0]; m_Gpu[i] = (float)t.gpuFrameTime; m_Main[i] = (float)t.cpuMainThreadFrameTime; m_Render[i] = (float)t.cpuRenderThreadFrameTime; m_Wait[i] = (float)t.cpuMainThreadPresentWaitTime; m_Total[i] = (float)t.cpuFrameTime;
        }

        static string F(double v) => double.IsNaN(v) ? "null" : v.ToString("0.###", CultureInfo.InvariantCulture);

        string Describe(string name, float[] data)
        {
            var v = new float[Count]; int n = 0; double sum = 0; for (int i = 0; i < Count; i++) if (!float.IsNaN(data[i])) { v[n++] = data[i]; sum += data[i]; }
            if (n == 0) return $"\"{name}\": null"; Array.Sort(v, 0, n); float P(double q) => v[Math.Min(n - 1, (int)Math.Ceiling(q * n) - 1)];
            return $"\"{name}\": {{ \"samples\": {n}, \"mean\": {F(sum / n)}, \"p50\": {F(P(0.5))}, \"p95\": {F(P(0.95))}, \"p99\": {F(P(0.99))}, \"max\": {F(v[n - 1])} }}";
        }

        public void Write(string folder, string header)
        {
            Directory.CreateDirectory(folder); string gc = $"\"gcCollections\": {GC.CollectionCount(0) - m_Gc0}, \"managedHeapGrowthBytes\": {GC.GetTotalMemory(false) - m_Heap0}"; double sum = 0; int over = 0; for (int i = 0; i < Count; i++) { sum += m_Frame[i]; if (m_Frame[i] > 33.3f) over++; }
            File.WriteAllText(Path.Combine(folder, "summary.json"), "{ " + header + $", \"frames\": {Count}, \"seconds\": {F(sum / 1000)}, \"averageFps\": {F(Count / (sum / 1000))}, \"framesOver33ms\": {over}, \"framesWithoutTimings\": {MissingTimings}, {gc},\n  {Describe("frameMs", m_Frame)},\n  {Describe("gpuMs", m_Gpu)},\n  {Describe("cpuMainThreadMs", m_Main)},\n  {Describe("cpuRenderThreadMs", m_Render)},\n  {Describe("cpuMainPresentWaitMs", m_Wait)},\n  {Describe("cpuFrameMs", m_Total)} }}\n");
            var b = new StringBuilder("frame,ms,gpu,cpuMain,cpuRender,presentWait,x,z\n"); for (int i = 0; i < Count; i++) b.Append(i).Append(',').Append(F(m_Frame[i])).Append(',').Append(F(m_Gpu[i])).Append(',').Append(F(m_Main[i])).Append(',').Append(F(m_Render[i])).Append(',').Append(F(m_Wait[i])).Append(',').Append(F(m_X[i])).Append(',').Append(F(m_Z[i])).Append('\n');
            File.WriteAllText(Path.Combine(folder, "frames.csv"), b.ToString());
        }
    }
}
