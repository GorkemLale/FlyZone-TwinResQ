using System;
using UnityEngine;

namespace FlyZone.Core
{
    /// <summary>What of the drone the learner can colour (#120).</summary>
    public enum LookPart { Frame, Propellers, Lights }

    /// <summary>A colour to choose, with its English name (a <see cref="Text.Loc"/> key).</summary>
    public readonly struct Swatch
    {
        public readonly string Name;
        public readonly Color Color;
        public readonly bool Original; // leaves the part as its maker made it

        public Swatch(string name, Color color, bool original = false) => (Name, Color, Original) = (name, color, original);
    }

    /// <summary>
    /// The colours of the learner's drone. The choice is kept in <see cref="GameSettings"/>, not in the
    /// <see cref="DroneLoadout"/>, so it can never change how the drone flies.
    /// </summary>
    public static class DroneLook
    {
        static readonly Color Orange = new Color(1, .42f, .03f), Yellow = new Color(1, .8f, .05f), Green = new Color(.12f, .75f, .22f),
            Turquoise = new Color(.05f, .78f, .78f), Blue = new Color(.08f, .33f, .95f), Purple = new Color(.5f, .18f, .88f),
            Pink = new Color(1, .3f, .62f), White = new Color(.93f, .93f, .93f);

        static readonly Swatch[] Paints =
        {
            new Swatch("Original", new Color(.3f, .32f, .35f), true), new Swatch("Red", new Color(.85f, .06f, .05f)), new Swatch("Orange", Orange),
            new Swatch("Yellow", Yellow), new Swatch("Green", Green), new Swatch("Turquoise", Turquoise), new Swatch("Blue", Blue),
            new Swatch("Purple", Purple), new Swatch("Pink", Pink), new Swatch("White", White),
        };

        // The front lights. No red, orange or pink: the rear lights are always red, so the learner can tell which way the drone looks.
        static readonly Swatch[] FrontLights =
        {
            new Swatch("White", Color.white), new Swatch("Yellow", Yellow), new Swatch("Green", Green),
            new Swatch("Turquoise", Turquoise), new Swatch("Blue", Blue), new Swatch("Purple", Purple),
        };

        public static readonly Color RearLight = new Color(1, .04f, .03f);

        public static readonly LookPart[] Parts = (LookPart[])Enum.GetValues(typeof(LookPart));

        public static Swatch[] Choices(LookPart part) => part == LookPart.Lights ? FrontLights : Paints;

        public static Swatch Chosen(LookPart part) => Choices(part)[GameSettings.Look(part)];

        /// <summary>The next colour (or the one before), round and round; for the keyboard.</summary>
        public static void Cycle(LookPart part, int step)
        {
            int count = Choices(part).Length;
            GameSettings.SetLook(part, ((GameSettings.Look(part) + step) % count + count) % count);
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), BaseMap = Shader.PropertyToID("_BaseMap"), Emission = Shader.PropertyToID("_EmissionColor");
        const float Glow = 3;

        /// <summary>Colours a renderer without touching its material, which other drones share.</summary>
        public static void Paint(Renderer renderer, LookPart part)
        {
            if (renderer == null) return;
            var swatch = Chosen(part);
            if (swatch.Original)
            {
                renderer.SetPropertyBlock(null);
                return;
            }
            var block = new MaterialPropertyBlock();
            var material = renderer.sharedMaterial;
            var color = swatch.Color;
            if (material != null && material.HasProperty(BaseColor)) color.a = material.GetColor(BaseColor).a; // a blur disc stays see-through
            block.SetColor(BaseColor, color);
            if (part == LookPart.Lights) block.SetColor(Emission, swatch.Color * Glow);
            // Paint covers the carbon weave; without this the dark picture would swallow the colour.
            else if (color.a >= 1) block.SetTexture(BaseMap, Texture2D.whiteTexture);
            renderer.SetPropertyBlock(block);
        }
    }
}
