using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Pure ground-clearance helper keeping a camera position at or above a minimum height over ground.
    /// </summary>
    public static class CameraGroundClearance
    {
        /// <summary>
        /// Returns <paramref name="desiredPosition"/> raised along world Y so it sits at least
        /// <paramref name="minHeightAboveGround"/> metres above <paramref name="groundHeight"/>.
        /// Leaves the position unchanged if <paramref name="groundHeight"/> is not finite.
        /// Negative or non-finite clearance values are treated as zero.
        /// </summary>
        public static Vector3 ClampAboveGround(
            Vector3 desiredPosition,
            float groundHeight,
            float minHeightAboveGround)
        {
            if (!float.IsFinite(groundHeight) || !float.IsFinite(desiredPosition.y))
            {
                return desiredPosition;
            }

            float clearance = !float.IsFinite(minHeightAboveGround) || minHeightAboveGround < 0f
                ? 0f
                : minHeightAboveGround;

            float minY = groundHeight + clearance;
            if (desiredPosition.y < minY)
            {
                desiredPosition.y = minY;
            }

            return desiredPosition;
        }
    }
}
