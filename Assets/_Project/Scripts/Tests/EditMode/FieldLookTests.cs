using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FlyZone.Tests.EditMode
{
    /// <summary>Issue #108: the training field's outdoor look.</summary>
    public sealed class FieldLookTests
    {
        [Test]
        public void TheProfileGradesDaylightAndARebuildChangesNothing()
        {
            VolumeProfile profile = FieldLook.Profile();
            Assert.AreEqual(FieldLook.VolumePath, AssetDatabase.GetAssetPath(profile));
            int components = profile.components.Count;
            int subAssets = AssetDatabase.LoadAllAssetsAtPath(FieldLook.VolumePath).Length;

            Assert.IsTrue(profile.TryGet(out Tonemapping tone));
            Assert.IsTrue(tone.mode.overrideState);
            Assert.AreEqual(TonemappingMode.ACES, tone.mode.value);
            Assert.IsTrue(profile.TryGet(out ColorAdjustments colour));
            Assert.AreEqual(FieldLook.PostExposure, colour.postExposure.value);
            Assert.AreEqual(FieldLook.Saturation, colour.saturation.value);
            Assert.IsTrue(profile.TryGet(out WhiteBalance white));
            Assert.AreEqual(FieldLook.Temperature, white.temperature.value);
            Assert.IsTrue(profile.TryGet(out Bloom bloom));
            Assert.AreEqual(FieldLook.BloomIntensity, bloom.intensity.value);
            Assert.IsTrue(profile.TryGet(out Vignette vignette));
            Assert.AreEqual(FieldLook.VignetteIntensity, vignette.intensity.value);

            Assert.AreSame(profile, FieldLook.Profile(), "same asset");
            Assert.AreEqual(components, profile.components.Count, "no duplicate overrides");
            Assert.AreEqual(subAssets, AssetDatabase.LoadAllAssetsAtPath(FieldLook.VolumePath).Length, "no extra sub-assets");
        }

        [Test]
        public void ACameraGetsPostProcessingAndSmaa()
        {
            var go = new GameObject("Cam");
            try
            {
                var cam = go.AddComponent<Camera>();
                FieldLook.SetUpCamera(cam);
                FieldLook.SetUpCamera(cam);
                Assert.AreEqual(1, go.GetComponents<UniversalAdditionalCameraData>().Length);
                var data = go.GetComponent<UniversalAdditionalCameraData>();
                Assert.IsTrue(data.renderPostProcessing);
                Assert.AreEqual(AntialiasingMode.SubpixelMorphologicalAntiAliasing, data.antialiasing);
                Assert.AreEqual(AntialiasingQuality.High, data.antialiasingQuality);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
