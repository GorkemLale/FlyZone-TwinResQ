using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Makes the player. Windows x64 is the demo's target; the Linux player is the same game, to try it out on a Linux machine.
    /// In batch mode (tools/build-player.sh) a failed build ends the editor with an exit code.
    /// </summary>
    public static class PlayerBuilder
    {
        internal const string ProductName = "FlyZone TwinResQ", CompanyName = "FlyZone", FileName = "FlyZone-TwinResQ";
        internal const string WindowsPath = "Builds/Windows/" + FileName + ".exe";
        internal const string LinuxPath = "Builds/Linux/" + FileName + ".x86_64";

        [MenuItem("FlyZone/Build/Player (Windows x64)")]
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, WindowsPath);

        [MenuItem("FlyZone/Build/Player (Linux x64)")]
        public static void Linux() => Build(BuildTarget.StandaloneLinux64, LinuxPath);

        /// <summary>The player settings kept in ProjectSettings.asset: the game's name and a window that fits the screen.</summary>
        [MenuItem("FlyZone/Build/Player Settings")]
        public static void ApplySettings()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            AssetDatabase.SaveAssets();
        }

        static void Build(BuildTarget target, string path)
        {
            ApplySettings();
            // A left-over file of an earlier build must not end up in this one.
            string folder = Path.GetDirectoryName(path);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
            });
            var summary = report.summary;
            Debug.Log($"[FlyZone] Player {target}: {summary.result}, {summary.totalSize / (1024 * 1024)} MB, {summary.totalErrors} errors, {summary.totalTime.TotalSeconds:0} s, {path}");
            if (summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
