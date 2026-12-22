using FlyZone.Core;
using FlyZone.Core.Assistant;
using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using FlyZone.Hangar.Stands;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI.Hangar
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class InfoCardPresenter : MonoBehaviour
    {
        [SerializeField] HangarCameraController controller;
        [SerializeField] AssemblyBench bench;
        VisualElement card;
        PartDefinition shown;
        string described;
        Learning.AssistantBox assistant;

        /// <summary>The helper under the lessons (#203); null until the card is enabled.</summary>
        internal Learning.AssistantBox Assistant => assistant;

        public void Configure(HangarCameraController source, AssemblyBench target = null)
        {
            controller = source;
            bench = target;
        }

        void OnEnable()
        {
            card = GetComponent<UIDocument>().rootVisualElement.Q("info-card");
            card.Q("specs").RegisterCallback<GeometryChangedEvent>(KeepHeight);
            controller.ViewChanged += Bind;
            controller.HeldChanged += Mark;
            // On the card, not on its rows (they are made anew whenever the build changes), nor on the list: the pointer
            // goes from a held part up to the helper's button, which asks about that part (#203).
            card.RegisterCallback<PointerLeaveEvent>(LetGo);
            if (bench) bench.Changed += Rebind;
            Loc.Changed += Rebind;
            AddAssistant(AssistantService.Shared);
            Bind(controller.CurrentPart);
        }

        // What the part on the card does, in the helper's words: right under its values, where it is seen without scrolling.
        internal void AddAssistant(AssistantService service)
        {
            assistant?.Root.RemoveFromHierarchy();
            assistant = new Learning.AssistantBox(service, _ => null, true, false,
                (() => Learning.AssistantText.Part, () => described == null ? null : AssistantRequest.Part(described, Loc.Current)));
            var specs = card.Q("specs");
            specs.parent.Insert(specs.parent.IndexOf(specs) + 1, assistant.Root);
        }

        void OnDisable()
        {
            controller.ViewChanged -= Bind;
            controller.HeldChanged -= Mark;
            card.UnregisterCallback<PointerLeaveEvent>(LetGo);
            card.Q("specs").UnregisterCallback<GeometryChangedEvent>(KeepHeight);
            if (bench) bench.Changed -= Rebind;
            Loc.Changed -= Rebind;
        }

        void LetGo(PointerLeaveEvent _) => controller.LookAt(null);

        // The keyboard going from a held part to the helper keeps the part held, as the pointer does.
        bool ToHelper(IEventHandler next) => assistant != null && next is VisualElement element && assistant.Root.Contains(element);

        void Rebind() => Bind(controller.CurrentPart);

        void Bind(PartDefinition part)
        {
            card.EnableInClassList("is-visible", part != null);
            card.Q<Label>("title").text = InfoCardViewModel.Title;
            card.Q<Label>("controls").text = InfoCardViewModel.Controls;
            assistant?.Relabel();
            if (!part) return; // Keep the content during slide-out.

            var data = part.data;
            // Keep the scroll position when the same card refreshes after an install.
            if (part != shown) card.Q<ScrollView>().scrollOffset = Vector2.zero;
            shown = part;
            card.Q<Label>("description").text = InfoCardViewModel.Description(data);
            ShowLessons(data.slot);
            card.Q("specs").style.minHeight = StyleKeyword.Null;
            described = null;

            var choices = card.Q("choices");
            choices.Clear();
            if (data.choices == null || data.choices.Length == 0)
            {
                Describe(null);
                return;
            }

            // Some choices can still fit. Explain the blocked ones once, where the keys are.
            string why = null;
            choices.Add(new Label(InfoCardViewModel.ChoicesTitle(bench)) { name = "choices-title" });
            for (int i = 0; i < data.choices.Length; i++)
            {
                var choice = data.choices[i];
                bool installed = bench && bench.Build[data.slot] == choice.id;
                var blocker = bench ? InfoCardViewModel.MountBlocker(bench.Build, data.slot, choice.id) : null;
                why ??= blocker;
                // A button keeps the keyboard focus under a menu: Enter there must not change the build (#201).
                var button = new Button(() => { if (Menus.GameHasInput) BenchInput.Choose(controller, bench, data.slot, choice.id); })
                {
                    text = InfoCardViewModel.ChoiceLabel(i, choice.displayName, installed), userData = choice.id
                };
                // The card and the shelf go together: the choice under the pointer (or with the keyboard focus) is held up.
                button.RegisterCallback<PointerEnterEvent>(_ => controller.LookAt(choice.id));
                button.RegisterCallback<FocusInEvent>(_ => controller.LookAt(choice.id));
                button.RegisterCallback<FocusOutEvent>(e => { if (!ToHelper(e.relatedTarget)) controller.LookAt(null); });
                button.EnableInClassList("is-installed", installed);
                button.SetEnabled(bench && blocker == null);
                choices.Add(button);
                var effect = InfoCardViewModel.FlightEffect(choice);
                if (effect.Length > 0)
                    choices.Add(new Label(effect) { name = "effect" });
                if (installed)
                    choices.Add(new Button(() => { if (Menus.GameHasInput) bench.Remove(data.slot); })
                        { name = "remove", text = InfoCardViewModel.RemoveLabel(choice.displayName) });
            }
            if (why != null) card.Q<Label>("controls").text = why;
            Mark(controller.HeldPart);
        }

        // What the shelf teaches (#201), under the description; the quiz asks about it.
        void ShowLessons(string slot)
        {
            var lessons = card.Q("lessons");
            if (lessons == null)
            {
                lessons = new VisualElement { name = "lessons" };
                // Below the values of the part, which the lessons speak about (and the helper's box), above the choices.
                var above = assistant != null && assistant.Root.parent != null ? assistant.Root : card.Q("specs");
                above.parent.Insert(above.parent.IndexOf(above) + 1, lessons);
            }
            lessons.Clear();
            foreach (var lesson in Learning.Lessons.For(slot))
            {
                if (lessons.childCount == 0) lessons.Add(new Label(Learning.Lessons.Heading) { name = "lessons-title" });
                var box = new VisualElement();
                box.AddToClassList("lesson");
                box.Add(new Label(Loc.T(lesson.Title)) { name = "lesson-title" });
                box.Add(new Label(Loc.T(lesson.Text)) { name = "lesson-text" });
                lessons.Add(box);
            }
            lessons.style.display = lessons.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // The name and the values of the part that is held up, as the shelf shows it.
        void Describe(string held)
        {
            if (!shown) return;
            var part = InfoCardViewModel.Shown(shown.data, held, bench ? bench.Build[shown.data.slot] : null);
            if (part.id == described) return;
            described = part.id;
            assistant?.About(described + "/" + Loc.Current);
            card.Q<Label>("part-name").text = part.displayName;
            var specs = card.Q("specs");
            specs.Clear();
            foreach (var spec in part.specs)
                specs.Add(new Label(InfoCardViewModel.Spec(spec)));
        }

        // A part with shorter values must not pull the list away from under the pointer.
        void KeepHeight(GeometryChangedEvent change)
        {
            var specs = (VisualElement)change.target;
            if (change.newRect.height > specs.resolvedStyle.minHeight.value + .5f) specs.style.minHeight = change.newRect.height;
        }

        // The part that is held up on the shelf, marked in the list; the chosen one, about to fly to the bench, stands out.
        void Mark(ShelfPart held)
        {
            Describe(held ? held.Id : null);
            var chosen = controller.ChosenPart;
            foreach (var button in card.Q("choices").Query<Button>().ToList())
            {
                bool here = held && (string)button.userData == held.Id;
                button.EnableInClassList("is-held", here);
                button.EnableInClassList("is-chosen", chosen && (string)button.userData == chosen.Id);
                if (here) card.Q<ScrollView>().ScrollTo(button);
            }
        }
    }
}
