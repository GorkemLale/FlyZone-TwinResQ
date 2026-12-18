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

        private DroneConfig loadoutCopy;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            // The Hangar's build, if any, flies as a runtime copy of the config (the asset is never changed).
            var applied = LoadoutApplier.Apply(config, LoadoutSession.Current);
            if (applied != config)
            {
                loadoutCopy = applied;
                config = applied;
            }
            // The force model treats the frame centre as the centre of mass; pin it so the collider shape
            // (rotor plane plus landing gear) never shifts it.
            body.centerOfMass = Vector3.zero;
        }

        private void OnDestroy()
        {
            if (loadoutCopy != null) Destroy(loadoutCopy);
        }

        /// <summary>Current thrust of motor <paramref name="index"/> as a fraction of its maximum, in [0, 1].</summary>
        public float MotorOutput(int index)
        {
            if (config == null || index < 0 || index >= DroneConfigMath.QuadcopterMotorCount || config.MotorMaxThrust <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01(thrustN[index] / config.MotorMaxThrust);
        }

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
