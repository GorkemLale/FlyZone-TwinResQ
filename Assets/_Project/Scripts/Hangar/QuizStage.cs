using FlyZone.Hangar.Stands;
using UnityEngine;

namespace FlyZone.Hangar.Cameras
{
    /// <summary>
    /// The part a quiz question is about (#201), turning beside it: a copy of its model from the garage's shelves, lit and
    /// filmed on its own, far under the garage, into a picture the quiz card shows.
    /// </summary>
    public sealed class QuizStage : MonoBehaviour
    {
        /// <summary>A layer nothing else uses: only this stage's camera and light see it.</summary>
        public const int Layer = 30;
        const int Size = 1024;
        const float TurnDegreesPerSecond = 24, ViewDegrees = 26, LookDown = 22, Fill = .98f;
        static readonly Vector3 Place = new Vector3(0, -300, 0);
        public static readonly Color Background = new Color(.24f, .3f, .35f); // light enough for a black carbon propeller

        [SerializeField] PartsWall wall;

        Camera film;
        Light key, rim;
        Transform turntable, shown;
        RenderTexture picture;

        public string ShownId { get; private set; }
        public RenderTexture Picture => picture;
        internal Transform Shown => shown;

        public void Configure(PartsWall parts) => wall = parts;

        void Make()
        {
            if (film) return;
            transform.position = Place;
            picture = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { name = "Quiz part", antiAliasing = 4 };
            film = new GameObject("Quiz Camera").AddComponent<Camera>();
            film.transform.SetParent(transform, false);
            film.cullingMask = 1 << Layer;
            film.clearFlags = CameraClearFlags.SolidColor;
            film.backgroundColor = Background;
            film.fieldOfView = ViewDegrees;
            film.nearClipPlane = .005f;
            film.farClipPlane = 20;
            film.targetTexture = picture;
            film.enabled = false;
            key = Lamp("Quiz Key Light", Quaternion.Euler(40, -35, 0), 1.4f, new Color(1, .97f, .92f));
            rim = Lamp("Quiz Rim Light", Quaternion.Euler(20, 150, 0), .9f, new Color(.75f, .85f, 1));
            turntable = new GameObject("Quiz Turntable").transform;
            turntable.SetParent(transform, false);
        }

        Light Lamp(string name, Quaternion turn, float intensity, Color color)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.rotation = turn;
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.color = color;
            light.cullingMask = 1 << Layer;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        /// <summary>Shows a part from the shelves; false if the garage has no model of it.</summary>
        public bool Show(string slot, string id)
        {
            if (id == ShownId && shown) return true;
            Clear();
            var source = wall ? wall.Find(slot, id) : null;
            if (!source || !source.Model) return false;
            Make();
            var copy = Instantiate(source.Model.gameObject, turntable, false);
            copy.name = id;
            copy.SetActive(true);
            shown = copy.transform;
            shown.localPosition = Vector3.zero;
            shown.localRotation = Quaternion.identity;
            shown.localScale = source.Model.lossyScale;
            foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            foreach (var hit in copy.GetComponentsInChildren<Collider>(true)) Remove(hit);
            // Its middle on the turntable, and the camera as far back as it needs to see all of it.
            var box = Bounds(copy);
            shown.position += turntable.position - box.center;
            float radius = Mathf.Max(box.extents.magnitude, .02f);
            float distance = radius / Mathf.Sin(ViewDegrees * Fill * .5f * Mathf.Deg2Rad);
            var turn = Quaternion.Euler(LookDown, 0, 0);
            film.transform.SetPositionAndRotation(turntable.position - turn * Vector3.forward * distance, turn);
            film.nearClipPlane = Mathf.Max(.005f, distance - radius * 2);
            film.farClipPlane = distance + radius * 2;
            turntable.localRotation = Quaternion.Euler(0, -30, 0);
            ShownId = id;
            film.enabled = key.enabled = rim.enabled = true;
            return true;
        }

        public void Clear()
        {
            if (shown) Remove(shown.gameObject);
            shown = null;
            ShownId = null;
            if (film) film.enabled = key.enabled = rim.enabled = false;
        }

        void Update()
        {
            if (shown) Turn(Time.unscaledDeltaTime);
        }

        internal void Turn(float seconds) => turntable.Rotate(0, TurnDegreesPerSecond * seconds, 0, Space.World);

        static Bounds Bounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one * .1f);
            var box = renderers[0].bounds;
            foreach (var r in renderers) box.Encapsulate(r.bounds);
            return box;
        }

        static void Remove(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else DestroyImmediate(o);
        }

        void OnDestroy()
        {
            Clear();
            if (picture) picture.Release();
        }
    }
}
