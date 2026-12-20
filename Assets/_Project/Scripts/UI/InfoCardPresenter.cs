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

        public void Configure(HangarCameraController source, AssemblyBench target = null)
        {
            controller = source;
            bench = target;
        }

        void OnEnable()
        {
            card = GetComponent<UIDocument>().rootVisualElement.Q("info-card");
            controller.ViewChanged += Bind;
            controller.HeldChanged += Mark;
            // On the list, not on its rows: they are made anew whenever the build changes.
            card.Q("choices").RegisterCallback<PointerLeaveEvent>(LetGo);
            if (bench) bench.Changed += Rebind;
            Loc.Changed += Rebind;
            Bind(controller.CurrentPart);
        }

        void OnDisable()
        {
            controller.ViewChanged -= Bind;
            controller.HeldChanged -= Mark;
            card.Q("choices").UnregisterCallback<PointerLeaveEvent>(LetGo);
            if (bench) bench.Changed -= Rebind;
            Loc.Changed -= Rebind;
        }

        void LetGo(PointerLeaveEvent _) => controller.LookAt(null);

        void Rebind() => Bind(controller.CurrentPart);

        void Bind(PartDefinition part)
        {
            card.EnableInClassList("is-visible", part != null);
            card.Q<Label>("title").text = InfoCardViewModel.Title;
            card.Q<Label>("controls").text = InfoCardViewModel.Controls;
            if (!part) return; // Keep the content during slide-out.

            var data = part.data;
            // Keep the scroll position when the same card refreshes after an install.
            if (part != shown) card.Q<ScrollView>().scrollOffset = Vector2.zero;
            shown = part;
            card.Q<Label>("part-name").text = data.displayName;
            card.Q<Label>("description").text = InfoCardViewModel.Description(data);
            var specs = card.Q("specs");
            specs.Clear();
            foreach (var spec in data.specs)
                specs.Add(new Label(InfoCardViewModel.Spec(spec)));

            var choices = card.Q("choices");
            choices.Clear();
            if (data.choices == null || data.choices.Length == 0) return;

            choices.Add(new Label(InfoCardViewModel.ChoicesTitle(bench)) { name = "choices-title" });
            for (int i = 0; i < data.choices.Length; i++)
            {
                var choice = data.choices[i];
                bool installed = bench && bench.Build[data.slot] == choice.id;
                var button = new Button(() => BenchInput.Choose(controller, bench, data.slot, choice.id))
                {
                    text = InfoCardViewModel.ChoiceLabel(i, choice.displayName, installed), userData = choice.id
                };
                // The card and the shelf go together: the choice under the pointer (or with the keyboard focus) is held up.
                button.RegisterCallback<PointerEnterEvent>(_ => controller.LookAt(choice.id));
                button.RegisterCallback<FocusInEvent>(_ => controller.LookAt(choice.id));
                button.RegisterCallback<FocusOutEvent>(_ => controller.LookAt(null));
                button.EnableInClassList("is-installed", installed);
                button.SetEnabled(bench);
                choices.Add(button);
                var effect = InfoCardViewModel.FlightEffect(choice);
                if (effect.Length > 0)
                    choices.Add(new Label(effect) { name = "effect" });
            }
            Mark(controller.HeldPart);
        }

        // The part that is held up on the shelf, marked in the list.
        void Mark(ShelfPart held)
        {
            foreach (var button in card.Q("choices").Query<Button>().ToList())
            {
                bool here = held && (string)button.userData == held.Id;
                button.EnableInClassList("is-held", here);
                if (here) card.Q<ScrollView>().ScrollTo(button);
            }
        }
    }
}
