namespace FlyZone.Core
{
    /// <summary>
    /// What the pilot is commanding right now, for the on-screen stick display in UI, which must not reference the
    /// flight model. Mode 2 layout: throttle and yaw on the left stick, pitch and roll on the right.
    /// </summary>
    public interface IPilotSticks
    {
        /// <summary>Where the pilot's throttle is, 0–1: the stick, or W/S. Armed or not, so a stick left up shows.</summary>
        float Throttle { get; }

        /// <summary>The throttle the motors get, 0–1: the stick's, or the assist's while it flies. 0 when disarmed.</summary>
        float MotorThrottle { get; }

        /// <summary>The throttle must be below this to arm, 0–1.</summary>
        float ArmThrottleThreshold { get; }

        /// <summary>Roll stick, −1 (left) … 1 (right), armed or not.</summary>
        float Roll { get; }

        /// <summary>Pitch stick, −1 (back) … 1 (forward), armed or not.</summary>
        float Pitch { get; }

        /// <summary>Yaw stick, −1 (turn left) … 1 (turn right), armed or not.</summary>
        float Yaw { get; }

        /// <summary>The throttle that holds this drone in a hover, 0–1, or NaN when it is unknown.</summary>
        float HoverThrottle { get; }

        bool Armed { get; }

        /// <summary>True while the altitude assist flies the throttle.</summary>
        bool AssistFliesThrottle { get; }
    }
}
