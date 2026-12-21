using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>Wind tunables from <see cref="DroneConfig"/>, as one value.</summary>
    public readonly struct WindSettings
    {
        public readonly float Speed;
        public readonly float FromDegrees;
        public readonly float GustSpeed;
        public readonly float GustPeriod;
        public readonly float DirectionWobble;
        public readonly float VerticalTurbulence;

        public WindSettings(float speed, float fromDegrees, float gustSpeed, float gustPeriod, float directionWobble,
            float verticalTurbulence)
        {
            Speed = speed;
            FromDegrees = fromDegrees;
            GustSpeed = gustSpeed;
            GustPeriod = gustPeriod;
            DirectionWobble = directionWobble;
            VerticalTurbulence = verticalTurbulence;
        }

        /// <summary>The same wind with its speed, gusts and turbulence times <paramref name="factor"/> (the player's wind setting).</summary>
        public WindSettings Scaled(float factor)
        {
            float k = float.IsFinite(factor) ? Mathf.Max(0f, factor) : 1f;
            return new WindSettings(Speed * k, FromDegrees, GustSpeed * k, GustPeriod, DirectionWobble, VerticalTurbulence * k);
        }

        /// <summary>True when the settings give still air.</summary>
        public bool Calm => !(Speed > 0f) && !(GustSpeed > 0f) && !(VerticalTurbulence > 0f);
    }

    /// <summary>
    /// Wind velocity over time: a mean wind with smooth gusts, a wobbling direction and small vertical turbulence.
    /// Each gust signal is a sum of three sines at unrelated frequencies, so it never visibly repeats, stays
    /// within ±1 and is the same for the same seed.
    /// </summary>
    public sealed class WindModel
    {
        public const int DefaultSeed = 1;

        // Frequency ratios and weights of the three sines; the weights sum to 1, so a signal stays within ±1.
        private static readonly float[] Ratios = { 1f, 2.37f, 5.13f };
        private static readonly float[] Weights = { 0.55f, 0.3f, 0.15f };
        private const int Channels = 3; // speed, direction, vertical
        private const float VerticalRateFactor = 2.5f; // turbulence changes faster than gusts

        private readonly float[] phases = new float[Channels * 3];

        public WindModel(int seed = DefaultSeed)
        {
            var random = new System.Random(seed);
            for (int i = 0; i < phases.Length; i++) phases[i] = (float)(random.NextDouble() * 2.0 * Mathf.PI);
        }

        /// <summary>Wind velocity (m/s, world axes: the direction the air moves) at time <paramref name="time"/> (s).</summary>
        public Vector3 Sample(float time, WindSettings settings)
        {
            if (settings.Calm || !float.IsFinite(time)) return Vector3.zero;

            float period = Mathf.Max(0.5f, settings.GustPeriod);
            float speed = Mathf.Max(0f, settings.Speed + settings.GustSpeed * Signal(0, time / period));
            float from = (settings.FromDegrees + settings.DirectionWobble * Signal(1, time / period)) * Mathf.Deg2Rad;
            float vertical = settings.VerticalTurbulence * Signal(2, time * VerticalRateFactor / period);

            // Blowing from "from" means moving towards the opposite direction.
            return new Vector3(-Mathf.Sin(from) * speed, vertical, -Mathf.Cos(from) * speed);
        }

        /// <summary>A smooth signal in [-1, 1] for <paramref name="channel"/> at <paramref name="cycles"/> gust periods.</summary>
        internal float Signal(int channel, float cycles)
        {
            float sum = 0f;
            for (int i = 0; i < Ratios.Length; i++)
                sum += Weights[i] * Mathf.Sin(2f * Mathf.PI * Ratios[i] * cycles + phases[channel * 3 + i]);
            return Mathf.Clamp(sum, -1f, 1f);
        }

        /// <summary>
        /// Extra force that turns the body's still-air damping into drag on its airspeed: with linear damping k,
        /// the acceleration becomes k × (wind − velocity), so an idle drone drifts towards the wind speed.
        /// </summary>
        public static Vector3 DragForce(Vector3 wind, float mass, float linearDrag)
        {
            if (!(mass > 0f) || !(linearDrag > 0f)) return Vector3.zero;
            return wind * (mass * linearDrag);
        }
    }

    /// <summary>Pose of a windsock from the wind: it points downwind and lifts from limp to straight as the wind grows.</summary>
    public static class WindsockMath
    {
        /// <summary>How far the sock is filled, in [0, 1], at <paramref name="speed"/> m/s.</summary>
        public static float Extension(float speed, float fullSpeed)
        {
            if (!(fullSpeed > 0f)) return 1f;
            return float.IsFinite(speed) ? Mathf.Clamp01(speed / fullSpeed) : 0f;
        }

        /// <summary>
        /// World rotation of the sock, whose local +Z runs from the mast to its tail. With no horizontal wind it
        /// keeps <paramref name="previousHeading"/> and hangs limp.
        /// </summary>
        public static Quaternion Rotation(Vector3 wind, float fullSpeed, float limpDroopDegrees, float fullDroopDegrees,
            Quaternion previousHeading, out Quaternion heading)
        {
            var horizontal = new Vector3(wind.x, 0f, wind.z);
            heading = horizontal.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(horizontal.normalized, Vector3.up) : previousHeading;
            float droop = Mathf.Lerp(limpDroopDegrees, fullDroopDegrees, Extension(horizontal.magnitude, fullSpeed));
            return heading * Quaternion.Euler(droop, 0f, 0f);
        }

        /// <summary>Droop in degrees below level for a horizontal wind of <paramref name="speed"/> m/s.</summary>
        public static float Droop(float speed, float fullSpeed, float limpDroopDegrees, float fullDroopDegrees) =>
            Mathf.Lerp(limpDroopDegrees, fullDroopDegrees, Extension(speed, fullSpeed));

        /// <summary>
        /// Bend at joint <paramref name="index"/> of a sock made of <paramref name="count"/> bands, so the droop is shared
        /// along it like fabric: the joints bend in the ratio n+1 : n : … : 2, each a little less than the one before,
        /// and the tail ends at the full <paramref name="droopDegrees"/>. Limp, the sock curls down from its ring;
        /// in a full wind it is nearly straight.
        /// </summary>
        public static float JointPitch(float droopDegrees, int index, int count)
        {
            if (count <= 0 || index < 0 || index >= count) return 0f;
            return droopDegrees * (count + 1 - index) / (count * (count + 3) * 0.5f);
        }
    }
}
