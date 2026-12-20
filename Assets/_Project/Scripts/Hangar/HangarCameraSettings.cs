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
        [Tooltip("Smallest half height of the close-up at the part (m), so tiny parts keep some context.")]
        public float focusMinSize = .09f;
        [Tooltip("Largest half height of the close-up at the part (m): the whole drone.")]
        public float focusMaxSize = .35f;

        [Header("Carrying a part from the shelf to the bench")]
        public float carrySeconds = .75f;
        [Tooltip("A part chosen in the info card is held up this long before it is carried.")]
        public float showSeconds = .35f;
    }
}
