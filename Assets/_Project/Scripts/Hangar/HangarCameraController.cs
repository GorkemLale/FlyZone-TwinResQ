using System;
using FlyZone.Hangar.Parts;
using FlyZone.Hangar.Stands;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.Hangar.Cameras
{
    [RequireComponent(typeof(StandSelection), typeof(CinemachineBrain))]
    public sealed class HangarCameraController : MonoBehaviour
    {
        [SerializeField] HangarCameraSettings settings;
        [SerializeField] CinemachineCamera overview;
        [SerializeField] PartStand[] stands;
        [SerializeField] CinemachineCamera[] views;

        public event Action<PartDefinition> ViewChanged;
        public PartDefinition CurrentPart => state?.Stand is int index ? stands[index].Definition : null;

        HangarState state;
        StandSelection selection;
        CinemachineBrain brain;

        public void Configure(HangarCameraSettings config, CinemachineCamera overviewCamera,
            PartStand[] parts, CinemachineCamera[] cameras)
        {
            settings = config;
            overview = overviewCamera;
            stands = parts;
            views = cameras;
        }

        void OnEnable()
        {
            state = new HangarState(stands.Length, settings.ignoreInputWhileBlending);
            brain = GetComponent<CinemachineBrain>();
            brain.DefaultBlend = settings.blend;
            selection = GetComponent<StandSelection>();
            selection.CanSelect = () => state.AcceptsInput(brain.IsBlending);
            selection.StandSelected += OnSelected;
            selection.Select(null);
            ApplyPriorities();
        }

        void OnDisable()
        {
            selection.CanSelect = null;
            selection.StandSelected -= OnSelected;
        }

        void OnSelected(PartDefinition part)
        {
            int index = Array.FindIndex(stands, stand => stand.Definition == part);
            if (index >= 0 && state.Select(index, brain.IsBlending)) ApplyPriorities();
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            bool blending = brain.IsBlending;
            bool changed;
            if (keys.escapeKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame)
                changed = state.Back(blending);
            else if (keys.leftArrowKey.wasPressedThisFrame)
                changed = state.Previous(blending);
            else if (keys.rightArrowKey.wasPressedThisFrame)
                changed = state.Next(blending);
            else return;

            if (!changed) return;
            ApplyPriorities();
            selection.Select(state.Stand is int index ? stands[index] : null);
        }

        void ApplyPriorities()
        {
            overview.Priority = state.Stand.HasValue ? 0 : 10;
            for (int i = 0; i < views.Length; i++)
                views[i].Priority = state.Stand == i ? 10 : 0;
            ViewChanged?.Invoke(CurrentPart);
        }
    }
}
