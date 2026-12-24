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

        /// <summary>The throttle the motors get, 0–1: the pilot's, or the hover assist's. 0 when disarmed.</summary>
        float MotorThrottle { get; }

        /// <summary>The throttle must be below this to arm, 0–1.</summary>
        float ArmThrottleThreshold { get; }

        /// <summary>Roll stick, −1 (left) … 1 (right), armed or not.</summary>
        float Roll { get; }

        /// <summary>Pitch stick, −1 (back) … 1 (forward), armed or not.</summary>
        float Pitch { get; }

        /// <summary>Yaw stick, −1 (turn left) … 1 (turn right), armed or not.</summary>
        float Yaw { get; }

        /// <summary>With the hover assist on: what the pilot asks of the height, 1 climb, 0 stay, −1 descend. W and S start
        /// gently and go back to 0 when they are let go; a stick shows where it is.</summary>
        float Climb { get; }

        /// <summary>The throttle that holds this drone in a hover, 0–1, or NaN when it is unknown.</summary>
        float HoverThrottle { get; }

        bool Armed { get; }

        /// <summary>The hover assist sets the throttle, and W/S or the stick only climb and descend. Armed or not; false in
        /// acro mode, which pauses the assist.</summary>
        bool HoverAssistOn { get; }

        /// <summary>Acro mode (M): the drone does not level itself.</summary>
        bool Acro { get; }
    }
}
