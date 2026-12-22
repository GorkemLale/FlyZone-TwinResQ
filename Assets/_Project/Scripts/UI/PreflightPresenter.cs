using System.Collections.Generic;
using FlyZone.Core;
using FlyZone.Core.Text;
using FlyZone.Missions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlyZone.UI.Missions
{
    /// <summary>
    /// The pre-flight check panel in Gameplay: propellers, battery, then arm. It holds the drone's arm switch locked
    /// until the checks are confirmed, and closes once the drone arms. After a reset (R) it comes back at the arm step.
    /// Click the button, or press Enter (gamepad South); on the last step the drone's own arm key works too.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class PreflightPresenter : MonoBehaviour
    {
        // Not Space: it is the drone's arm key, and one press must never confirm a step and arm at once.
        internal static readonly string[] ConfirmBindings = { "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/buttonSouth" };

        [SerializeField, Tooltip("The drone component that implements IDroneArming (its FlightInput).")]
        MonoBehaviour drone;
        [SerializeField, Tooltip("Skips the check when the scripted mock drone flies the mission.")]
        MissionDirector director;

        IDroneArming arming;
        PreflightChecklist checklist;
        InputAction confirmAction;
        Menus.GamePress confirm;
        bool armRefused;

        VisualElement panel, steps, legend;
        Label title, heading, body, hint, clockwise, anticlockwise;
        Button action;
        PreflightDiagram diagram;
        readonly List<Label> stepLabels = new List<Label>();

        public PreflightChecklist Checklist => checklist;

        public void Configure(MonoBehaviour arm, MissionDirector mission)
        {
            drone = arm;
            director = mission;
        }

        void Awake() => Init();

        internal void Init()
        {
            if (checklist != null) return;
            arming = drone as IDroneArming;
            checklist = new PreflightChecklist();
            if (arming == null || (director != null && director.UsingMockDrone)) checklist.Skip();
            else arming.ArmingLocked = true;

            // Subscribed once for the presenter's life, so the check keeps following the drone while hidden.
            checklist.StepChanged += OnStep;
            if (arming != null) arming.ArmedChanged += OnArmed;
            if (director != null && !checklist.Finished) director.Restarted += OnRestarted;

            confirmAction = new InputAction("Pre-flight Confirm", InputActionType.Button);
            foreach (string path in ConfirmBindings) confirmAction.AddBinding(path);
            confirmAction.performed += _ => confirm.Record();
        }

        void OnEnable()
        {
            Init();
            BindUi();
            Loc.Changed += Redraw;
            if (!checklist.Finished) confirmAction.Enable();
            Redraw();
        }

        void OnDisable()
        {
            Loc.Changed -= Redraw;
            confirmAction?.Disable();
        }

        void OnDestroy()
        {
            if (arming != null) arming.ArmedChanged -= OnArmed;
            if (director != null) director.Restarted -= OnRestarted;
            confirmAction?.Dispose();
        }

        /// <summary>The button, Enter or South: confirm the current check, or arm on the last step.</summary>
        public void Advance()
        {
            if (checklist == null || checklist.Finished) return;
            if (checklist.Step == PreflightStep.Arm)
            {
                // Arming raises ArmedChanged, which finishes the checklist.
                armRefused = !arming.TryArm();
                Redraw();
                return;
            }
            checklist.Confirm();
        }

        void OnStep(PreflightStep step)
        {
            if (arming != null) arming.ArmingLocked = !checklist.ArmingAllowed;
            armRefused = false;
            if (checklist.Finished) confirmAction?.Disable();
            Redraw();
        }

        void OnArmed(bool armed)
        {
            if (armed) checklist.Armed();
        }

        // The motors are off again after a reset: without this the drone just sits there, whatever the learner presses.
        internal void OnRestarted()
        {
            if (checklist.AskToArm() && isActiveAndEnabled) confirmAction.Enable();
        }

        void BindUi()
        {
            var document = GetComponent<UIDocument>();
            VisualElement root = document != null ? document.rootVisualElement : null;
            if (root == null) return;
            panel = root.Q("preflight");
            steps = root.Q("preflight-steps");
            legend = root.Q("preflight-legend");
            title = root.Q<Label>("preflight-title");
            heading = root.Q<Label>("preflight-heading");
            body = root.Q<Label>("preflight-body-text");
            hint = root.Q<Label>("preflight-hint");
            clockwise = root.Q<Label>("legend-cw");
            anticlockwise = root.Q<Label>("legend-ccw");
            action = root.Q<Button>("preflight-action");
            if (action != null)
            {
                // Buttons must not take focus: Space would then press them as well as arm the drone.
                action.focusable = false;
                action.clicked -= OnClicked;
                action.clicked += OnClicked;
            }

            VisualElement slot = root.Q("preflight-diagram-slot");
            if (slot != null && diagram == null)
            {
                diagram = new PreflightDiagram();
                slot.Add(diagram);
            }

            stepLabels.Clear();
            steps?.Clear();
            for (var s = PreflightStep.Propellers; s < PreflightStep.Done; s++)
            {
                var label = new Label();
                label.AddToClassList("preflight-step");
                steps?.Add(label);
                stepLabels.Add(label);
            }
        }

        // A click comes from the panel, not from the keys: Esc cannot be the same press, so it need not wait for LateUpdate.
        void OnClicked()
        {
            if (Core.Menus.GameHasInput) Advance();
        }

        void LateUpdate()
        {
            if (confirm.Consume()) Advance();
        }

        void Redraw()
        {
            if (panel == null) return;
            panel.style.display = checklist.Finished ? DisplayStyle.None : DisplayStyle.Flex;
            if (checklist.Finished) return;

            PreflightStep step = checklist.Step;
            DroneLoadout loadout = LoadoutSession.Current;
            title.text = PreflightViewModel.Title;
            for (int i = 0; i < stepLabels.Count; i++)
            {
                var row = (PreflightStep)i;
                PreflightStepState state = PreflightViewModel.StepState(row, step);
                stepLabels[i].text = PreflightViewModel.StepLabel(row, step);
                stepLabels[i].EnableInClassList("is-done", state == PreflightStepState.Done);
                stepLabels[i].EnableInClassList("is-current", state == PreflightStepState.Current);
            }

            heading.text = PreflightViewModel.Heading(step);
            body.text = PreflightViewModel.Body(step, loadout?.BatteryCells, loadout?.BatteryCapacityMah, loadout?.PropsOut ?? false);
            legend.style.display = step == PreflightStep.Propellers ? DisplayStyle.Flex : DisplayStyle.None;
            clockwise.text = PreflightViewModel.Clockwise;
            anticlockwise.text = PreflightViewModel.Anticlockwise;
            hint.text = armRefused ? PreflightViewModel.ArmBlocked : "";
            hint.style.display = armRefused ? DisplayStyle.Flex : DisplayStyle.None;
            action.text = PreflightViewModel.Button(step);
            action.EnableInClassList("is-arm", step == PreflightStep.Arm);
            diagram?.Show(step, loadout?.BatteryCells, loadout?.PropsOut ?? false);
        }
    }
}
