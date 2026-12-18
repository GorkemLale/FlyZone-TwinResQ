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
        [SerializeField] CinemachineCamera benchView;

        public event Action<PartDefinition> ViewChanged;
        public PartDefinition CurrentPart => state?.Stand is int index ? stands[index].Definition : null;
        public bool AtBench => state != null && state.Bench;

        HangarState state;
        StandSelection selection;
        CinemachineBrain brain;

        public void Configure(HangarCameraSettings config, CinemachineCamera overviewCamera,
            PartStand[] parts, CinemachineCamera[] cameras, CinemachineCamera bench = null)
        {
            settings = config;
            overview = overviewCamera;
            stands = parts;
            views = cameras;
            benchView = bench;
        }

        void OnEnable()
        {
            state = new HangarState(stands.Length, settings.ignoreInputWhileBlending, benchView != null);
            brain = GetComponent<CinemachineBrain>();
            brain.DefaultBlend = settings.blend;
            selection = GetComponent<StandSelection>();
            selection.CanSelect = () => state.AcceptsInput(brain.IsBlending);
            selection.StandSelected += OnSelected;
            selection.BenchClicked += OnBenchClicked;
            selection.Select(null);
            ApplyPriorities();
        }

        void OnDisable()
        {
            selection.CanSelect = null;
            selection.StandSelected -= OnSelected;
            selection.BenchClicked -= OnBenchClicked;
        }

        /// <summary>Moves to the stand that shows this slot's part (used by the bench panel's rows).</summary>
        public void ShowPart(string slot)
        {
            int index = Array.FindIndex(stands, stand => stand.Definition.data.slot == slot);
            if (index < 0 || !state.Select(index, brain.IsBlending)) return;
            ApplyPriorities();
            selection.Select(stands[index]);
        }

        void OnBenchClicked()
        {
            if (!state.ShowBench(brain.IsBlending)) return;
            ApplyPriorities();
            selection.Select(null);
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
            else if (keys.bKey.wasPressedThisFrame)
                changed = state.ShowBench(blending);
            else return;

            if (!changed) return;
            ApplyPriorities();
            selection.Select(state.Stand is int index ? stands[index] : null);
        }

        void ApplyPriorities()
        {
            overview.Priority = state.Stand.HasValue || state.Bench ? 0 : 10;
            if (benchView) benchView.Priority = state.Bench ? 10 : 0;
            for (int i = 0; i < views.Length; i++)
                views[i].Priority = state.Stand == i ? 10 : 0;
            ViewChanged?.Invoke(CurrentPart);
        }
    }
}
