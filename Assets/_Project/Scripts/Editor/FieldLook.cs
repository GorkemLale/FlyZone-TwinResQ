using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// The training field's outdoor look (#108): a post-processing profile for daylight and the camera settings
    /// that show it. URP built-ins only. Every value here is a starting point for the human's look review.
    /// </summary>
    internal static class FieldLook
    {
        internal const string VolumePath = "Assets/_Project/Settings/FieldVolume.asset";
        internal const string VolumeName = "Post Processing";

        // Daylight grade: ACES keeps the bright sky from clipping; a little exposure and contrast give depth, slightly
        // less saturation calms the lime grass, a touch of warmth and a soft vignette frame the drone.
        internal const float PostExposure = .15f;
        internal const float Contrast = 14f;
        internal const float Saturation = -6f;
        internal const float Temperature = 4f;
        internal const float BloomThreshold = 1.1f;
        internal const float BloomIntensity = .15f;
        internal const float VignetteIntensity = .16f;

        /// <summary>Creates or updates the profile asset, so a rebuild applies changed values too.</summary>
        internal static VolumeProfile Profile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (!profile)
            {
                if (File.Exists(VolumePath)) throw new IOException($"Unexpected asset at {VolumePath}");
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumePath);
            }

            HangarLook.Get<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            var colour = HangarLook.Get<ColorAdjustments>(profile);
            colour.postExposure.Override(PostExposure);
            colour.contrast.Override(Contrast);
            colour.saturation.Override(Saturation);
            HangarLook.Get<WhiteBalance>(profile).temperature.Override(Temperature);
            var bloom = HangarLook.Get<Bloom>(profile);
            bloom.threshold.Override(BloomThreshold);
            bloom.intensity.Override(BloomIntensity);
            bloom.scatter.Override(.65f);
            var vignette = HangarLook.Get<Vignette>(profile);
            vignette.intensity.Override(VignetteIntensity);
            vignette.smoothness.Override(.5f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }

        /// <summary>A global volume with the field profile.</summary>
        internal static Volume AddVolume(Transform parent)
        {
            var go = new GameObject(VolumeName);
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();
            return volume;
        }

        /// <summary>Post-processing on, with SMAA so thin poles and gate edges stop crawling.</summary>
        internal static void SetUpCamera(Camera camera)
        {
            // TryGetComponent, not ??: in the editor a missing component is a fake null that ?? does not see.
            if (!camera.TryGetComponent(out UniversalAdditionalCameraData data)) data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
        }
    }
}
