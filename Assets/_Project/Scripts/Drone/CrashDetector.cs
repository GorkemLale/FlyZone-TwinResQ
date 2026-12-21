namespace FlyZone.Drone
{
    /// <summary>Limits for <see cref="CrashDetector"/>, read from <see cref="DroneConfig"/>.</summary>
    public readonly struct CrashLimits
    {
        /// <summary>A collision at this relative speed or faster is a crash (m/s).</summary>
        public readonly float ImpactSpeed;
        /// <summary>Lying on the ground tilted this far or more counts as tipped over (deg).</summary>
        public readonly float TipAngle;
        /// <summary>How long the drone may lie tipped over before it counts as a crash (s).</summary>
        public readonly float TipSeconds;
        /// <summary>Height above ground (from the drone's centre) that counts as airborne (m).</summary>
        public readonly float AirborneHeight;
        /// <summary>Touching the ground slower than this counts as settled (m/s).</summary>
        public readonly float LandedSpeed;
        /// <summary>How long the drone must stay settled for a landing (s).</summary>
        public readonly float LandedSeconds;

        public CrashLimits(float impactSpeed, float tipAngle, float tipSeconds, float airborneHeight, float landedSpeed, float landedSeconds)
        {
            ImpactSpeed = impactSpeed;
            TipAngle = tipAngle;
            TipSeconds = tipSeconds;
            AirborneHeight = airborneHeight;
            LandedSpeed = landedSpeed;
            LandedSeconds = landedSeconds;
        }
    }

    public enum CrashEvent
    {
        None,
        Crashed,
        Landed,
    }

    /// <summary>
    /// Decides when the drone crashed or landed. Plain C#: <see cref="QuadBody"/> reports collisions and steps it every
    /// physics step. Crashed: a hard impact, or lying tipped over on the ground. Landed: once per touchdown, after
    /// being airborne, slow and upright on the ground for a moment. After a crash nothing more fires until <see cref="Reset"/>.
    /// </summary>
    public sealed class CrashDetector
    {
        float tippedFor;
        float settledFor;

        public bool HasCrashed { get; private set; }
        public bool Airborne { get; private set; }

        /// <summary>Back to "on the pad, not crashed" (the drone's reset).</summary>
        public void Reset()
        {
            HasCrashed = false;
            Airborne = false;
            tippedFor = 0f;
            settledFor = 0f;
        }

        /// <summary>A collision began at <paramref name="impactSpeed"/> (m/s). Returns Crashed when it is hard enough.</summary>
        public CrashEvent Impact(float impactSpeed, in CrashLimits limits)
        {
            if (HasCrashed || !(impactSpeed >= limits.ImpactSpeed)) return CrashEvent.None;
            return Crash();
        }

        /// <param name="touching">The drone touched a collider during the last physics step.</param>
        /// <param name="altitude">Height of the drone's centre above the ground (m).</param>
        /// <param name="speed">Speed (m/s).</param>
        /// <param name="tiltDegrees">Angle between the drone's up axis and world up (deg).</param>
        public CrashEvent Step(bool touching, float altitude, float speed, float tiltDegrees, float dt, in CrashLimits limits)
        {
            if (HasCrashed || !(dt > 0f)) return CrashEvent.None;

            bool tipped = touching && tiltDegrees >= limits.TipAngle;
            tippedFor = tipped ? tippedFor + dt : 0f;
            if (tipped && tippedFor >= limits.TipSeconds) return Crash();

            if (!touching && altitude >= limits.AirborneHeight)
            {
                Airborne = true;
                settledFor = 0f;
                return CrashEvent.None;
            }

            bool settled = Airborne && touching && !tipped && speed <= limits.LandedSpeed;
            settledFor = settled ? settledFor + dt : 0f;
            if (!settled || settledFor < limits.LandedSeconds) return CrashEvent.None;

            Airborne = false;
            settledFor = 0f;
            return CrashEvent.Landed;
        }

        CrashEvent Crash()
        {
            HasCrashed = true;
            Airborne = false;
            tippedFor = 0f;
            settledFor = 0f;
            return CrashEvent.Crashed;
        }
    }
}
