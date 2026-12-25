using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.EngineDiagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Makes the player. Windows x64 is the demo's target; the Linux player is the same game, to try it out on a Linux machine.
    /// In batch mode (tools/build-player.sh) a failed build ends the editor with an exit code.
    /// </summary>
    public static class PlayerBuilder
    {
        internal const string ProductName = "FlyZone TwinResQ", CompanyName = "FlyZone", FileName = "FlyZone-TwinResQ";
        /// <summary>The number of the newest release in CHANGELOG.md.</summary>
        internal const string Version = "0.2.0";
        internal const string WindowsPath = "Builds/Windows/" + FileName + ".exe";
        internal const string LinuxPath = "Builds/Linux/" + FileName + ".x86_64";

        [MenuItem("FlyZone/Build/Player (Windows x64)")]
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, WindowsPath);

        [MenuItem("FlyZone/Build/Player (Linux x64)")]
        public static void Linux() => Build(BuildTarget.StandaloneLinux64, LinuxPath);

        /// <summary>
        /// The player settings kept in ProjectSettings: the game's name and version, a window that fits the screen, the graphics
        /// interface on Windows, and nothing sent to Unity. Children play this game, so it collects no statistics or diagnostics about them or their computer.
        /// </summary>
        [MenuItem("FlyZone/Build/Player Settings")]
        public static void ApplySettings()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, WindowsGraphics);
            EngineDiagnosticsSettings.enabled = false;
            var settings = PlayerSettingsObject();
            settings.FindProperty(StatisticsProperty).boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Only Direct3D 11. Left to itself Unity takes Direct3D 12 on most computers since about 2015, where the old
        /// drivers of a school computer are the least reliable; every Windows 10 and 11 has Direct3D 11.
        /// </summary>
        internal static readonly GraphicsDeviceType[] WindowsGraphics = { GraphicsDeviceType.Direct3D11 };

        // Unity has no public property for its hardware statistics, only this field of the player settings.
        const string StatisticsProperty = "submitAnalytics";

        static SerializedObject PlayerSettingsObject() =>
            new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);

        internal static bool SendsStatistics => PlayerSettingsObject().FindProperty(StatisticsProperty).boolValue;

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
