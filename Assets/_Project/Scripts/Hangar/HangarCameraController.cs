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
        /// <summary>A part was clicked on its shelf.</summary>
        public event Action<ShelfPart> PartPicked;
        /// <summary>Another part is looked at on the shelf, whether by the pointer or from a panel; null for none.</summary>
        public event Action<ShelfPart> HeldChanged;
        public ShelfPart HeldPart => selection ? selection.Held : null;
        /// <summary>The part that was chosen and is about to fly to the bench (held up until then), or null.</summary>
        public ShelfPart ChosenPart => chosen;
        /// <summary>While true, clicks in the scene do nothing (a part is being mounted or is flying to the bench).</summary>
        public Func<bool> Busy { get; set; }
        /// <summary>True where a panel covers the scene, for a screen position.</summary>
        public Func<Vector2, bool> Covered { get; set; }
        /// <summary>Back was pressed in the view from afar: there is nothing further back than the start screen.</summary>
        public event Action LeftGarage;
        public bool AtBench => state != null && state.Bench;

        HangarState state;
        StandSelection selection;
        CinemachineBrain brain;
        ShelfPart chosen;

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
            selection.CanSelect = () => state.AcceptsInput(brain.IsBlending) && (Busy == null || !Busy());
            selection.Covered = at => !Core.Menus.GameHasInput || Covered != null && Covered(at);
            selection.PartPicked += OnPartPicked;
            selection.HeldChanged += OnHeldChanged;
            selection.StandSelected += OnSelected;
            selection.BenchClicked += OnBenchClicked;
            selection.Select(null);
            if (benchView && benchView.TryGetComponent(out BenchOrbitCamera orbit)) orbit.Attach(this, brain);
            ApplyPriorities();
        }

        void OnDisable()
        {
            selection.CanSelect = null;
            selection.Covered = null;
            selection.PartPicked -= OnPartPicked;
            selection.HeldChanged -= OnHeldChanged;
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

        void OnPartPicked(ShelfPart part) => PartPicked?.Invoke(part);
        void OnHeldChanged(ShelfPart part) => HeldChanged?.Invoke(part);

        /// <summary>Brings a part of the shelf the learner stands at close to the eye (the info card's choices); null lets go.</summary>
        public void LookAt(string id)
        {
            // A chosen part stays in front of the eye until it flies: hovering the other rows does not put it back.
            if (Busy != null && Busy() || chosen) return;
            selection.Ask(OnShelf(id));
        }

        /// <summary>Holds a part up until it is let go, whatever the pointer does (a part that is about to be carried).</summary>
        internal void Present(ShelfPart part)
        {
            chosen = part;
            selection.Ask(part);
            HeldChanged?.Invoke(selection.Held); // the card marks the chosen row, also when it was held already
        }

        /// <summary>
        /// Takes a part of the shelf the learner stands at, as a click on it does. False when it is not there to be taken:
        /// it is on the drone already, or the hands are full.
        /// </summary>
        public bool Pick(string id)
        {
            var part = OnShelf(id);
            if (!part || part.Taken || PartPicked == null || Busy != null && Busy()) return false;
            PartPicked(part);
            return true;
        }

        ShelfPart OnShelf(string id) => id != null && state?.Stand is int index ? Array.Find(stands[index].Parts, p => p.Id == id) : null;

        /// <summary>Back to the bench (B, a click on it, or a part that is carried there).</summary>
        public void ShowBench() => OnBenchClicked();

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
            if (keys == null || !Core.Menus.GameHasInput) return;
            if (keys.escapeKey.wasPressedThisFrame) Navigate(Key.Escape);
            else if (keys.backspaceKey.wasPressedThisFrame) Navigate(Key.Backspace);
            else if (keys.leftArrowKey.wasPressedThisFrame) Navigate(Key.LeftArrow);
            else if (keys.rightArrowKey.wasPressedThisFrame) Navigate(Key.RightArrow);
            else if (keys.bKey.wasPressedThisFrame) Navigate(Key.B);
        }

        internal void Navigate(Key key)
        {
            bool blending = brain.IsBlending;
            if (key == Key.Escape && state.Overview)
            {
                if (state.AcceptsInput(blending)) LeftGarage?.Invoke();
                return;
            }
            bool changed = key switch
            {
                Key.Escape or Key.Backspace => state.Back(blending),
                Key.LeftArrow => state.Previous(blending),
                Key.RightArrow => state.Next(blending),
                Key.B => state.ShowBench(blending),
                _ => false,
            };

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
