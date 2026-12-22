using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Assistant;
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
        [SerializeField] MountingWorkshop workshop;
        [SerializeField] FlyZone.UI.Missions.SettingsPresenter settings;
        [SerializeField] StartScreenPresenter start;
        VisualElement panel;
        Learning.AssistantBox assistant;

        /// <summary>The helper under the findings (#203); null until the panel is enabled.</summary>
        internal Learning.AssistantBox Assistant => assistant;

        public void Configure(AssemblyBench target, HangarCameraController cameras, MountingWorkshop mounting = null)
        {
            workshop = mounting;
            bench = target;
            controller = cameras;
        }

        /// <summary>The screens that the panel's two small buttons open.</summary>
        public void ConfigureMenus(FlyZone.UI.Missions.SettingsPresenter settingsMenu, StartScreenPresenter startScreen) =>
            (settings, start) = (settingsMenu, startScreen);

        void OpenSettings() => settings.Open();
        void OpenStart() => start.Open();

        void OnEnable()
        {
            panel = GetComponent<UIDocument>().rootVisualElement.Q("bench-panel");
            panel.Q<Button>("fly").clicked += Fly;
            panel.Q<Button>("mission").clicked += GameSettings.NextMission;
            panel.Q<Button>("settings-open").clicked += OpenSettings;
            panel.Q<Button>("start-open").clicked += OpenStart;
            controller.LeftGarage += OpenStart;
            panel.Q<Button>("next").clicked += ShowNext;
            panel.Q<Button>("rebuild").clicked += Rebuild;
            if (workshop) workshop.Changed += BindWork;
            bench.Changed += Bind;
            controller.ViewChanged += OnView;
            controller.Covered = CoversScene;
            Loc.Changed += Bind;
            GameSettings.Changed += BindSettings;
            BuildColours();
            AddAssistant(AssistantService.Shared);
            Bind();
            OnView(controller.CurrentPart);
        }

        // The panels of the Hangar share one screen: a click on them must not reach the shelf behind.
        static readonly string[] Panels = { "bench-panel", "info-card", "mounting" };

        bool CoversScene(Vector2 screen)
        {
            if (panel?.panel == null) return false;
            var at = RuntimePanelUtils.ScreenToPanel(panel.panel, new Vector2(screen.x, Screen.height - screen.y));
            return Panels.Select(name => panel.panel.visualTree.Q(name))
                .Any(p => p != null && p.resolvedStyle.display != DisplayStyle.None && p.worldBound.Contains(at));
        }

        // The helper explains the findings above it: why they matter, and how to put them right.
        internal void AddAssistant(AssistantService service)
        {
            assistant?.Root.RemoveFromHierarchy();
            assistant = new Learning.AssistantBox(service, id => QuizText.PartName(bench.Catalog, id), true, false,
                (() => Learning.AssistantText.Why, () => Request(AssistantRequest.Why)),
                (() => Learning.AssistantText.Fix, () => Request(AssistantRequest.Fix)));
            var findings = panel.Q("findings");
            findings.parent.Insert(findings.parent.IndexOf(findings) + 1, assistant.Root);
        }

        // The build only: the server runs the same rules on it.
        string Request(string ask) => AssistantRequest.Bench(ask, bench.Build.Slots, Loc.Current);

        void Fly() => bench.Fly();
        void ShowNext() => workshop.ShowNextPart();
        void Rebuild() => workshop.Rebuild();

        // The way through the build; while a part is mounted, its own card takes over.
        void BindWork()
        {
            bool working = workshop && workshop.Active;
            panel.EnableInClassList("is-working", working);
            var next = panel.Q<Button>("next");
            next.text = MountingViewModel.NextPart(workshop ? workshop.NextSlot : null) ?? "";
            next.EnableInClassList("is-off", next.text.Length == 0);
            var rebuild = panel.Q<Button>("rebuild");
            rebuild.text = MountingViewModel.Rebuild;
            rebuild.EnableInClassList("is-off", !workshop || workshop.NextSlot != null || !controller.AtBench);
        }

        void OnDisable()
        {
            panel.Q<Button>("fly").clicked -= Fly;
            panel.Q<Button>("mission").clicked -= GameSettings.NextMission;
            panel.Q<Button>("settings-open").clicked -= OpenSettings;
            panel.Q<Button>("start-open").clicked -= OpenStart;
            controller.LeftGarage -= OpenStart;
            panel.Q<Button>("next").clicked -= ShowNext;
            panel.Q<Button>("rebuild").clicked -= Rebuild;
            if (workshop) workshop.Changed -= BindWork;
            bench.Changed -= Bind;
            controller.ViewChanged -= OnView;
            controller.Covered = null;
            Loc.Changed -= Bind;
            GameSettings.Changed -= BindSettings;
        }

        // A row of colour buttons per part. Built once: a choice only moves the mark, so the keyboard focus stays.
        void BuildColours()
        {
            var rows = panel.Q("colours");
            rows.Clear();
            foreach (var part in DroneLook.Parts)
            {
                var row = new VisualElement { name = part.ToString() };
                row.AddToClassList("colour-row");
                row.Add(new Label());
                var swatches = new VisualElement();
                swatches.AddToClassList("swatches");
                var choices = DroneLook.Choices(part);
                for (int i = 0; i < choices.Length; i++)
                {
                    int index = i;
                    var swatch = new Button(() => GameSettings.SetLook(part, index));
                    swatch.AddToClassList("swatch");
                    swatch.style.backgroundColor = choices[i].Color;
                    swatches.Add(swatch);
                }
                row.Add(swatches);
                rows.Add(row);
            }
        }

        void BindSettings()
        {
            BindColours();
            BindMission();
        }

        void BindMission()
        {
            panel.Q<Button>("mission").text = BenchPanelViewModel.MissionButton(GameSettings.Mission);
            string hint = BenchPanelViewModel.MissionHint(GameSettings.Mission, bench.Build.Part("gimbalCamera") != null, bench.Build.Part("companionComputer") != null);
            var label = panel.Q<Label>("mission-hint");
            label.text = hint ?? "";
            label.style.display = hint == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void BindColours()
        {
            panel.Q<Label>("colours-title").text = Loc.T("COLOURS");
            panel.Q<Label>("colour-hint").text = BenchPanelViewModel.ColourHint;
            foreach (var part in DroneLook.Parts)
            {
                var row = panel.Q("colours").Q(part.ToString());
                row.Q<Label>().text = BenchPanelViewModel.ColourLabel(part);
                var swatches = row.Query<Button>().ToList();
                for (int i = 0; i < swatches.Count; i++) swatches[i].EnableInClassList("is-chosen", i == GameSettings.Look(part));
            }
        }

        void OnView(FlyZone.Hangar.Parts.PartDefinition part)
        {
            panel.EnableInClassList("at-bench", controller.AtBench);
            // The overview needs the whole screen for the stands: show only the status line there.
            bool overview = part == null && !controller.AtBench;
            panel.EnableInClassList("is-compact", overview);
            BindWork();
            panel.Q<Label>("controls").text = BenchPanelViewModel.Controls(overview, controller.AtBench);
            var slot = part != null ? part.data.slot : null;
            foreach (var row in panel.Query<Button>(className: "slot-row").ToList())
                row.EnableInClassList("is-current", (string)row.userData == slot);
        }

        void Bind()
        {
            panel.Q<Label>("title").text = Loc.T("YOUR DRONE");
            panel.Q<Label>("parts-title").text = Loc.T("PARTS");
            panel.Q<Button>("fly").text = BenchPanelViewModel.FlyButton;
            panel.Q<Button>("settings-open").text = Loc.T("Settings");
            panel.Q<Button>("start-open").text = Loc.T("Start screen   (Esc)");
            BindSettings();
            var build = bench.Build;
            var returned = panel.Q<Label>("returned");
            returned.text = BenchPanelViewModel.ReturnedParts(build) ?? "";
            returned.style.display = returned.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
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

            var (estimates, loadout) = bench.Plan;
            var numbers = panel.Q("numbers");
            numbers.Clear();
            foreach (var line in BenchPanelViewModel.Numbers(build.Metrics, loadout))
                numbers.Add(new Label(line));

            var findings = panel.Q("findings");
            findings.Clear();
            foreach (var finding in build.Findings.OrderBy(f => f.Severity == "error" ? 0 : f.Severity == "warning" ? 1 : 2))
            {
                var label = new Label(BenchPanelViewModel.FindingText(finding));
                label.AddToClassList(BenchPanelViewModel.SeverityClass(finding));
                findings.Add(label);
            }
            if (assistant != null)
            {
                assistant.Relabel();
                assistant.About(Request(AssistantRequest.Why));
                assistant.Root.style.display = Learning.AssistantText.Worth(build.Findings) ? DisplayStyle.Flex : DisplayStyle.None;
            }
            var resting = BenchPanelViewModel.RestingNote(bench.RestingSlot, bench.LiftMm);
            if (resting != null)
            {
                var label = new Label(resting);
                label.AddToClassList("finding-warning");
                findings.Add(label);
            }
            var blocker = bench.FlyBlocker;
            var (status, ready) = BenchPanelViewModel.Status(blocker != null, build.Metrics, estimates.Length > 0);
            panel.Q<Label>("status").text = status;
            panel.EnableInClassList("is-ready", ready);
            panel.Q<Button>("fly").SetEnabled(blocker == null);
            panel.Q<Label>("fly-reason").text = BenchPanelViewModel.FlyHint(blocker, build.Metrics);
            string note = blocker == null ? BenchPanelViewModel.EstimateNote(estimates) : null;
            if (note != null) panel.Q<Label>("fly-reason").text = note;
            OnView(controller.CurrentPart);
        }
    }
}
