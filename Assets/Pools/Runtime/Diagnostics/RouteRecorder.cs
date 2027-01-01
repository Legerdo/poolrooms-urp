using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pools
{
    /// <summary>
    /// Offline recording of the running player: fixed 1/60 s steps, the finished back buffer is piped to ffmpeg and the
    /// mixed listener output is written next to it. Not a performance run.
    /// </summary>
    public sealed class RouteRecorder : MonoBehaviour
    {
        Process m_Encoder; FileStream m_Audio; NativeArray<float> m_Samples; byte[] m_Bytes, m_Frame; RenderTexture m_Target; long m_Written; int m_Channels; public int Frames { get; private set; } public string Failure { get; private set; }

        /// <summary>AudioRenderer hands out whole mixer blocks only, so one block has to be exactly one video frame (800 samples at 48 kHz and 60 fps).</summary>
        public static void PrepareSound(int fps = 60) { var c = AudioSettings.GetConfiguration(); c.dspBufferSize = AudioSettings.outputSampleRate / fps; if (!AudioSettings.Reset(c)) UnityEngine.Debug.LogWarning("POOLS RECORD mixer block not accepted"); }

        public void Begin(string folder, string ffmpeg, int fps = 60)
        {
            Directory.CreateDirectory(folder); Time.captureFramerate = fps; int w = Screen.width, h = Screen.height; m_Target = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); m_Target.Create(); m_Frame = new byte[w * h * 4];
            m_Encoder = Process.Start(new ProcessStartInfo { FileName = ffmpeg, Arguments = $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {w}x{h} -r {fps} -i - -c:v h264_nvenc -preset p5 -cq 19 -pix_fmt yuv420p \"{Path.Combine(folder, "video.mp4")}\"", UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true });
            m_Channels = AudioSettings.speakerMode == AudioSpeakerMode.Stereo ? 2 : AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2; m_Audio = new FileStream(Path.Combine(folder, "audio.f32"), FileMode.Create); File.WriteAllText(Path.Combine(folder, "audio.txt"), $"{AudioSettings.outputSampleRate} {m_Channels}"); bool sound = AudioRenderer.Start(); UnityEngine.Debug.Log($"POOLS RECORD sound {sound}, {AudioSettings.driverCapabilities} {AudioSettings.speakerMode} {AudioSettings.outputSampleRate} Hz, capture {Time.captureFramerate}, frame samples {AudioRenderer.GetSampleCountForCaptureFrame()}"); StartCoroutine(Loop());
        }

        /// <summary>In 1 MB pieces: one 14 MB pipe write can fail with "no system resources" and would end the recording early.</summary>
        bool Send() { try { var s = m_Encoder.StandardInput.BaseStream; for (int o = 0; o < m_Frame.Length; o += 1 << 20) s.Write(m_Frame, o, Math.Min(1 << 20, m_Frame.Length - o)); return true; } catch (IOException e) { Failure = e.Message; return false; } }

        IEnumerator Loop()
        {
            var wait = new WaitForEndOfFrame();
            while (m_Encoder != null)
            {
                yield return wait; if (m_Encoder == null) yield break;
                ScreenCapture.CaptureScreenshotIntoRenderTexture(m_Target); var r = AsyncGPUReadback.Request(m_Target, 0, TextureFormat.RGBA32); r.WaitForCompletion(); if (!r.hasError) { r.GetData<byte>().CopyTo(m_Frame); if (!Send()) yield break; Frames++; } else { Failure = "readback failed"; yield break; }
                int n = AudioRenderer.GetSampleCountForCaptureFrame() * m_Channels; if (n <= 0) continue; if (!m_Samples.IsCreated || m_Samples.Length != n) { if (m_Samples.IsCreated) m_Samples.Dispose(); m_Samples = new NativeArray<float>(n, Allocator.Persistent); m_Bytes = new byte[n * 4]; }
                AudioRenderer.Render(m_Samples); m_Samples.Reinterpret<byte>(4).CopyTo(m_Bytes); m_Audio.Write(m_Bytes, 0, m_Bytes.Length); m_Written += n;
            }
        }

        public void End()
        {
            if (m_Encoder == null) return; UnityEngine.Debug.Log($"POOLS RECORD {Frames} frames, {m_Written / m_Channels} samples"); AudioRenderer.Stop(); m_Encoder.StandardInput.Close(); m_Encoder.WaitForExit(60000); m_Encoder = null; m_Audio.Dispose(); if (m_Samples.IsCreated) m_Samples.Dispose(); Time.captureFramerate = 0;
        }

        void OnDestroy() => End();
    }
}
