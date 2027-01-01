using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pools.EditorTools
{
    /// <summary>Player settings of the Windows release build.</summary>
    public static class PoolsBuild
    {
        [MenuItem("Pools/Configure Windows Build")]
        public static string Configure()
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Pools/Scenes/Poolrooms.unity", true) };
            EditorUserBuildSettings.development = false; EditorUserBuildSettings.allowDebugging = false; EditorUserBuildSettings.connectProfiler = false;
            PlayerSettings.productName = "Poolrooms"; PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12 });
            PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.enableFrameTimingStats = true; PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.defaultIsNativeResolution = true; PlayerSettings.runInBackground = true; PlayerSettings.resizableWindow = true;
            AssetDatabase.SaveAssets(); return $"{EditorBuildSettings.scenes.Length} scene, development {EditorUserBuildSettings.development}";
        }
    }
}
