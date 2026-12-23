using System;
using UnityEngine;

namespace FlyZone.Missions
{
    /// <summary>
    /// A gate the drone flies through. It sits on the gate root (forward = +Z, origin on the ground between the
    /// posts) and checks each step of the drone's path geometrically, so it needs no collider or rigidbody and
    /// works with any <see cref="FlyZone.Core.IDroneTelemetry"/>, however fast it moves.
    /// </summary>
    public sealed class GateTrigger : MonoBehaviour
    {
        [SerializeField, Min(0), Tooltip("Order of this gate in the field; missions refer to gates by this index.")]
        int index;
        [SerializeField, Tooltip("Inner opening, width × height, in metres.")]
        Vector2 openingSize = new Vector2(2f, 3f);
        [SerializeField, Tooltip("Shown while this is the next gate to fly through.")]
        GameObject nextMarker;

        public int Index => index;
        public Vector2 OpeningSize => openingSize;

        public event Action<GateTrigger, GateDirection> Passed;

        public void Configure(int gateIndex, Vector2 opening, GameObject marker)
        {
            index = gateIndex;
            openingSize = opening;
            nextMarker = marker;
        }

        /// <summary>The middle of the opening, in world space.</summary>
        public Vector3 Middle => transform.TransformPoint(Vector3.up * (openingSize.y * 0.5f));

        /// <summary>True when this place is past the gate: a pilot coming from there would fly through it the wrong way.</summary>
        public bool IsPast(Vector3 world) => transform.InverseTransformPoint(world).z > 0f;

        /// <summary>Checks one step of the drone's path in world space; raises <see cref="Passed"/> and returns the direction if it went through.</summary>
        public GateDirection Check(Vector3 worldFrom, Vector3 worldTo)
        {
            Vector3 centre = Vector3.up * (openingSize.y * 0.5f);
            Vector3 from = transform.InverseTransformPoint(worldFrom) - centre;
            Vector3 to = transform.InverseTransformPoint(worldTo) - centre;
            GateDirection direction = GateCrossing.Classify(from, to, openingSize);
            if (direction != GateDirection.None) Passed?.Invoke(this, direction);
            return direction;
        }

        public void SetNext(bool isNext)
        {
            if (nextMarker != null && nextMarker.activeSelf != isNext) nextMarker.SetActive(isNext);
        }
    }
}
