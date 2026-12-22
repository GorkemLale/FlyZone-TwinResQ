using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Missions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlyZone.UI.Missions
{
    /// <summary>
    /// The search mission's camera picture, bottom left (V makes it large), with a box around a person the camera
    /// recognises or the companion computer points out, and one line that says what to do.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class SearchHudPresenter : MonoBehaviour
    {
        [SerializeField] MissionDirector director;

        VisualElement panel, picture;
        Label cameraLine, guide, keys;
        InputAction sizeAction;
        Menus.GamePress resize;
        readonly List<VisualElement> boxes = new List<VisualElement>();

        public void Configure(MissionDirector mission) => director = mission;

        void OnEnable()
        {
            panel = GetComponent<UIDocument>().rootVisualElement.Q("search-hud");
            picture = panel.Q("picture");
            cameraLine = panel.Q<Label>("camera");
            guide = panel.Q<Label>("guide");
            keys = panel.Q<Label>("keys");
            panel.style.display = DisplayStyle.None;
            sizeAction = new InputAction("Picture size", InputActionType.Button);
            sizeAction.AddBinding("<Keyboard>/v");
            sizeAction.AddBinding("<Gamepad>/dpad/left");
            sizeAction.performed += _ => resize.Record();
            sizeAction.Enable();
        }

        void OnDisable()
        {
            sizeAction?.Dispose();
            sizeAction = null;
        }

        void LateUpdate()
        {
            if (resize.Consume()) panel.ToggleInClassList("is-large");
            var search = director != null ? director.Search : null;
            var runner = director != null ? director.Runner : null;
            // Before take-off the pre-flight check needs the room; at the end the result card does.
            bool shown = search != null && runner != null && runner.State == MissionState.Running;
            panel.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (search != null) search.Camera.Lens.enabled = shown;
            if (!shown) return;

            var film = search.Camera;
            picture.style.backgroundImage = Background.FromRenderTexture(film.Texture);
            cameraLine.text = SearchHudViewModel.CameraLine(film.Kit, film.Zoom, film.Range);
            keys.text = SearchHudViewModel.Keys(film.Kit);
            Guide(search, runner);
            panel.EnableInClassList("is-warning", search.TooClose);

            while (boxes.Count < search.People.Length)
            {
                var box = new VisualElement { pickingMode = PickingMode.Ignore };
                box.AddToClassList("person-box");
                picture.Add(box);
                boxes.Add(box);
            }
            for (int i = 0; i < boxes.Count; i++)
                Place(boxes[i], i < search.People.Length ? search.People[i] : null, search);
        }

        void Guide(SearchArea search, MissionRunner runner)
        {
            bool searching = runner.Current is ObjectiveDefinition o && o.Kind == ObjectiveKind.FindPeople;
            int place = searching ? search.NearestOpenPlace(search.Camera.transform.position) : -1;
            Vector3 from = search.Camera.transform.position, to = place >= 0 ? search.Places[place].Centre : from;
            guide.text = SearchHudViewModel.Guide(search.TooClose, search.SafeDistanceM, search.Seen != null ? search.Seen.Held : (float?)null,
                search.HoldSeconds, search.Hint != null, place >= 0 ? search.Places[place].Name : null,
                SearchOptics.Bearing(from, search.Camera.transform.rotation, to), Vector3.ProjectOnPlane(to - from, Vector3.up).magnitude);
        }

        static void Place(VisualElement box, MissingPerson person, SearchArea search)
        {
            bool seen = person != null && person == search.Seen, hint = person != null && person == search.Hint;
            box.style.display = seen || hint ? DisplayStyle.Flex : DisplayStyle.None;
            if (!seen && !hint) return;
            box.EnableInClassList("is-seen", seen);
            var points = person.Points.Select(p => search.Camera.Lens.WorldToViewportPoint(p.position)).ToArray();
            const float margin = .02f;
            float left = points.Min(p => p.x) - margin, right = points.Max(p => p.x) + margin;
            float top = 1f - points.Max(p => p.y) - margin * 1.6f, bottom = 1f - points.Min(p => p.y) + margin * 1.6f;
            box.style.left = Length.Percent(left * 100f);
            box.style.top = Length.Percent(top * 100f);
            box.style.width = Length.Percent((right - left) * 100f);
            box.style.height = Length.Percent((bottom - top) * 100f);
        }
    }
}
