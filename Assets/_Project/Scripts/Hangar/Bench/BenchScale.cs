using System;
using FlyZone.Core.Rules;
using UnityEngine;

namespace FlyZone.Hangar.Bench
{
    /// <summary>
    /// How much bigger or smaller a variant looks than the bench's reference model, from catalog data only.
    /// Unknown sizes keep the reference size (scale 1) rather than guess.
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
                    return Vector3.one * Ratio(Largest(variant), Largest(reference));
            }
        }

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
