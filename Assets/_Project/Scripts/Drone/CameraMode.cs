namespace FlyZone.Drone
{
    /// <summary>
    /// Active camera perspective for flying the drone.
    /// </summary>
    public enum CameraMode
    {
        /// <summary>Third-person smoothed follow camera behind and above the drone.</summary>
        Chase = 0,

        /// <summary>First-person camera mounted on the drone frame with configurable uptilt.</summary>
        Fpv = 1
    }
}
