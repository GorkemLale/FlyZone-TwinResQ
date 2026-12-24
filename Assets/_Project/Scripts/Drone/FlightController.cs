using UnityEngine;

namespace FlyZone.Drone
{
    [RequireComponent(typeof(QuadBody), typeof(Rigidbody))]
    [DefaultExecutionOrder(-1)] // Publish commands before QuadBody integrates motor lag.
    public sealed class FlightController : MonoBehaviour
    {
        private readonly AngleModeController controller = new AngleModeController();
        private QuadBody quad;
        private Rigidbody body;

        public float Throttle { get; set; }
        public float Roll { get; set; }
        public float Pitch { get; set; }
        public float Yaw { get; set; }
        public bool Armed { get; set; }
        public FlightMode Mode { get; set; }

        /// <summary>The drone stands on the ground: all four motors turn alike at <see cref="Throttle"/>, and the control loops
        /// rest instead of winding up against a ground that does not give way.</summary>
        public bool Idle { get; set; }

        private void Awake()
        {
            quad = GetComponent<QuadBody>();
            body = GetComponent<Rigidbody>();
        }

        private void FixedUpdate()
        {
            if (!Armed || quad.Config == null)
            {
                StopMotors();
                return;
            }

            if (Idle)
            {
                controller.Reset();
                quad.SetMotorCommands(Throttle, Throttle, Throttle, Throttle);
                return;
            }

            Quaternion attitude = body.rotation;
            Vector3 rate = Quaternion.Inverse(attitude) * body.angularVelocity;
            Vector4 motors = controller.Step(Throttle, Roll, Pitch, Yaw, attitude, rate,
                Time.fixedDeltaTime, quad.Config, Mode);
            quad.SetMotorCommands(motors.x, motors.y, motors.z, motors.w);
        }

        private void OnDisable()
        {
            Armed = false;
            StopMotors();
        }

        private void StopMotors()
        {
            controller.Reset();
            if (quad != null) quad.SetMotorCommands(0f, 0f, 0f, 0f);
        }
    }
}
