using System;
using System.Collections.Generic;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using FlyZone.Missions;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI
{
    /// <summary>
    /// Hooks UI sounds once at the shared panel root (button/toggle clicks and quiet hover ticks),
    /// plus menu/card open and close, build compatibility errors, drone-ready chimes and mission results.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class UiSoundHooks : MonoBehaviour
    {
        [SerializeField] SoundFxPlayer player;
        [SerializeField] AssemblyBench bench;
        [SerializeField] HangarCameraController controller;
        [SerializeField] MountingWorkshop workshop;
        [SerializeField] MissionDirector director;

        readonly BuildSoundTracker buildTracker = new BuildSoundTracker();
        VisualElement docRoot;
        VisualElement boundTree;
        MissionRunner boundRunner;
        bool infoCardOpen;
        bool mountingCardOpen;

        public void ConfigureHangar(SoundFxPlayer fx, AssemblyBench target, HangarCameraController cameras, MountingWorkshop mounting)
        {
            player = fx;
            bench = target;
            controller = cameras;
            workshop = mounting;
        }

        public void ConfigureGameplay(SoundFxPlayer fx, MissionDirector mission)
        {
            player = fx;
            director = mission;
        }

        void OnEnable()
        {
            var document = GetComponent<UIDocument>();
            docRoot = document != null ? document.rootVisualElement : null;
            if (docRoot != null)
            {
                docRoot.RegisterCallback<AttachToPanelEvent>(OnAttached);
                docRoot.RegisterCallback<DetachFromPanelEvent>(OnDetached);
                BindTree(docRoot.panel?.visualTree);
            }

            Menus.Opened += OnMenuOpened;
            Menus.Closed += OnMenuClosed;

            if (bench != null)
            {
                buildTracker.Sync(bench.Build.Findings, bench.FlyBlocker == null);
                bench.Changed += OnBenchChanged;
            }
            if (controller != null)
            {
                infoCardOpen = controller.CurrentPart != null;
                controller.ViewChanged += OnViewChanged;
            }
            if (workshop != null)
            {
                mountingCardOpen = workshop.Active;
                workshop.Changed += OnWorkshopChanged;
            }

            BindMission();
        }

        void Start() => BindMission();

        void OnDisable()
        {
            if (docRoot != null)
            {
                docRoot.UnregisterCallback<AttachToPanelEvent>(OnAttached);
                docRoot.UnregisterCallback<DetachFromPanelEvent>(OnDetached);
                docRoot = null;
            }
            UnbindTree();

            Menus.Opened -= OnMenuOpened;
            Menus.Closed -= OnMenuClosed;

            if (bench != null) bench.Changed -= OnBenchChanged;
            if (controller != null) controller.ViewChanged -= OnViewChanged;
            if (workshop != null) workshop.Changed -= OnWorkshopChanged;
            UnbindMission();
        }

        void OnAttached(AttachToPanelEvent evt) => BindTree(evt.destinationPanel?.visualTree);
        void OnDetached(DetachFromPanelEvent _) => UnbindTree();

        void BindTree(VisualElement tree)
        {
            if (tree == boundTree) return;
            UnbindTree();
            boundTree = tree;
            if (boundTree == null) return;
            boundTree.RegisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
            boundTree.RegisterCallback<PointerEnterEvent>(OnPointerEnter, TrickleDown.TrickleDown);
        }

        void UnbindTree()
        {
            if (boundTree == null) return;
            boundTree.UnregisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
            boundTree.UnregisterCallback<PointerEnterEvent>(OnPointerEnter, TrickleDown.TrickleDown);
            boundTree = null;
        }

        void BindMission()
        {
            if (director == null || director.Runner == null || boundRunner == director.Runner) return;
            UnbindMission();
            boundRunner = director.Runner;
            boundRunner.MissionCompleted += OnMissionCompleted;
            boundRunner.MissionFailed += OnMissionFailed;
        }

        void UnbindMission()
        {
            if (boundRunner == null) return;
            boundRunner.MissionCompleted -= OnMissionCompleted;
            boundRunner.MissionFailed -= OnMissionFailed;
            boundRunner = null;
        }

        void OnClick(ClickEvent evt)
        {
            if (ShouldClick(evt.target as VisualElement)) Play(SoundFx.UiClick);
        }

        void OnPointerEnter(PointerEnterEvent evt)
        {
            if (ShouldHover(evt.target as VisualElement)) Play(SoundFx.UiHover);
        }

        void OnMenuOpened()
        {
            if (Time.frameCount > 1) Play(SoundFx.UiOpen);
        }

        void OnMenuClosed() => Play(SoundFx.UiClose);

        void OnBenchChanged()
        {
            SoundFx? cue = buildTracker.Evaluate(bench.Build.Findings, bench.FlyBlocker == null);
            if (cue.HasValue) Play(cue.Value);
        }

        void OnViewChanged(PartDefinition part)
        {
            bool open = part != null;
            if (open == infoCardOpen) return;
            infoCardOpen = open;
            Play(open ? SoundFx.UiOpen : SoundFx.UiClose);
        }

        void OnWorkshopChanged()
        {
            bool open = workshop.Active;
            if (open == mountingCardOpen) return;
            mountingCardOpen = open;
            Play(open ? SoundFx.UiOpen : SoundFx.UiClose);
        }

        void OnMissionCompleted(MissionResult _) => Play(SoundFx.UiSuccess);
        void OnMissionFailed(MissionFailReason _) => Play(SoundFx.UiError);

        void Play(SoundFx fx)
        {
            SoundFxPlayer target = player != null ? player : SoundFxPlayer.Current;
            if (target != null) target.Play(fx);
        }

        /// <summary>True when clicking <paramref name="target"/> (or its child) activates an interactive Button or Toggle.</summary>
        internal static bool ShouldClick(VisualElement target)
        {
            for (VisualElement el = target; el != null; el = el.parent)
            {
                if (el is Button || el is Toggle) return IsInteractive(el);
            }
            return false;
        }

        /// <summary>True when entering <paramref name="target"/> directly enters an interactive Button or Toggle.</summary>
        internal static bool ShouldHover(VisualElement target) =>
            (target is Button || target is Toggle) && IsInteractive(target);

        static bool IsInteractive(VisualElement control) =>
            control.enabledInHierarchy
            && control.name != "hold"
            && !control.ClassListContains("is-waiting")
            && !control.ClassListContains("is-off");
    }

    /// <summary>
    /// Tracks compatibility rule errors (excluding ordinary missing-slot prompts) and flight readiness
    /// so UI sounds play only on newly introduced errors or when the drone becomes ready to fly.
    /// </summary>
    internal sealed class BuildSoundTracker
    {
        readonly HashSet<string> activeErrors = new HashSet<string>(StringComparer.Ordinal);
        bool wasReady;

        public void Sync(IEnumerable<Finding> findings, bool ready)
        {
            activeErrors.Clear();
            if (findings != null)
            {
                foreach (Finding f in findings)
                    if (IsCompatibilityError(f)) activeErrors.Add(Key(f));
            }
            wasReady = ready;
        }

        public SoundFx? Evaluate(IEnumerable<Finding> findings, bool ready)
        {
            var next = new HashSet<string>(StringComparer.Ordinal);
            bool newError = false;
            if (findings != null)
            {
                foreach (Finding f in findings)
                {
                    if (!IsCompatibilityError(f)) continue;
                    string key = Key(f);
                    next.Add(key);
                    if (!activeErrors.Contains(key)) newError = true;
                }
            }

            bool becameReady = ready && !wasReady;
            activeErrors.Clear();
            foreach (string key in next) activeErrors.Add(key);
            wasReady = ready;

            if (newError) return SoundFx.UiError;
            if (becameReady) return SoundFx.UiSuccess;
            return null;
        }

        static bool IsCompatibilityError(Finding f) =>
            f != null && f.Severity == "error" && f.RuleId != "missing-slot";

        static string Key(Finding f) => (f.RuleId ?? "") + "|" + (f.Message ?? "");
    }
}
