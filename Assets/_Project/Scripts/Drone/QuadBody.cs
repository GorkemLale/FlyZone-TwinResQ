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

        private Rigidbody Body => body != null ? body : body = GetComponent<Rigidbody>();

        public Vector3 Position => Body.position;
        public Vector3 Velocity => Body.linearVelocity;
        public Quaternion Attitude => Body.rotation;

        // Several hits, because the downward ray from the centre also meets the drone's own landing-gear collider.
        private readonly RaycastHit[] groundHits = new RaycastHit[8];

        /// <summary>Height of the drone's centre above the first collider below it that is not part of the drone (m).</summary>
        public float AltitudeAgl
        {
            get
            {
                int count = Physics.RaycastNonAlloc(Position, Vector3.down, groundHits, Mathf.Infinity,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    if (groundHits[i].rigidbody == Body) continue;
                    nearest = Mathf.Min(nearest, groundHits[i].distance);
                }

                return float.IsPositiveInfinity(nearest) ? Mathf.Max(0f, Position.y) : nearest;
            }
        }

        /// <summary>A hard impact, or lying tipped over on the ground. Fires once until <see cref="ResetDetection"/>.</summary>
        public event Action Crashed;

        /// <summary>A gentle touchdown after a flight. Fires once per touchdown.</summary>
        public event Action Landed;

        private readonly CrashDetector detector = new CrashDetector();
        private bool touching;

        /// <summary>True from a crash until the drone is reset.</summary>
        public bool HasCrashed => detector.HasCrashed;

        /// <summary>The drone touched something during the last physics step, or rests on it (it stands or lies on it).</summary>
        public bool OnGround { get; private set; }

        private DroneConfig loadoutCopy;

        private readonly WindModel windModel = new WindModel();

        /// <summary>Wind acting on the drone this physics step (m/s, world axes).</summary>
        public Vector3 Wind { get; private set; }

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

        /// <summary>Clears the crash and landing state (the drone was put back on the pad).</summary>
        public void ResetDetection()
        {
            detector.Reset();
            touching = false;
            OnGround = false;
        }

        /// <summary>A collision began at <paramref name="impactSpeed"/> m/s.</summary>
        internal void ReportImpact(float impactSpeed)
        {
            touching = true;
            if (config != null) Raise(detector.Impact(impactSpeed, config.CrashLimits));
        }

        /// <summary>One detection step from the last physics step's contacts and the current state.</summary>
        internal void StepDetection(bool touchedGround, float altitude, float speed, float tiltDegrees, float dt)
        {
            if (config != null) Raise(detector.Step(touchedGround, altitude, speed, tiltDegrees, dt, config.CrashLimits));
        }

        /// <summary>Unity reports no contacts for a body at rest once it sleeps. It has not moved, so it still touches what it touched.</summary>
        internal static bool StillTouching(bool reported, bool asleep, bool before) => reported || (asleep && before);

        private void Raise(CrashEvent e)
        {
            if (e == CrashEvent.Crashed) Crashed?.Invoke();
            else if (e == CrashEvent.Landed) Landed?.Invoke();
        }

        private void OnCollisionEnter(Collision collision) => ReportImpact(collision.relativeVelocity.magnitude);

        private void OnCollisionStay(Collision collision) => touching = true;

        private void FixedUpdate()
        {
            if (config == null) return;

            // Contacts from the last simulation step arrive after FixedUpdate, so they are read here and cleared.
            touching = StillTouching(touching, body.IsSleeping(), OnGround);
            StepDetection(touching, AltitudeAgl, body.linearVelocity.magnitude, Vector3.Angle(transform.up, Vector3.up),
                Time.fixedDeltaTime);
            OnGround = touching;
            touching = false;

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

            Wind = windModel.Sample(Time.fixedTime, config.Wind.Scaled(GameSettings.WindScale(GameSettings.Wind)));
            // With its motors off a drone stands where it stands. Pushed in every step, it would creep and turn on its legs even
            // in the lightest wind: by some degrees while a learner reads the pre-flight check.
            if (!OnGround || commands != Vector4.zero)
                body.AddForce(WindModel.DragForce(Wind, config.TotalMass, config.LinearDrag));
        }
    }
}
