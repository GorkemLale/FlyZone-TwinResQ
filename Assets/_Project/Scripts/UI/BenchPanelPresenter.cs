using System.Linq;
using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI.Hangar
{
    /// <summary>Left-hand panel: the build slot by slot, its numbers and the rules engine's findings.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BenchPanelPresenter : MonoBehaviour
    {
        [SerializeField] AssemblyBench bench;
        [SerializeField] HangarCameraController controller;
        VisualElement panel;

        public void Configure(AssemblyBench target, HangarCameraController cameras)
        {
            bench = target;
            controller = cameras;
        }

        void OnEnable()
        {
            panel = GetComponent<UIDocument>().rootVisualElement.Q("bench-panel");
            panel.Q<Button>("fly").clicked += Fly;
            bench.Changed += Bind;
            controller.ViewChanged += OnView;
            Loc.Changed += Bind;
            Bind();
            OnView(controller.CurrentPart);
        }

        void Fly() => bench.Fly();

        void OnDisable()
        {
            panel.Q<Button>("fly").clicked -= Fly;
            bench.Changed -= Bind;
            controller.ViewChanged -= OnView;
            Loc.Changed -= Bind;
        }

        void OnView(FlyZone.Hangar.Parts.PartDefinition part)
        {
            panel.EnableInClassList("at-bench", controller.AtBench);
            // The overview needs the whole screen for the stands: show only the status line there.
            bool overview = part == null && !controller.AtBench;
            panel.EnableInClassList("is-compact", overview);
            panel.Q<Label>("controls").text = BenchPanelViewModel.Controls(overview);
            var slot = part != null ? part.data.slot : null;
            foreach (var row in panel.Query<Button>(className: "slot-row").ToList())
                row.EnableInClassList("is-current", (string)row.userData == slot);
        }

        void Bind()
        {
            panel.Q<Label>("title").text = Loc.T("YOUR DRONE");
            panel.Q<Label>("parts-title").text = Loc.T("PARTS");
            panel.Q<Button>("fly").text = BenchPanelViewModel.FlyButton;
            var build = bench.Build;
            var slots = panel.Q("slots");
            slots.Clear();
            foreach (var slot in BenchPanelViewModel.Slots)
            {
                var part = build.Part(slot);
                var row = new Button(() => controller.ShowPart(slot)) { userData = slot };
                row.AddToClassList("slot-row");
                row.EnableInClassList("is-empty", part == null);
                row.Add(new Label(BenchPanelViewModel.SlotLabel(slot)) { name = "slot" });
                row.Add(new Label(BenchPanelViewModel.PartName(part)) { name = "part" });
                slots.Add(row);
            }

            var numbers = panel.Q("numbers");
            numbers.Clear();
            foreach (var line in BenchPanelViewModel.Numbers(build.Metrics))
                numbers.Add(new Label(line));

            var findings = panel.Q("findings");
            findings.Clear();
            foreach (var finding in build.Findings.OrderBy(f => f.Severity == "error" ? 0 : f.Severity == "warning" ? 1 : 2))
            {
                var label = new Label(BenchPanelViewModel.FindingText(finding));
                label.AddToClassList(BenchPanelViewModel.SeverityClass(finding));
                findings.Add(label);
            }
            var resting = BenchPanelViewModel.RestingNote(bench.RestingSlot, bench.LiftMm);
            if (resting != null)
            {
                var label = new Label(resting);
                label.AddToClassList("finding-warning");
                findings.Add(label);
            }
            var (status, ready) = BenchPanelViewModel.Status(build.HasErrors, build.Metrics);
            panel.Q<Label>("status").text = status;
            panel.EnableInClassList("is-ready", ready);
            var blocker = bench.FlyBlocker;
            panel.Q<Button>("fly").SetEnabled(blocker == null);
            panel.Q<Label>("fly-reason").text = BenchPanelViewModel.FlyHint(blocker, build.Metrics);
            OnView(controller.CurrentPart);
        }
    }
}
