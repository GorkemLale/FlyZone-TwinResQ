using FlyZone.Drone.Input;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Glue between the pilot's input and the flight controller. Runs before
    /// <see cref="FlightController"/> each physics step and handles Reset (back to spawn, disarmed).
    /// </summary>
    [RequireComponent(typeof(FlightInput), typeof(FlightController), typeof(Rigidbody))]
    [DefaultExecutionOrder(-2)]
    public sealed class DronePilot : MonoBehaviour
    {
        private FlightInput input;
        private FlightController controller;
        private Rigidbody body;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;

        /// <summary>When false, input is ignored and the controller's setpoints are left to another driver (tests, demos).</summary>
        public bool PilotEnabled { get; set; } = true;

        private void Awake() => Init();

        internal void Init()
        {
            input = GetComponent<FlightInput>();
            controller = GetComponent<FlightController>();
            body = GetComponent<Rigidbody>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        private void OnEnable()
        {
            if (input != null) input.Reset += ResetToSpawn;
        }

        private void OnDisable()
        {
            if (input != null) input.Reset -= ResetToSpawn;
        }

        private void FixedUpdate()
        {
            if (!PilotEnabled) return;

            PilotCommand command = PilotMapping.Map(input.Throttle, input.Roll, input.Pitch, input.Yaw, input.Armed);
            controller.Throttle = command.Throttle;
            controller.Roll = command.Roll;
            controller.Pitch = command.Pitch;
            controller.Yaw = command.Yaw;
            controller.Armed = command.Armed;
        }

        /// <summary>Disarm and put the drone back where it started, at rest.</summary>
        public void ResetToSpawn()
        {
            if (input != null) input.Disarm();
            controller.Armed = false;
            body.position = spawnPosition;
            body.rotation = spawnRotation;
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }
    }
}
