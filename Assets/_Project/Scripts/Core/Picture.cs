using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FlyZone.Core
{
    /// <summary>How the picture is drawn: quicker on a slow computer, or as beautiful as the game can.</summary>
    public enum PictureQuality
    {
        Fast,
        Balanced,
        Beautiful,
    }

    /// <summary>Puts the picture settings on the screen.</summary>
    public static class Picture
    {
        /// <summary>What a quality costs: the share of the screen's resolution that is drawn, and how far shadows reach.</summary>
        internal static (float scale, float shadowDistance) Of(PictureQuality quality) => quality switch
        {
            PictureQuality.Fast => (.6f, 12f),
            PictureQuality.Balanced => (.8f, 30f),
            _ => (1f, 50f),
        };

        internal static Func<string> Graphics = () => SystemInfo.graphicsDeviceName;

        /// <summary>
        /// Where a computer starts until its player chooses. Graphics built into the processor, as in most school laptops,
        /// start on Fast: at full HD an Intel UHD draws the garage 54 times a second on Fast and only 30 on Beautiful.
        /// </summary>
        internal static PictureQuality Suggested => BuiltIn(Graphics()) ? PictureQuality.Fast : PictureQuality.Beautiful;

        internal static bool BuiltIn(string graphics)
        {
            bool Has(string word) => graphics.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
            if (string.IsNullOrEmpty(graphics)) return false;
            // Intel's Arc and AMD's cards of their own ("Radeon RX 6600") are quick enough; "Radeon Vega 8 Graphics" is built in.
            return Has("Intel") && !Has("Arc")
                || Has("Radeon") && graphics.TrimEnd().EndsWith("Graphics", StringComparison.OrdinalIgnoreCase)
                || Has("Microsoft Basic");
        }

        internal static void Apply(PictureQuality quality)
        {
            // In the editor this would rewrite the project's quality settings and render pipeline asset.
            if (Application.isEditor) return;
            // One picture for every picture of the screen: more would only heat a laptop and drain its battery.
            QualitySettings.vSyncCount = 1;
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)) return;
            (pipeline.renderScale, pipeline.shadowDistance) = Of(quality);
        }

        // Unity remembers the window itself, also when the player changes it with Alt+Enter, so the game keeps no copy.
        internal static Func<bool> IsFullScreen = () => Screen.fullScreen;
        internal static Action<bool> MakeFullScreen = full =>
        {
            if (Application.isEditor) return;
            int width = Display.main.systemWidth, height = Display.main.systemHeight;
            if (full) Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(width * 3 / 4, height * 3 / 4, FullScreenMode.Windowed);
        };
    }
}
