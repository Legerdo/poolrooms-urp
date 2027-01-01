using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Pools
{
    /// <summary>Fixed viewpoints rendered by the real game camera (same renderer, post, history) at 2560x1440.</summary>
    public static class ShotCapture
    {
        [Serializable] public struct Shot { public string name; public Vector3 position; public Vector3 lookAt; public float fov; public float time; }

        public static IEnumerator Run(Camera cam, IList<Shot> shots, string folder, int width = 2560, int height = 1440, int warmup = 28, Action onDone = null)
        {
            Directory.CreateDirectory(folder);
            // An 8 bit target makes URP drop HDR for the whole camera (no bloom, lamps clipped at 1), which the player never does.
            var rt = new RenderTexture(width, height, 32, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); rt.Create(); var flat = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); flat.Create();
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            float oldFov = cam.fieldOfView; cam.targetTexture = rt; int oldRate = Time.captureFramerate; Time.captureFramerate = 60;
            foreach (var s in shots)
            {
                if (WaterSystem.Instance != null) WaterSystem.Instance.ResetClock(s.time);
                cam.transform.SetPositionAndRotation(s.position, Quaternion.LookRotation(s.lookAt - s.position, Vector3.up)); cam.fieldOfView = s.fov > 0 ? s.fov : 70f;
                cam.GetUniversalAdditionalCameraData().resetHistory = true;
                for (int i = 0; i < warmup; i++) yield return null;
                yield return new WaitForEndOfFrame();
                Graphics.Blit(rt, flat); var prev = RenderTexture.active; RenderTexture.active = flat; tex.ReadPixels(new Rect(0, 0, width, height), 0, 0); RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(folder, s.name + ".png"), tex.EncodeToPNG());
            }
            cam.targetTexture = null; cam.fieldOfView = oldFov; Time.captureFramerate = oldRate; RenderTexture.active = null; rt.Release(); flat.Release(); UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(flat); UnityEngine.Object.Destroy(tex);
            onDone?.Invoke();
        }
    }
}
