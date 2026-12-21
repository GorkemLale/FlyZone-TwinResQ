using System;

namespace FlyZone.Drone
{
    /// <summary>
    /// Pure state machine tracking the active <see cref="CameraMode"/>, emitting change events
    /// and forwarding human-readable transition logs through an optional callback.
    /// </summary>
    public sealed class CameraModeState
    {
        private readonly Action<string> _log;

        /// <summary>
        /// Creates a new camera-mode state container.
        /// </summary>
        /// <param name="initialMode">Starting camera mode.</param>
        /// <param name="log">Optional callback invoked whenever the mode changes.</param>
        public CameraModeState(CameraMode initialMode = CameraMode.Chase, Action<string> log = null)
        {
            CurrentMode = initialMode;
            _log = log;
        }

        /// <summary>Currently selected camera mode.</summary>
        public CameraMode CurrentMode { get; private set; }

        /// <summary>Raised whenever <see cref="CurrentMode"/> transitions to a different mode.</summary>
        public event Action<CameraMode> Changed;

        /// <summary>
        /// Switches between <see cref="CameraMode.Chase"/> and <see cref="CameraMode.Fpv"/>.
        /// </summary>
        /// <returns>The newly active camera mode.</returns>
        public CameraMode Toggle()
        {
            CameraMode next = CurrentMode == CameraMode.Chase ? CameraMode.Fpv : CameraMode.Chase;
            SetMode(next);
            return CurrentMode;
        }

        /// <summary>
        /// Transitions to <paramref name="mode"/> if it differs from <see cref="CurrentMode"/>.
        /// </summary>
        /// <returns><c>true</c> if the mode changed; <c>false</c> if it was already active.</returns>
        public bool SetMode(CameraMode mode)
        {
            if (mode == CurrentMode)
            {
                return false;
            }

            CameraMode previous = CurrentMode;
            CurrentMode = mode;
            _log?.Invoke($"Camera mode changed: {previous} -> {CurrentMode}");
            Changed?.Invoke(CurrentMode);
            return true;
        }
    }
}
