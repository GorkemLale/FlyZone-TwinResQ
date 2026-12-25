using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    /// <summary>
    /// Guards the project skeleton from issue #1: folders, assembly definitions,
    /// assembly boundaries (AGENTS.md §2) and required packages.
    /// </summary>
    public class ProjectStructureTests
    {
        const string ScriptsRoot = "Assets/_Project/Scripts";
        const string DroneAssembly = "FlyZone.Drone";

        static readonly string[] ExpectedAssemblies =
        {
            "FlyZone.Core", "FlyZone.Drone", "FlyZone.Hangar", "FlyZone.Missions",
            "FlyZone.UI", "FlyZone.EditorTools", "FlyZone.Tests.EditMode",
        };

        // Must never depend on the flight model, directly or through another FlyZone assembly.
        static readonly string[] DroneIndependentAssemblies =
        {
            "FlyZone.Core", "FlyZone.Hangar", "FlyZone.Missions", "FlyZone.UI",
        };

        // Full layout from AGENTS.md §2, including nested folders.
        static readonly string[] ExpectedFolders =
        {
            "Assets/_Project/Scripts", "Assets/_Project/Scripts/Core", "Assets/_Project/Scripts/Drone",
            "Assets/_Project/Scripts/Hangar", "Assets/_Project/Scripts/Missions", "Assets/_Project/Scripts/UI",
            "Assets/_Project/Scripts/Editor", "Assets/_Project/Scripts/Tests/EditMode",
            "Assets/_Project/Prefabs",
            "Assets/_Project/Scenes", "Assets/_Project/Scenes/Sandbox",
            "Assets/_Project/Data", "Assets/_Project/Data/Parts", "Assets/_Project/Data/Drone",
            "Assets/_Project/Data/Missions",
            "Assets/_Project/Art", "Assets/_Project/Art/Models", "Assets/_Project/Art/Materials",
            "Assets/_Project/Art/Textures", "Assets/_Project/Art/UI",
            "Assets/_Project/Audio", "Assets/_Project/Settings", "Assets/ThirdParty",
        };

        [Serializable]
        class AsmdefJson
        {
            public string name;
            public string rootNamespace;
            public string[] references = Array.Empty<string>();
            public string[] includePlatforms = Array.Empty<string>();
        }

        Dictionary<string, AsmdefJson> _asmdefs;

        [OneTimeSetUp]
        public void LoadAsmdefs()
        {
            _asmdefs = new Dictionary<string, AsmdefJson>();
            foreach (var guid in AssetDatabase.FindAssets("t:AssemblyDefinitionAsset", new[] { ScriptsRoot }))
            {
                var asm = Parse(AssetDatabase.GUIDToAssetPath(guid));
                _asmdefs[asm.name] = asm;
            }
        }

        static AsmdefJson Parse(string assetPath)
        {
            var asm = JsonUtility.FromJson<AsmdefJson>(File.ReadAllText(assetPath));
            asm.references ??= Array.Empty<string>();
            asm.includePlatforms ??= Array.Empty<string>();
            return asm;
        }

        // References may be written as names or as "GUID:<guid>" (Unity's "Use GUIDs" option).
        static string ResolveReferenceName(string reference)
        {
            const string prefix = "GUID:";
            if (!reference.StartsWith(prefix, StringComparison.Ordinal)) return reference;
            var path = AssetDatabase.GUIDToAssetPath(reference.Substring(prefix.Length));
            return string.IsNullOrEmpty(path) ? reference : Parse(path).name;
        }

        IEnumerable<string> FlyZoneReferencesOf(string assembly) =>
            _asmdefs[assembly].references
                .Select(ResolveReferenceName)
                .Where(r => r.StartsWith("FlyZone.", StringComparison.Ordinal));

        // Every FlyZone assembly reachable from 'assembly', following references transitively.
        HashSet<string> ReachableFrom(string assembly)
        {
            var seen = new HashSet<string>();
            var stack = new Stack<string>(FlyZoneReferencesOf(assembly));
            while (stack.Count > 0)
            {
                var next = stack.Pop();
                if (!seen.Add(next) || !_asmdefs.ContainsKey(next)) continue;
                foreach (var r in FlyZoneReferencesOf(next)) stack.Push(r);
            }
            return seen;
        }

        [TestCaseSource(nameof(ExpectedFolders))]
        public void Folder_Exists(string folder)
        {
            Assert.That(AssetDatabase.IsValidFolder(folder), Is.True, $"Missing folder {folder}");
        }

        [Test]
        public void AllSevenAssemblyDefinitions_Exist()
        {
            Assert.That(_asmdefs.Keys, Is.SupersetOf(ExpectedAssemblies));
        }

        [TestCaseSource(nameof(ExpectedAssemblies))]
        public void RootNamespace_MatchesAssemblyName(string assembly)
        {
            Assume.That(_asmdefs.ContainsKey(assembly), $"{assembly}.asmdef not found");
            Assert.That(_asmdefs[assembly].rootNamespace, Is.EqualTo(assembly));
        }

        // AC: Hangar, Missions and UI do not reference FlyZone.Drone (Core neither, since they all use it).
        [TestCaseSource(nameof(DroneIndependentAssemblies))]
        public void Assembly_DoesNotReachDrone(string assembly)
        {
            Assume.That(_asmdefs.ContainsKey(assembly), $"{assembly}.asmdef not found");
            Assert.That(ReachableFrom(assembly), Does.Not.Contain(DroneAssembly),
                $"{assembly} must talk to the drone only through FlyZone.Core interfaces (AGENTS.md §2).");
        }

        [Test]
        public void Core_ReferencesNoOtherFlyZoneAssembly()
        {
            Assert.That(FlyZoneReferencesOf("FlyZone.Core"), Is.Empty);
        }

        [Test]
        public void RuntimeAssemblies_DoNotReferenceEditorAssembly()
        {
            foreach (var runtime in new[] { "FlyZone.Core", "FlyZone.Drone", "FlyZone.Hangar", "FlyZone.Missions", "FlyZone.UI" })
                Assert.That(ReachableFrom(runtime), Does.Not.Contain("FlyZone.EditorTools"), runtime);
        }

        [Test]
        public void EditorAssembly_IsEditorOnly()
        {
            Assert.That(_asmdefs["FlyZone.EditorTools"].includePlatforms, Is.EquivalentTo(new[] { "Editor" }));
        }

        [TestCase("com.unity.cinemachine", 3)]
        [TestCase("com.unity.probuilder", 6)]
        public void RequiredPackage_IsInstalledWithMajorVersion(string package, int major)
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForPackageName(package);
            Assert.That(info, Is.Not.Null, $"{package} is not installed");
            Assert.That(info.version, Does.StartWith(major + "."));
        }

        [TestCase("Assets/TutorialInfo")]
        [TestCase("Assets/Readme.asset")]
        public void TemplateTutorialContent_IsRemoved(string path)
        {
            Assert.That(AssetDatabase.LoadMainAssetAtPath(path), Is.Null, $"{path} should be deleted");
        }

        [Test]
        public void WindowsPlayerUsesDirect3D11()
        {
            const BuildTarget windows = BuildTarget.StandaloneWindows64;
            Assert.IsFalse(PlayerSettings.GetUseDefaultGraphicsAPIs(windows), "Unity would take Direct3D 12 first.");
            CollectionAssert.AreEqual(PlayerBuilder.WindowsGraphics, PlayerSettings.GetGraphicsAPIs(windows));
        }

        [Test]
        public void ThePlayerCarriesTheNumberOfTheNewestRelease()
        {
            PlayerBuilder.ApplySettings();
            string newest = Regex.Match(File.ReadAllText("CHANGELOG.md"), @"^## \[(\d+\.\d+\.\d+)\]", RegexOptions.Multiline).Groups[1].Value;
            Assert.AreEqual((newest, newest), (PlayerBuilder.Version, PlayerSettings.bundleVersion));
        }

        [Test]
        public void ThePlayerSendsNothingToUnity()
        {
            PlayerBuilder.ApplySettings();
            Assert.IsFalse(PlayerBuilder.SendsStatistics, "hardware statistics");
            Assert.IsFalse(UnityEditor.EngineDiagnostics.EngineDiagnosticsSettings.enabled, "engine diagnostics");
        }
    }
}
