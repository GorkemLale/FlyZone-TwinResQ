namespace FlyZone.Drone.Input
{
    /// <summary>
    /// Tracks armed state and enforces the throttle-low arming guard.
    /// Arming is allowed only when throttle is strictly below the configured threshold and the guard is not
    /// <see cref="Locked"/>; disarming is always permitted regardless of throttle.
    /// </summary>
    public sealed class ArmGuard
    {
        /// <summary>Whether the aircraft is currently armed.</summary>
        public bool IsArmed { get; private set; }

        /// <summary>While true, arming is refused (the pre-flight check is not finished). Disarming still works.</summary>
        public bool Locked { get; set; }

        /// <summary>
        /// Returns true when both values are finite and <paramref name="throttle"/> is
        /// strictly below <paramref name="threshold"/>.
        /// </summary>
        public static bool CanArm(float throttle, float threshold)
        {
            return float.IsFinite(throttle)
                && float.IsFinite(threshold)
                && throttle < threshold;
        }

        /// <summary>
        /// Attempts to arm at the given <paramref name="throttle"/>.
        /// Returns true if already armed or arming succeeded; false if blocked by the throttle or the lock.
        /// </summary>
        public bool TryArm(float throttle, float threshold)
        {
            if (IsArmed)
            {
                return true;
            }

            if (Locked || !CanArm(throttle, threshold))
            {
                return false;
            }

            IsArmed = true;
            return true;
        }

        /// <summary>
        /// Disarms regardless of throttle. Returns true if the state changed from armed to disarmed.
        /// </summary>
        public bool Disarm()
        {
            if (!IsArmed)
            {
                return false;
            }

            IsArmed = false;
            return true;
        }

        /// <summary>
        /// Toggles the armed state. Disarming always succeeds; arming requires throttle below
        /// <paramref name="threshold"/> and an unlocked guard. Returns true if <see cref="IsArmed"/> changed.
        /// </summary>
        public bool TryToggle(float throttle, float threshold)
        {
            if (IsArmed)
            {
                IsArmed = false;
                return true;
            }

            return TryArm(throttle, threshold);
        }

        /// <summary>
        /// Resets the guard to the disarmed state.
        /// </summary>
        public void Reset()
        {
            IsArmed = false;
        }
    }
}
