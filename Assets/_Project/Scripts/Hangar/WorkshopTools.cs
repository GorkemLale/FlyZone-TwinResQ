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
