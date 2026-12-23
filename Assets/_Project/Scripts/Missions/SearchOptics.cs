using FlyZone.Core.Rules;
using UnityEngine;

namespace FlyZone.Missions
{
    /// <summary>What the drone's search camera can do, read from the build: a gimbal camera tilts and sees further, an
    /// optical zoom further still, and a companion computer points out possible people. Plain C#.</summary>
    public readonly struct SearchKit
    {
        /// <summary>Held level and tilted by the pilot; otherwise the camera is the fixed FPV camera, which looks where the drone does.</summary>
        public readonly bool Gimbal;
        public readonly float MaxZoom;
        public readonly bool Companion;

        public SearchKit(bool gimbal, float maxZoom, bool companion) => (Gimbal, MaxZoom, Companion) = (gimbal, Mathf.Max(1f, maxZoom), companion);

        /// <summary>The game zooms no further than this: at 30× a swaying drone loses the person at once.</summary>
        public const float ZoomLimit = 4f;

        /// <param name="gimbal">The build's gimbal camera, or null.</param>
        public static SearchKit From(Part gimbal, Part companion)
        {
            float zoom = gimbal != null && gimbal.Specs.TryGetValue("opticalZoom", out var value) && value is double times ? (float)times : 1f;
            return new SearchKit(gimbal != null, Mathf.Min(zoom, ZoomLimit), companion != null);
        }
    }

    /// <summary>Geometry of finding a person in the camera picture. Plain C#, unit-tested.</summary>
    public static class SearchOptics
    {
        /// <summary>How far away a person is still large enough in the picture, at a vertical field of view of 90°.</summary>
        public const float RangeAt90DegM = 12f;
        public const float MaxRangeM = 60f;
        /// <summary>A companion computer notices something this many times further away than a person can be recognised.</summary>
        public const float CompanionReach = 1.8f;
        /// <summary>Part of the picture (from the middle) in which a person counts; the very edge does not.</summary>
        public const float Frame = .9f;

        /// <summary>A narrower view shows a person larger, so it reaches further.</summary>
        public static float Range(float verticalFovDeg) =>
            Mathf.Min(MaxRangeM, RangeAt90DegM / Mathf.Tan(Mathf.Clamp(verticalFovDeg, 1f, 170f) * .5f * Mathf.Deg2Rad));

        /// <summary>The field of view at a zoom factor: the picture gets that many times larger.</summary>
        public static float Zoomed(float verticalFovDeg, float zoom) =>
            2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(verticalFovDeg * .5f * Mathf.Deg2Rad) / Mathf.Max(1f, zoom));

        /// <summary>True when the point is inside the picture.</summary>
        public static bool InPicture(Vector3 camera, Quaternion rotation, float verticalFovDeg, float aspect, Vector3 point)
        {
            Vector3 local = Quaternion.Inverse(rotation) * (point - camera);
            if (local.z <= 0f) return false;
            float half = Mathf.Tan(verticalFovDeg * .5f * Mathf.Deg2Rad) * local.z * Frame;
            return Mathf.Abs(local.y) <= half && Mathf.Abs(local.x) <= half * aspect;
        }

        /// <summary>
        /// How high above somebody a level camera that looks <paramref name="uptiltDeg"/> above the horizon can fly and still
        /// recognise them: from higher up, the ones near enough are below the picture and the ones in it too far away.
        /// </summary>
        public static float HighestAbove(float verticalFovDeg, float uptiltDeg)
        {
            float below = Mathf.Atan(Mathf.Tan(verticalFovDeg * .5f * Mathf.Deg2Rad) * Frame) - uptiltDeg * Mathf.Deg2Rad;
            return Range(verticalFovDeg) * Mathf.Sin(Mathf.Clamp(below, 0f, Mathf.PI * .5f));
        }

        /// <summary>Bearing of a place seen from the drone in degrees, 0 ahead, positive to the right.</summary>
        public static float Bearing(Vector3 from, Quaternion attitude, Vector3 to)
        {
            Vector3 forward = Vector3.ProjectOnPlane(attitude * Vector3.forward, Vector3.up);
            return Vector3.SignedAngle(forward, Vector3.ProjectOnPlane(to - from, Vector3.up), Vector3.up);
        }
    }
}
