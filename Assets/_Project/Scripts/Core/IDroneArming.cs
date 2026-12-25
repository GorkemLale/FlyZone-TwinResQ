using System;

namespace FlyZone.Core
{
    /// <summary>
    /// The drone's arm switch, for code that must not reference the flight model (the pre-flight check in UI).
    /// </summary>
    public interface IDroneArming
    {
        bool Armed { get; }

        /// <summary>While true the drone refuses to arm, for example until the pre-flight check is done.
        /// Disarming always works.</summary>
        bool ArmingLocked { get; set; }

        /// <summary>While true the drone also refuses to arm, separately from <see cref="ArmingLocked"/>: the settings
        /// menu holds it while the game is paused, without disturbing the pre-flight check's lock.</summary>
        bool ArmingPaused { get; set; }

        /// <summary>The mission is won: setting this switches the motors off, and while it is true nothing the pilot presses
        /// starts them again. The next attempt sets it back.</summary>
        bool Grounded { get; set; }

        /// <summary>Arms when unlocked and the throttle is low. True when the drone is armed afterwards.</summary>
        bool TryArm();

        /// <summary>Raised whenever <see cref="Armed"/> changes.</summary>
        event Action<bool> ArmedChanged;
    }
}
