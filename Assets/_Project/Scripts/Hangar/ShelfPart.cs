using System;
using UnityEngine;

namespace FlyZone.Hangar.Stands
{
    /// <summary>
    /// One catalog part on its shelf behind the bench. Looked at (under the pointer, or chosen in the info card) it comes
    /// forward and turns, so it can be seen from all sides; picked, it is carried to the bench. While it is on the drone its
    /// place on the shelf is empty. All parts share one turning angle: the next one goes on where the last one was, so two
    /// parts can be compared from the same side.
    /// </summary>
    public sealed class ShelfPart : MonoBehaviour
    {
        const float ReachSeconds = .22f, CarryArcM = .22f;

        [SerializeField] string slot, id;
        [SerializeField, Tooltip("Holds the model; moves while the part is looked at or carried.")] Transform model;
        [SerializeField, Tooltip("How far the part comes forward, in the shelf's own axes (m).")] Vector3 reach;
        [SerializeField, Tooltip("Degrees per second while it is held; 0 for what hangs on the wall.")] float turnSpeed;

        Vector3 home, from, target;
        Quaternion homeTurn;
        bool known, held, wanted;
        float forward, turned, carried, carrySeconds;
        Action arrived;

        /// <summary>The angle every held part turns at (degrees). It only moves on while one is held.</summary>
        internal static float SharedTurn { get; set; }

        /// <summary>How far the part has come forward, 0 to 1.</summary>
        public float Forward => forward;
        public bool Held => held;

        public string Slot => slot;
        public string Id => id;
        public bool Taken { get; private set; }
        public bool Carried => arrived != null;
        internal Transform Model => model;

        public void Configure(string partSlot, string partId, Transform visual, Vector3 comesForward, float degreesPerSecond) =>
            (slot, id, model, reach, turnSpeed) = (partSlot, partId, visual, comesForward, degreesPerSecond);

        void Know()
        {
            if (known) return;
            (home, homeTurn, known) = (model.localPosition, model.localRotation, true);
        }

        /// <summary>The part is looked at.</summary>
        public void SetHeld(bool value)
        {
            wanted = value;
            value &= !Taken;
            // From the angle it shows now the short way to the common one.
            if (value && !held) turned += Mathf.DeltaAngle(turned, SharedTurn);
            held = value;
            enabled = true;
        }

        /// <summary>The part is on the drone (its place is empty) or back on the shelf.</summary>
        public void SetTaken(bool value)
        {
            Know();
            Taken = value;
            held = false;
            if (arrived == null) PutBack();
            model.gameObject.SetActive(!value);
            if (!value && wanted) SetHeld(true); // just taken off the drone in the info card: it shows itself
            if (TryGetComponent(out Collider hit)) hit.enabled = !value;
        }

        /// <summary>Flies the part to a place in the world; calls back once, when it is there.</summary>
        public void Carry(Vector3 to, float seconds, Action whenThere)
        {
            Know();
            (from, target, carried, carrySeconds, arrived) = (model.position, to, 0, Mathf.Max(.01f, seconds), whenThere);
            enabled = true;
        }

        void PutBack()
        {
            (forward, turned) = (0, 0);
            model.SetLocalPositionAndRotation(home, homeTurn);
        }

        void Update() => Step(Time.deltaTime);

        internal void Step(float dt)
        {
            Know();
            if (arrived != null)
            {
                carried += dt / carrySeconds;
                float k = Mathf.SmoothStep(0, 1, carried);
                model.position = Vector3.Lerp(from, target, k) + Vector3.up * (CarryArcM * Mathf.Sin(k * Mathf.PI));
                if (carried < 1) return;
                var there = arrived;
                arrived = null;
                PutBack();
                there();
                return;
            }
            forward = Mathf.MoveTowards(forward, held ? 1 : 0, dt / ReachSeconds);
            if (held) SharedTurn = Mathf.Repeat(turned += turnSpeed * dt, 360);
            // Right in front any full turns can be left out without a jump.
            if (forward >= 1) turned = Mathf.DeltaAngle(0, turned);
            // On its shelf it faces the front; on the way it turns to the common angle, or back.
            float near = Mathf.SmoothStep(0, 1, forward);
            model.localPosition = home + reach * near;
            model.localRotation = Quaternion.Euler(0, turned * near, 0) * homeTurn;
            if (!held && forward <= 0) enabled = false;
        }
    }
}
