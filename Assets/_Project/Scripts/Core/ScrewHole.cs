using UnityEngine;

namespace FlyZone.Core
{
    /// <summary>
    /// Marks a modelled hole that a screw or a nut belongs in, in a part or in a frame. The part's model puts it exactly
    /// where its mesh has the hole, so whoever fixes the part never has to guess. +Y is the way the screw comes from and
    /// its zero is the surface the head presses on. A slot runs along +Z from its zero.
    /// </summary>
    public sealed class ScrewHole : MonoBehaviour
    {
        [SerializeField, Tooltip("Length of a slot between the centres of its round ends (model millimetres); 0 for a round hole.")]
        float slot;

        public float Slot => slot;

        public void Configure(float slotLength) => slot = slotLength;

        /// <summary>The place in the hole nearest to a point, in the axes of <paramref name="space"/>.</summary>
        public Vector3 Nearest(Transform space, Vector3 point)
        {
            var from = space.InverseTransformPoint(transform.position);
            var along = space.InverseTransformPoint(transform.TransformPoint(Vector3.forward * slot)) - from;
            float length = along.sqrMagnitude;
            return length < 1e-6f ? from : from + along * Mathf.Clamp01(Vector3.Dot(point - from, along) / length);
        }
    }
}
