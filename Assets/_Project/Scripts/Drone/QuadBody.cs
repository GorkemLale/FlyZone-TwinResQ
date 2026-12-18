using System;
using FlyZone.Core;
using UnityEngine;

namespace FlyZone.Drone
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class QuadBody : MonoBehaviour, IDroneTelemetry
    {
        [SerializeField, Tooltip("Flight tunables (mass, thrust, drag, PID). Read every physics step, so Play-mode edits apply immediately.")]
        private DroneConfig config;
        internal DroneConfig Config => config;

        private Rigidbody body;
        private Vector4 commands;
        private Vector4 thrustN;

        public Vector3 Position => body.position;
        public Vector3 Velocity => body.linearVelocity;
        public Quaternion Attitude => body.rotation;
        public float AltitudeAgl => Physics.Raycast(Position, Vector3.down, out var hit,
            Mathf.Infinity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.distance : Mathf.Max(0f, Position.y);

        // TODO(missions): Raise these in the Phase 2 crash/landing detection issue.
#pragma warning disable CS0067
        public event Action Crashed;
        public event Action Landed;
#pragma warning restore CS0067

        private void Awake() => body = GetComponent<Rigidbody>();

        /// <summary>Hold normalized thrust commands in QuadForceModel order until replaced.</summary>
        public void SetMotorCommands(float m0, float m1, float m2, float m3)
        {
            commands = new Vector4(m0, m1, m2, m3);
        }

        private void FixedUpdate()
        {
            if (config == null) return;

            body.mass = config.TotalMass;
            body.inertiaTensorRotation = Quaternion.identity;
            body.inertiaTensor = QuadForceModel.InertiaTensor(config);
            body.linearDamping = config.LinearDrag;
            body.angularDamping = config.AngularDrag;

            for (int i = 0; i < DroneConfigMath.QuadcopterMotorCount; i++)
                thrustN[i] = MotorModel.Step(thrustN[i], commands[i], Time.fixedDeltaTime, config);

            var (force, torque) = QuadForceModel.Evaluate(thrustN, config);
            body.AddRelativeForce(force);
            body.AddRelativeTorque(torque);
        }
    }
}
