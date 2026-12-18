using Unity.Cinemachine;
using UnityEngine;

namespace FlyZone.Hangar.Cameras
{
    public sealed class HangarCameraSettings : ScriptableObject
    {
        public CinemachineBlendDefinition blend =
            new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, .8f);
        public bool ignoreInputWhileBlending;
    }
}
