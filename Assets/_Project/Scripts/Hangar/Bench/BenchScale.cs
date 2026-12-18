using System;
using FlyZone.Core.Rules;
using UnityEngine;

namespace FlyZone.Hangar.Bench
{
    /// <summary>
    /// How much bigger or smaller a variant looks than the bench's reference model, from catalog data only:
    /// the wheelbase for frames, the diameter for propellers, the dimensions when both parts have them,
    /// otherwise the cube root of the mass ratio (same density). With neither, the reference size (scale 1).
    /// </summary>
    public static class BenchScale
    {
        /// <summary>Frame size ratio from the wheelbase; also moves the motor, ESC and propeller mounts.</summary>
        public static float Frame(Part variant, Part reference) =>
            Ratio(Number(variant, "wheelbaseMm"), Number(reference, "wheelbaseMm"));

        public static Vector3 Of(Part variant, Part reference)
        {
            if (variant == null || reference == null) return Vector3.one;
            switch (variant.Slot)
            {
                case "frame":
                    return Vector3.one * Frame(variant, reference);
                case "propeller":
                    // Diameter sets the disc; blade thickness stays.
                    float disc = Ratio(variant.DiameterIn, reference.DiameterIn);
                    return new Vector3(disc, 1, disc);
                default:
                    var (size, referenceSize) = (Largest(variant), Largest(reference));
                    if (size.HasValue && referenceSize.HasValue) return Vector3.one * Ratio(size, referenceSize);
                    // No size in the catalog: estimate a visual size from the mass, as if the part were as
                    // dense as the reference. Visual only; the catalog keeps the size unknown.
                    return Vector3.one * Mathf.Pow(Ratio(variant.MassG, reference.MassG), 1f / 3);
            }
        }

        /// <summary>A board that drives several motors (a 4-in-1 ESC) sits in the stack, not on the arms.</summary>
        public static bool IsStackBoard(Part part) => part != null && part.Slot == "esc" && part.Channels > 1;

        static double? Largest(Part part) =>
            part.LengthMm.HasValue && part.WidthMm.HasValue && part.HeightMm.HasValue
                ? Math.Max(part.LengthMm.Value, Math.Max(part.WidthMm.Value, part.HeightMm.Value))
                : (double?)null;

        static double? Number(Part part, string key) =>
            part != null && part.Specs.TryGetValue(key, out var value) && value is double number ? number : (double?)null;

        static float Ratio(double? variant, double? reference) =>
            variant > 0 && reference > 0 ? (float)(variant.Value / reference.Value) : 1f;
    }
}
