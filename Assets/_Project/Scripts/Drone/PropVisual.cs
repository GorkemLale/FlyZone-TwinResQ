using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// How a propeller is drawn for a given motor output. Real props turn far faster than a frame rate can show,
    /// so slow props show their blades turning and fast ones show a translucent blur disc. Plain C#, unit-tested.
    /// </summary>
    public static class PropVisual
    {
        /// <summary>Output fraction above which the blur disc replaces the blades.</summary>
        public const float DiscThreshold = 0.2f;

        /// <summary>Blade speed shown at the disc threshold (turns per second). Kept low so blades do not alias.</summary>
        public const float MaxBladeTurnsPerSecond = 5f;

        /// <summary>Disc speed at full output (turns per second), enough to make any disc texture swirl.</summary>
        public const float MaxDiscTurnsPerSecond = 12f;

        /// <summary>Output shown while armed at idle, like PX4's idle spin.</summary>
        public const float ArmedIdleOutput = 0.08f;

        /// <summary>
        /// PX4 quad-X order (0 FR, 1 RL, 2 FL, 3 RR): 0 and 1 turn counter-clockwise seen from above, 2 and 3 clockwise.
        /// Returns +1 for clockwise seen from above (positive Unity yaw), -1 for counter-clockwise.
        /// </summary>
        public static float SpinSign(int motorIndex)
        {
            return motorIndex == 0 || motorIndex == 1 ? -1f : 1f;
        }

        /// <summary>Degrees per second to rotate the prop and whether to show the disc instead of the blades.</summary>
        public static (float DegreesPerSecond, bool ShowDisc) Evaluate(float output, bool armed, int motorIndex)
        {
            float o = float.IsFinite(output) ? Mathf.Clamp01(output) : 0f;
            if (armed)
            {
                o = Mathf.Max(o, ArmedIdleOutput);
            }

            if (o <= 0f)
            {
                return (0f, false);
            }

            bool disc = o >= DiscThreshold;
            float turns = disc
                ? Mathf.Lerp(MaxBladeTurnsPerSecond, MaxDiscTurnsPerSecond, (o - DiscThreshold) / (1f - DiscThreshold))
                : MaxBladeTurnsPerSecond * (o / DiscThreshold);
            return (SpinSign(motorIndex) * turns * 360f, disc);
        }
    }
}
