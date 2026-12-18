using UnityEngine;

namespace FlyZone.Missions
{
    public enum GateDirection
    {
        None,
        /// <summary>Through the opening along the gate's +Z (its forward).</summary>
        Forward,
        /// <summary>Through the opening against the gate's forward.</summary>
        Backward,
    }

    /// <summary>
    /// Pure gate geometry. Points are in the gate opening's local space: the opening is centred on the origin in
    /// the XY plane, and +Z is the way through. A step counts when it crosses the plane inside the opening.
    /// </summary>
    public static class GateCrossing
    {
        public static GateDirection Classify(Vector3 from, Vector3 to, Vector2 openingSize)
        {
            GateDirection direction;
            if (from.z < 0f && to.z >= 0f) direction = GateDirection.Forward;
            else if (from.z > 0f && to.z <= 0f) direction = GateDirection.Backward;
            else return GateDirection.None;

            float t = from.z / (from.z - to.z);
            Vector3 hit = Vector3.LerpUnclamped(from, to, t);
            bool inside = Mathf.Abs(hit.x) <= openingSize.x * 0.5f && Mathf.Abs(hit.y) <= openingSize.y * 0.5f;
            return inside ? direction : GateDirection.None;
        }
    }
}
