using System.Collections.Generic;
using FlyZone.Core.Text;
using FlyZone.Missions;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI.Missions
{
    /// <summary>Mission HUD: the objective list and clock (top right) and a result card when the mission ends.</summary>
    [RequireComponent(typeof(UIDocument)), DefaultExecutionOrder(1000)] // the pointer follows the camera, which moves in LateUpdate
    public sealed class MissionHudPresenter : MonoBehaviour
    {
        [SerializeField] MissionDirector director;

        VisualElement hud, help, result, objectives, pointer, pointerPin;
        Label pointerText, pointerDistance, title, timer, status, resultTitle, resultScore, resultPoints, resultDetail, resultHint;
        readonly List<Label> rows = new List<Label>();
        MissionDefinition shown;

        public void Configure(MissionDirector mission) => director = mission;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            hud = root.Q("mission-hud");
            help = null; // another document on the same panel
            result = root.Q("mission-result");
            objectives = root.Q("objectives");
            pointer = root.Q("pointer");
            pointerPin = root.Q("pointer-pin");
            pointerText = root.Q<Label>("pointer-text");
            pointerDistance = root.Q<Label>("pointer-distance");
            title = root.Q<Label>("title");
            timer = root.Q<Label>("timer");
            status = root.Q<Label>("status");
            resultTitle = root.Q<Label>("result-title");
            resultScore = root.Q<Label>("result-score");
            resultPoints = root.Q<Label>("result-points");
            resultDetail = root.Q<Label>("result-detail");
            resultHint = root.Q<Label>("result-hint");
            shown = null;
            Loc.Changed += Redraw;
        }

        void OnDisable() => Loc.Changed -= Redraw;

        // A language switch rebuilds the title; the rest is redrawn every frame.
        void Redraw() => shown = null;

        void Update()
        {
            MissionRunner runner = director != null ? director.Runner : null;
            hud.style.display = runner == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (runner == null)
            {
                result.style.display = DisplayStyle.None;
                return;
            }

            if (shown != runner.Definition) BuildRows(runner.Definition);

            ObjectiveDefinition[] steps = runner.Definition.Objectives;
            for (int i = 0; i < rows.Count; i++)
            {
                ObjectiveRowState state = MissionHudViewModel.RowState(i, runner.CurrentIndex, runner.State);
                rows[i].text = MissionHudViewModel.RowText(steps[i], state, runner.PeopleFound);
                rows[i].EnableInClassList("is-done", state == ObjectiveRowState.Done);
                rows[i].EnableInClassList("is-current", state == ObjectiveRowState.Current);
            }

            timer.text = MissionHudViewModel.Timer(runner.ElapsedSeconds, runner.Definition.TimeLimitSeconds);
            timer.EnableInClassList("is-low", runner.State == MissionState.Running && runner.RemainingSeconds < 30f);
            bool past = director.PastNextGate;
            status.text = MissionHudViewModel.Status(runner, past);
            status.EnableInClassList("is-wrong", past || runner.WrongGate.HasValue);

            result.style.display = runner.Finished ? DisplayStyle.Flex : DisplayStyle.None;
            if (!runner.Finished) return;
            result.EnableInClassList("is-failed", runner.State == MissionState.Failed);
            resultTitle.text = MissionHudViewModel.ResultTitle(runner.State, runner.FailReason);
            resultScore.text = MissionHudViewModel.ResultScore(runner.Result);
            resultPoints.text = MissionHudViewModel.ResultPoints(runner.Result, runner.Definition.Weights);
            resultPoints.style.display = resultPoints.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            resultDetail.text = MissionHudViewModel.ResultDetail(runner);
        }

        // The pointer over the next gate or the pad; it shows the way there while the place is out of view.
        void LateUpdate()
        {
            Camera eye = director != null && director.Target.HasValue ? Camera.main : null;
            pointer.style.display = eye == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (eye == null) return;
            var step = director.Runner.Current.Value;
            // Over the gate's crossbar and its marker, not in the opening.
            Vector3 place = director.Target.Value, above = place + Vector3.up * (step.Kind == ObjectiveKind.PassGate ? PointerAboveGateM : PointerAbovePadM);
            var (at, tip, _) = MissionHudViewModel.Pointer(eye.WorldToViewportPoint(place), eye.WorldToViewportPoint(above), pointer.parent.layout.size,
                hud.worldBound, (help ??= hud.panel?.visualTree.Q("flight-help"))?.worldBound ?? default);
            pointer.style.translate = new Translate(at.x, at.y);
            pointerPin.style.rotate = new Rotate(tip - 45f); // its sharp corner is the lower right one
            pointerText.text = MissionHudViewModel.PointerText(step);
            pointerDistance.text = MissionHudViewModel.PointerDistance(director.TargetDistance);
            pointer.EnableInClassList("is-wrong", director.PastNextGate);
        }

        const float PointerAboveGateM = 3f, PointerAbovePadM = .3f;

        void BuildRows(MissionDefinition definition)
        {
            shown = definition;
            title.text = MissionHudViewModel.Title(definition);
            resultHint.text = MissionHudViewModel.RetryHint;
            objectives.Clear();
            rows.Clear();
            foreach (ObjectiveDefinition _ in definition.Objectives)
            {
                var row = new Label();
                row.AddToClassList("objective");
                objectives.Add(row);
                rows.Add(row);
            }
        }
    }
}
