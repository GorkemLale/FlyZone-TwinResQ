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
        VisualElement card;

        public void Configure(HangarCameraController source) => controller = source;

        void OnEnable()
        {
            card = GetComponent<UIDocument>().rootVisualElement.Q("info-card");
            controller.ViewChanged += Bind;
            Bind(controller.CurrentPart);
        }

        void OnDisable() => controller.ViewChanged -= Bind;

        void Bind(PartDefinition part)
        {
            card.EnableInClassList("is-visible", part != null);
            if (!part) return; // Keep the content during slide-out.

            var data = part.data;
            card.Q<ScrollView>().scrollOffset = Vector2.zero;
            card.Q<Label>("part-name").text = data.displayName;
            card.Q<Label>("description").text = data.description;
            var specs = card.Q("specs");
            specs.Clear();
            foreach (var spec in data.specs)
                specs.Add(new Label(InfoCardViewModel.Spec(spec)));

            var choices = card.Q("choices");
            choices.Clear();
            if (data.choices == null || data.choices.Length == 0) return;

            choices.Add(new Label("CHOICES") { name = "choices-title" });
            foreach (var choice in data.choices)
            {
                var button = new Button { text = choice.displayName };
                button.SetEnabled(false); // Selection comes in #14.
                choices.Add(button);
                var effect = InfoCardViewModel.FlightEffect(choice);
                if (effect.Length > 0)
                    choices.Add(new Label(effect) { name = "effect" });
            }
        }
    }
}
