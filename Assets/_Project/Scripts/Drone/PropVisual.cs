using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// How one propeller is drawn (#152). It has a speed of its own that follows the motor the way a heavy thing does:
    /// faster with more thrust (thrust grows with the square of the speed), never below the idle speed while the drone is
    /// armed, and running out slowly once it is not. Real propellers turn far faster than a screen can show, so at speed
    /// the blades give way to a blurred disc; the two fade into each other and neither ever stands still in flight.
    /// Looks only: the thrust comes from <see cref="QuadBody"/>. Plain C#, unit-tested.
    /// </summary>
    public sealed class PropVisual
    {
        /// <summary>Speed of an armed motor without thrust, as a share of full speed. Flight controllers never stop a motor in the air.</summary>
        public const float IdleSpeed = 0.3f;

        /// <summary>The disc fades in between these two speeds; the blades are gone at the upper one. Both lie below idle.</summary>
        public const float DiscFrom = 0.1f, DiscFull = 0.22f;

        /// <summary>Blade speed shown where the disc takes over, and disc speed at full thrust (turns per second).</summary>
        public const float MaxBladeTurnsPerSecond = 6f, MaxDiscTurnsPerSecond = 9f;

        /// <summary>Most that is turned in one frame (degrees): a half turn of a two-bladed propeller would look like none.</summary>
        public const float MaxStepDegrees = 70f;

        /// <summary>Seconds to follow a motor that speeds up, one that slows down, and one that was switched off.</summary>
        public const float SpinUpSeconds = 0.08f, SlowDownSeconds = 0.2f, RunOutSeconds = 0.55f;

        private readonly float _sign;

        /// <param name="propsOut">The propellers went on "props out" (#193): every motor turns the other way.</param>
        public PropVisual(int motorIndex, bool propsOut = false)
        {
            _sign = SpinSign(motorIndex, propsOut);
        }

        /// <summary>Share of full speed, 0 to 1.</summary>
        public float Speed { get; private set; }

        /// <summary>How much of the disc shows, 0 to 1.</summary>
        public float Disc => Mathf.Clamp01((Speed - DiscFrom) / (DiscFull - DiscFrom));

        public bool ShowBlades => Disc < 1f;

        /// <summary>
        /// PX4 quad-X order (0 FR, 1 RL, 2 FL, 3 RR): 0 and 1 turn counter-clockwise seen from above, 2 and 3 clockwise.
        /// Returns +1 for clockwise seen from above (positive Unity yaw), -1 for counter-clockwise.
        /// </summary>
        public static float SpinSign(int motorIndex, bool propsOut = false)
        {
            float sign = motorIndex == 0 || motorIndex == 1 ? -1f : 1f;
            return propsOut ? -sign : sign;
        }

        /// <summary>Moves on by a frame. Returns how far the propeller turned, in degrees of yaw.</summary>
        public float Step(float dt, float output, bool armed)
        {
            float thrust = float.IsFinite(output) ? Mathf.Clamp01(output) : 0f;
            float target = armed ? Mathf.Max(IdleSpeed, Mathf.Sqrt(thrust)) : 0f;
            float seconds = !armed ? RunOutSeconds : target > Speed ? SpinUpSeconds : SlowDownSeconds;
            Speed = Mathf.Lerp(target, Speed, Mathf.Exp(-Mathf.Max(0f, dt) / seconds));
            if (!armed && Speed < 0.004f)
            {
                Speed = 0f;
            }

            float turns = Speed < DiscFull
                ? MaxBladeTurnsPerSecond * Speed / DiscFull
                : Mathf.Lerp(MaxBladeTurnsPerSecond, MaxDiscTurnsPerSecond, (Speed - DiscFull) / (1f - DiscFull));
            return _sign * Mathf.Min(turns * 360f * Mathf.Max(0f, dt), MaxStepDegrees);
        }
    }
}
