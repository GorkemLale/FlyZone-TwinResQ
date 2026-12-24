using UnityEngine;

namespace FlyZone.Hangar.Bench
{
    /// <summary>
    /// How a propeller stands while the learner picks which way it turns. The two propellers are mirror images. Before the
    /// pick one waits in the middle between their ways on, its blades flat, so the picture never looks like an answer. A
    /// pick turns it that way until it stands as it goes on, and gives the blades the twist that belongs to it.
    /// Plain C#. Angles in degrees, clockwise seen from above.
    /// </summary>
    public sealed class PropellerSwing
    {
        /// <summary>From the middle to either way on.</summary>
        public const float Seconds = .4f;

        /// <summary>Share of the twist that is left in the middle: with none the blades would have no thickness.</summary>
        public const float Flat = .1f;

        const float LeastTurn = 20; // a smaller one could be missed

        readonly float turn;

        /// <summary>From counter-clockwise (-1) over the middle (0) to clockwise (1).</summary>
        public float Side { get; private set; }

        /// <summary>True when it stands the way that was asked for last.</summary>
        public bool Arrived { get; private set; } = true;

        /// <param name="bladeAngle">Where a blade of the clockwise propeller points when it is on.</param>
        /// <param name="blades">How many blades it has.</param>
        public PropellerSwing(float bladeAngle, int blades) => turn = Turn(bladeAngle, blades);

        /// <summary>
        /// How far each propeller turns from the middle to its way on. The middle has to look the same for both, whose
        /// blades point to opposite angles; with n blades that happens at every 180/n degrees.
        /// </summary>
        public static float Turn(float bladeAngle, int blades)
        {
            float step = 180f / Mathf.Max(1, blades);
            float turn = Mathf.Repeat(bladeAngle, step);
            return turn < LeastTurn ? turn + step : turn;
        }

        /// <summary>Which of the two shows.</summary>
        public bool Clockwise => Side >= 0;

        /// <summary>How far the one that shows is turned away from its way on.</summary>
        public float Yaw => Clockwise ? -turn * (1 - Side) : turn * (1 + Side);

        /// <summary>Share of the blades' twist that shows.</summary>
        public float Twist => Mathf.Max(Flat, Mathf.Abs(Side));

        /// <summary>Turns on by a time step.</summary>
        /// <param name="picked">Clockwise, counter-clockwise, or null for the middle.</param>
        public void Step(bool? picked, float dt)
        {
            float target = picked.HasValue ? picked.Value ? 1 : -1 : 0;
            Side = Mathf.MoveTowards(Side, target, dt / Seconds);
            Arrived = Side == target;
        }
    }
}
