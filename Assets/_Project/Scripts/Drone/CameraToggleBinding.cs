using FlyZone.Drone.Input;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Connects the pilot's CameraToggle action to the scene's camera rig. Lives in the scene
    /// (next to the rig) because the drone prefab cannot reference scene objects.
    /// </summary>
    public sealed class CameraToggleBinding : MonoBehaviour
    {
        [SerializeField, Tooltip("The drone's FlightInput (from the drone prefab instance in this scene).")]
        private FlightInput input;

        [SerializeField, Tooltip("The camera rig whose mode the CameraToggle action switches.")]
        private DroneCameraRig rig;

        public void Bind(FlightInput flightInput, DroneCameraRig cameraRig)
        {
            input = flightInput;
            rig = cameraRig;
        }

        private void OnEnable()
        {
            if (input != null) input.CameraToggle += HandleToggle;
        }

        private void OnDisable()
        {
            if (input != null) input.CameraToggle -= HandleToggle;
        }

        internal void HandleToggle()
        {
            if (rig != null) rig.Toggle();
        }
    }
}
