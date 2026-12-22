using System.Collections.Generic;
using FlyZone.Core.Text;
using FlyZone.Missions;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI.Missions
{
    /// <summary>Mission HUD: the objective list and clock (top right) and a result card when the mission ends.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MissionHudPresenter : MonoBehaviour
    {
        [SerializeField] MissionDirector director;

        VisualElement hud, result, objectives;
        Label title, timer, status, resultTitle, resultScore, resultPoints, resultDetail, resultHint;
        readonly List<Label> rows = new List<Label>();
        MissionDefinition shown;

        public void Configure(MissionDirector mission) => director = mission;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            hud = root.Q("mission-hud");
            result = root.Q("mission-result");
            objectives = root.Q("objectives");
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
            status.text = MissionHudViewModel.Status(runner);

            result.style.display = runner.Finished ? DisplayStyle.Flex : DisplayStyle.None;
            if (!runner.Finished) return;
            result.EnableInClassList("is-failed", runner.State == MissionState.Failed);
            resultTitle.text = MissionHudViewModel.ResultTitle(runner.State, runner.FailReason);
            resultScore.text = MissionHudViewModel.ResultScore(runner.Result);
            resultPoints.text = MissionHudViewModel.ResultPoints(runner.Result, runner.Definition.Weights);
            resultPoints.style.display = resultPoints.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            resultDetail.text = MissionHudViewModel.ResultDetail(runner);
        }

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
