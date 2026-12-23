using System.Collections.Generic;
using UnityEngine;

namespace FlyZone.Hangar.Cameras
{
    /// <summary>The slots installed since the bench was last shown, newest last, each once.</summary>
    public sealed class BenchFocusQueue
    {
        readonly List<string> slots = new List<string>();

        public void Add(string slot)
        {
            if (string.IsNullOrEmpty(slot)) return;
            slots.Remove(slot);
            slots.Add(slot);
        }

        public void Remove(string slot) => slots.Remove(slot);

        public string[] Take()
        {
            var taken = slots.ToArray();
            slots.Clear();
            return taken;
        }
    }

    /// <summary>Plain maths for the bench close-up, covered by EditMode tests.</summary>
    public static class BenchFocusMath
    {
        /// <summary>The close-ups' field of view (degrees, vertical).</summary>
        public const float FieldOfView = 36f;

        /// <summary>From how far the picture is <paramref name="halfHeight"/> metres high above and below its middle.</summary>
        public static float Distance(float halfHeight, float fieldOfView) => halfHeight / Mathf.Tan(fieldOfView * Mathf.Deg2Rad / 2);

        /// <summary>The field of view that shows this half height from a distance, within what still looks natural.</summary>
        public static float FieldOfViewAt(float halfHeight, float distance) =>
            Mathf.Clamp(2 * Mathf.Atan(halfHeight / Mathf.Max(.01f, distance)) * Mathf.Rad2Deg, 10f, 62f);

        public static Vector3 Position(Bounds bounds, Quaternion rotation, float back) =>
            bounds.center - rotation * Vector3.forward * back;

        /// <summary>
        /// Half the picture's height (at the part) that fits the bounds, seen along <paramref name="rotation"/>, with padding; never below
        /// <paramref name="min"/> nor above <paramref name="max"/> (the whole-drone view).
        /// </summary>
        public static float HalfHeight(Bounds bounds, Quaternion rotation, float aspect, float padding, float min, float max)
        {
            Quaternion toView = Quaternion.Inverse(rotation);
            float halfX = 0f, halfY = 0f;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                Vector3 v = toView * Vector3.Scale(corner, bounds.extents);
                halfX = Mathf.Max(halfX, Mathf.Abs(v.x));
                halfY = Mathf.Max(halfY, Mathf.Abs(v.y));
            }

            float size = Mathf.Max(halfY, halfX / Mathf.Max(.1f, aspect)) * Mathf.Max(1f, padding);
            return Mathf.Clamp(size, min, Mathf.Max(min, max));
        }
    }
}
