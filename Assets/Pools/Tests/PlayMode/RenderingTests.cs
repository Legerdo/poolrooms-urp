using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Pools.Tests
{
    /// <summary>What the real game camera shows, as numbers. Needs a graphics device.</summary>
    public sealed class RenderingTests
    {
        [UnityTest] public IEnumerator WaterColourIsContinuousWhereTheTunnelMeetsThePool()
        {
            yield return SceneManager.LoadSceneAsync("Poolrooms"); yield return null;
            var view = Object.FindAnyObjectByType<PoolsView>(); var cam = view.Camera; var motor = Object.FindAnyObjectByType<PlayerMotor>(); motor.enabled = false; foreach (var menu in Object.FindObjectsByType<SettingsMenu>()) menu.CaptureCursor = false;
            var rt = new RenderTexture(320, 180, 32, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); var tex = new Texture2D(320, 180, TextureFormat.RGBAHalf, false, true); cam.targetTexture = rt; cam.fieldOfView = 70; var level = new float[4];
            for (int i = 0; i < level.Length; i++)   // 6 cm steps; the bodies of water meet at z = 30, between the second and the third
            {
                cam.transform.SetPositionAndRotation(new Vector3(8.7f, -1.95f, 30.09f - 0.06f * i), Quaternion.Euler(0, 180, 0)); for (int k = 0; k < 24; k++) yield return null; yield return new WaitForEndOfFrame();
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 320, 180), 0, 0); RenderTexture.active = null; foreach (var c in tex.GetPixels()) level[i] += (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / (320 * 180);
            }
            cam.targetTexture = null; rt.Release(); Object.Destroy(rt); Object.Destroy(tex); TestContext.WriteLine(string.Join(" ", level)); Assert.Greater(level[0], 0.005f, "black picture");
            for (int i = 1; i < level.Length; i++) Assert.Less(Mathf.Abs(level[i] / level[i - 1] - 1), 0.02f, $"brightness step {i}: {level[i - 1]} to {level[i]}");
        }
    }
}
