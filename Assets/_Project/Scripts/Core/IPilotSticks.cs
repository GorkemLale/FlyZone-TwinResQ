namespace FlyZone.Core
{
    /// <summary>
    /// What the pilot is commanding right now, for the on-screen stick display in UI, which must not reference the
    /// flight model. Mode 2 layout: throttle and yaw on the left stick, pitch and roll on the right.
    /// </summary>
    public interface IPilotSticks
    {
        /// <summary>The throttle the motors get, 0–1 (the assist's throttle while it flies). 0 when disarmed.</summary>
        float Throttle { get; }

        /// <summary>Roll command, −1 (left) … 1 (right). 0 when disarmed.</summary>
        float Roll { get; }

        /// <summary>Pitch command, −1 (back) … 1 (forward). 0 when disarmed.</summary>
        float Pitch { get; }

        /// <summary>Yaw command, −1 (turn left) … 1 (turn right). 0 when disarmed.</summary>
        float Yaw { get; }

        /// <summary>The throttle that holds this drone in a hover, 0–1, or NaN when it is unknown.</summary>
        float HoverThrottle { get; }

        bool Armed { get; }

        /// <summary>True while the altitude assist flies the throttle.</summary>
        bool AssistFliesThrottle { get; }
    }
}
