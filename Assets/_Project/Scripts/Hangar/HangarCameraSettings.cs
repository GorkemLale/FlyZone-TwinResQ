using Unity.Cinemachine;
using UnityEngine;

namespace FlyZone.Hangar.Cameras
{
    public sealed class HangarCameraSettings : ScriptableObject
    {
        public CinemachineBlendDefinition blend =
            new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, .8f);
        public bool ignoreInputWhileBlending;

        [Header("Bench close-up")]
        [Tooltip("Room around the part in the close-up (1 = touching the frame edge).")]
        public float focusPadding = 2.2f;
        [Tooltip("Smallest orthographic size of the close-up (m), so tiny parts keep some context.")]
        public float focusMinSize = .09f;
    }
}
