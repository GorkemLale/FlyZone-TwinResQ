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
        // Calm, like a hand that takes the part off the shelf: half a second to come forward, a little less to go back.
        internal const float ReachSeconds = .5f, ReturnSeconds = .4f, CarryArcM = .22f;
        // Catching up with the common angle: eased, and never faster than this on top of the turning itself.
        internal const float TurnSettleSeconds = .45f, MaxCatchUpDegreesPerSecond = 150f;
        // Going back it unwinds a little quicker, and stays out in front until it is nearly straight (no turning inside the shelf).
        const float UnwindSeconds = .3f, MaxUnwindDegreesPerSecond = 300f, StaysOutPerDegree = 1f / 60, StraightDegrees = .5f;

        [SerializeField] string slot, id;
        [SerializeField, Tooltip("Holds the model; moves while the part is looked at or carried.")] Transform model;
        [SerializeField, Tooltip("How far the part comes forward, in the shelf's own axes (m).")] Vector3 reach;
        [SerializeField, Tooltip("Degrees per second while it is held; 0 for what hangs on the wall.")] float turnSpeed;

        Vector3 home, from, target;
        Quaternion homeTurn, fromTurn;
        bool known, held, wanted, returning;
        float forward, turned, shown, turnVelocity, carried, carrySeconds;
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
            // It heads for the common angle the short way from where it shows now; the turn itself is eased in Step.
            if (value && !held) turned = turnSpeed > 0 ? shown + Mathf.DeltaAngle(shown, SharedTurn) : 0; // what does not turn stays straight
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
            (from, fromTurn, target, carried, carrySeconds, arrived, returning) =
                (model.position, model.localRotation, to, 0, Mathf.Max(.01f, seconds), whenThere, false);
            enabled = true;
        }

        /// <summary>The choice was given up on the way: the part flies back to its place on the shelf, turning straight.</summary>
        public void Return(float seconds)
        {
            Know();
            Carry(model.parent ? model.parent.TransformPoint(home) : home, seconds, () => { });
            returning = true;
        }

        void PutBack()
        {
            (forward, turned, shown, turnVelocity) = (0, 0, 0, 0);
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
                if (returning) model.localRotation = Quaternion.Slerp(fromTurn, homeTurn, k);
                if (carried < 1) return;
                var there = arrived;
                arrived = null;
                PutBack();
                there();
                return;
            }

            if (held)
            {
                // The common angle goes on; what the eye sees follows it, and closes any gap softly.
                turned = Mathf.Repeat(turned + turnSpeed * dt, 360);
                if (turnSpeed > 0) SharedTurn = turned;
                shown += turnSpeed * dt;
                shown = Mathf.SmoothDampAngle(shown, turned, ref turnVelocity, TurnSettleSeconds, MaxCatchUpDegreesPerSecond, dt);
            }
            else shown = Mathf.SmoothDampAngle(shown, 0, ref turnVelocity, UnwindSeconds, MaxUnwindDegreesPerSecond, dt);
            shown = Mathf.Repeat(shown + 180, 360) - 180;

            forward = Mathf.MoveTowards(forward, held ? 1 : 0, dt / (held ? ReachSeconds : ReturnSeconds));
            if (!held)
            {
                float crooked = Mathf.Abs(shown);
                if (crooked > StraightDegrees) forward = Mathf.Max(forward, Mathf.Min(1, crooked * StaysOutPerDegree));
                else if (forward <= 0) (shown, turnVelocity) = (0, 0);
            }

            float near = Mathf.SmoothStep(0, 1, forward);
            model.localPosition = home + reach * near;
            model.localRotation = Quaternion.Euler(0, shown, 0) * homeTurn;
            if (!held && forward <= 0 && shown == 0) enabled = false;
        }
    }
}
