namespace FlyZone.Drone
{
    /// <summary>Setpoints handed to <see cref="FlightController"/> for one physics step.</summary>
    public readonly struct PilotCommand
    {
        public readonly float Throttle;
        public readonly float Roll;
        public readonly float Pitch;
        public readonly float Yaw;
        public readonly bool Armed;

        public PilotCommand(float throttle, float roll, float pitch, float yaw, bool armed)
        {
            Throttle = throttle;
            Roll = roll;
            Pitch = pitch;
            Yaw = yaw;
            Armed = armed;
        }
    }

    /// <summary>
    /// Maps shaped pilot sticks (FlightInput) to controller setpoints (FlightController).
    /// The controller follows Unity body rotations, where a positive roll about +Z lifts the
    /// right side and banks left; pilots expect stick right to bank right, so roll is inverted.
    /// Pitch (stick forward = nose down about +X) and yaw (stick right = turn right about +Y)
    /// already agree with the controller.
    /// </summary>
    public static class PilotMapping
    {
        public static PilotCommand Map(float throttle, float roll, float pitch, float yaw, bool armed)
        {
            return armed
                ? new PilotCommand(throttle, -roll, pitch, yaw, true)
                : new PilotCommand(0f, 0f, 0f, 0f, false);
        }
    }
}
