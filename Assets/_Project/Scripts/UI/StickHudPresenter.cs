using FlyZone.Core;
using FlyZone.Core.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI.Flight
{
    /// <summary>On-screen sticks and throttle bar (bottom of the flight screen), fed by the drone's <see cref="IPilotSticks"/>.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class StickHudPresenter : MonoBehaviour
    {
        [SerializeField, Tooltip("The drone component that implements IPilotSticks (its DronePilot).")]
        MonoBehaviour drone;

        IPilotSticks sticks;
        VisualElement root, preflight, leftDot, rightDot, fill, hoverLine;
        Label leftLabel, rightLabel, throttleText, hoverLabel, tag;

        public void Configure(MonoBehaviour pilot) => drone = pilot;

        internal IPilotSticks Sticks => sticks ??= drone as IPilotSticks;

        void OnEnable()
        {
            VisualElement doc = GetComponent<UIDocument>().rootVisualElement;
            root = doc.Q("stick-hud");
            leftDot = doc.Q("left-dot");
            rightDot = doc.Q("right-dot");
            fill = doc.Q("throttle-fill");
            hoverLine = doc.Q("hover-line");
            leftLabel = doc.Q<Label>("left-label");
            rightLabel = doc.Q<Label>("right-label");
            throttleText = doc.Q<Label>("throttle-text");
            hoverLabel = doc.Q<Label>("hover-label");
            tag = doc.Q<Label>("stick-tag");
            Loc.Changed += Relabel;
            Relabel();
        }

        void OnDisable() => Loc.Changed -= Relabel;

        void Relabel()
        {
            if (leftLabel == null) return;
            leftLabel.text = StickHudViewModel.LeftLabel;
            rightLabel.text = StickHudViewModel.RightLabel;
            hoverLabel.text = StickHudViewModel.HoverLabel;
        }

        void Update()
        {
            if (root == null) return;
            IPilotSticks s = Sticks;
            // The pre-flight panel stands in the same place (one panel for every flight screen), so one of them shows.
            preflight ??= root.panel?.visualTree.Q("preflight");
            bool show = s != null && (preflight == null || preflight.resolvedStyle.display == DisplayStyle.None);
            root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            Place(leftDot, StickHudViewModel.LeftDot(s));
            Place(rightDot, StickHudViewModel.RightDot(s));
            fill.style.height = Length.Percent(StickHudViewModel.ThrottleFill(s.Throttle));
            throttleText.text = StickHudViewModel.ThrottleText(s);

            float? hover = StickHudViewModel.HoverLine(s);
            hoverLine.style.display = hover.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (hover.HasValue) hoverLine.style.bottom = Length.Percent(hover.Value);

            var area = s as IFlightAreaWarning;
            bool warning = area != null && (area.NearEdge || area.NearCeiling) || StickHudViewModel.ThrottleBlocksArming(s);
            tag.text = area != null && (area.NearEdge || area.NearCeiling)
                ? (area.NearCeiling ? Loc.T("Altitude limit · Descend") : Loc.T("Field boundary · Turn back"))
                : StickHudViewModel.Tag(s);
            tag.style.display = tag.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            tag.EnableInClassList("is-assist", !warning && s.Armed && s.AssistFliesThrottle);
            tag.style.backgroundColor = warning ? new StyleColor(new Color32(245, 165, 36, 255)) : StyleKeyword.Null;
            root.EnableInClassList("is-disarmed", !s.Armed);
        }

        static void Place(VisualElement dot, Vector2 percent)
        {
            dot.style.left = Length.Percent(percent.x);
            dot.style.top = Length.Percent(percent.y);
        }
    }
}
