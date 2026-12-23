using UnityEngine;

namespace FlyZone.Hangar.Cameras
{
    /// <summary>
    /// The tools and small parts of the bench, made by the Hangar builder in millimetres. Templates: each stands at its
    /// own zero with +Y pointing away from the drone, and is copied when needed.
    /// </summary>
    public sealed class WorkshopTools : MonoBehaviour
    {
        public GameObject hexDriver, nutDriver, screw, nut, connector, frontArrow, turnArrow, stand;
        /// <summary>A roll of insulating tape (its zero where the tape leaves it, on the plate) and scissors (zero at the pivot).</summary>
        public GameObject tapeRoll, scissors;
        /// <summary>The roll of insulating tape (mm): its diameter and its width.</summary>
        public const float TapeRollDiameter = 36, TapeRollWidth = 50;
        /// <summary>The scissors (mm, at scale 1): how far the blades reach past the pivot, and the height of the gap between
        /// the lower blade (BladeA, from 0) and the upper one (BladeB).</summary>
        public const float ScissorReach = 56, ScissorGap = 1.25f;

        /// <summary>A working copy of a template under the drone, whose units are millimetres.</summary>
        public static Transform Take(GameObject template, Transform drone)
        {
            if (template == null) return null;
            var copy = Instantiate(template, drone, false);
            copy.name = template.name;
            copy.SetActive(true);
            return copy.transform;
        }
    }
}
