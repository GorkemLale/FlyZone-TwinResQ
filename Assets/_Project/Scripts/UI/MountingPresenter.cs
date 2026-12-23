using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI.Hangar
{
    /// <summary>The card under the bench while a part is mounted: what to do, how far it is, and afterwards how, why and the usual mistake.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MountingPresenter : MonoBehaviour
    {
        [SerializeField] MountingWorkshop workshop;
        VisualElement card, fill;
        Button hold, turn, clockwise, counter, go;
        bool wasActive;

        public void Configure(MountingWorkshop target) => workshop = target;

        void OnEnable()
        {
            card = GetComponent<UIDocument>().rootVisualElement.Q("mounting");
            fill = card.Q("fill");
            hold = card.Q<Button>("hold");
            turn = card.Q<Button>("turn");
            clockwise = card.Q<Button>("clockwise");
            counter = card.Q<Button>("counter");
            go = card.Q<Button>("continue");
            turn.clicked += workshop.Turn;
            go.clicked += workshop.Continue;
            clockwise.clicked += ChooseClockwise;
            counter.clicked += ChooseCounter;
            // A button reports a click on release; holding is what matters here. Space does the same without the mouse.
            hold.RegisterCallback<PointerDownEvent>(Press, TrickleDown.TrickleDown);
            hold.RegisterCallback<PointerUpEvent>(Release, TrickleDown.TrickleDown);
            hold.RegisterCallback<PointerCaptureOutEvent>(Release);
            workshop.Changed += Bind;
            Loc.Changed += Bind;
            Bind();
        }

        void OnDisable()
        {
            turn.clicked -= workshop.Turn;
            go.clicked -= workshop.Continue;
            clockwise.clicked -= ChooseClockwise;
            counter.clicked -= ChooseCounter;
            hold.UnregisterCallback<PointerDownEvent>(Press, TrickleDown.TrickleDown);
            hold.UnregisterCallback<PointerUpEvent>(Release, TrickleDown.TrickleDown);
            hold.UnregisterCallback<PointerCaptureOutEvent>(Release);
            workshop.Changed -= Bind;
            Loc.Changed -= Bind;
        }

        void ChooseClockwise() => workshop.Choose(true);
        void ChooseCounter() => workshop.Choose(false);
        void Press(PointerDownEvent _) => workshop.HoldButton = true;
        void Release(EventBase _) => workshop.HoldButton = false;

        void Update()
        {
            if (workshop.Active) fill.style.width = Length.Percent(workshop.Job.Done * 100);
        }

        void Bind()
        {
            bool active = workshop.Active;
            card.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            // The row or button clicked before would otherwise also answer to Space and Enter.
            if (active && !wasActive) (card.focusController?.focusedElement as VisualElement)?.Blur();
            wasActive = active;
            if (!active) return;

            var job = workshop.Job;
            var stage = job.Stage;
            bool done = stage == MountStage.Explain;
            card.Q<Label>("title").text = MountingViewModel.Title(job.Step.Slot, job.Place, job.Places);
            card.Q<Label>("action").text = MountingViewModel.Action(job.Step, stage, job.Clockwise, job.WrongChoice, job.Flipped);
            card.EnableInClassList("is-wrong", job.WrongChoice);
            card.EnableInClassList("is-done", done);
            Show(card.Q("bar"), !done);
            Show(hold, stage == MountStage.Fasten || stage == MountStage.Bring);
            // Only looks switched off while the next part comes: a disabled button would miss the mouse being released.
            hold.EnableInClassList("is-waiting", stage != MountStage.Fasten);
            if (stage != MountStage.Fasten && stage != MountStage.Bring) workshop.HoldButton = false;
            Show(turn, stage == MountStage.Turn);
            Show(clockwise, stage == MountStage.Choose);
            Show(counter, stage == MountStage.Choose);
            hold.text = MountingViewModel.HoldButton(job.Step.Fixing, job.Fastener);
            turn.text = MountingViewModel.TurnButton;
            clockwise.text = MountingViewModel.ClockwiseButton;
            counter.text = MountingViewModel.CounterButton;
            go.text = done ? MountingViewModel.ContinueButton(workshop.Waiting) : MountingViewModel.SkipButton;
            go.EnableInClassList("is-main", done);

            Show(card.Q("lesson"), done);
            card.Q<Label>("how-title").text = MountingViewModel.HowTitle;
            card.Q<Label>("why-title").text = MountingViewModel.WhyTitle;
            card.Q<Label>("mistake-title").text = MountingViewModel.MistakeTitle;
            card.Q<Label>("how").text = Loc.T(job.Step.How);
            card.Q<Label>("why").text = Loc.T(job.Step.Why);
            card.Q<Label>("mistake").text = Loc.T(job.Step.Mistake);
        }

        static void Show(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
