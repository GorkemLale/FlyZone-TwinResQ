using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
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
            if (bench) bench.Changed += Rebind;
            Loc.Changed += Rebind;
            Bind(controller.CurrentPart);
        }

        void OnDisable()
        {
            controller.ViewChanged -= Bind;
            if (bench) bench.Changed -= Rebind;
            Loc.Changed -= Rebind;
        }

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
                var button = new Button(() => bench.Toggle(data.slot, choice.id))
                {
                    text = InfoCardViewModel.ChoiceLabel(i, choice.displayName, installed)
                };
                button.EnableInClassList("is-installed", installed);
                button.SetEnabled(bench);
                choices.Add(button);
                var effect = InfoCardViewModel.FlightEffect(choice);
                if (effect.Length > 0)
                    choices.Add(new Label(effect) { name = "effect" });
            }
        }
    }
}
