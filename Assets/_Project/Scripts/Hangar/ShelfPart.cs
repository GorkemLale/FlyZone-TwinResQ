using System;
using UnityEngine;

namespace FlyZone.Hangar.Stands
{
    /// <summary>
    /// One catalog part on its shelf behind the bench. Under the pointer it comes forward and turns, so it can be looked
    /// at from all sides; picked, it is carried to the bench. While it is on the drone its place on the shelf is empty.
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
        bool known, held;
        float forward, yaw, carried, carrySeconds;
        Action arrived;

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

        /// <summary>The pointer is on the part.</summary>
        public void SetHeld(bool value)
        {
            held = value && !Taken;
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
            (forward, yaw) = (0, 0);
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
            // Back on the shelf it faces the front again, the short way round.
            yaw = held ? Mathf.Repeat(yaw + turnSpeed * dt, 360) : Mathf.MoveTowardsAngle(yaw, 0, 720 * dt);
            model.localPosition = home + reach * Mathf.SmoothStep(0, 1, forward);
            model.localRotation = Quaternion.Euler(0, yaw, 0) * homeTurn;
            if (!held && forward <= 0 && Mathf.Approximately(Mathf.DeltaAngle(yaw, 0), 0)) enabled = false;
        }
    }
}
