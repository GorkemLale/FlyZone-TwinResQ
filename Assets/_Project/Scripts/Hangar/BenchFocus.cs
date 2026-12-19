using System.Collections.Generic;
using System.Linq;
using FlyZone.Hangar.Bench;
using Unity.Cinemachine;
using UnityEngine;

namespace FlyZone.Hangar.Cameras
{
    /// <summary>
    /// Parts are chosen at the stands, away from the bench, so the learner never saw them go on. When the camera
    /// comes back to the bench, it first frames the newest part up close while the new parts pop, then pulls back
    /// to the whole drone.
    /// </summary>
    public sealed class BenchFocus : MonoBehaviour
    {
        [SerializeField] HangarCameraController controller;
        [SerializeField] AssemblyBench bench;
        [SerializeField, Tooltip("The close-up camera, aimed at the newest part when the bench view opens.")]
        CinemachineCamera focusCamera;
        [SerializeField, Tooltip("The bench's normal view: the close-up looks from the same direction.")]
        CinemachineCamera benchView;
        [SerializeField] HangarCameraSettings settings;

        readonly BenchFocusQueue queue = new BenchFocusQueue();
        readonly List<Transform> popping = new List<Transform>();
        float holdUntil = -1f, popStart = -1f;

        public bool Focusing => focusCamera != null && focusCamera.Priority > 0;

        public void Configure(HangarCameraController cameras, AssemblyBench target, CinemachineCamera focus,
            CinemachineCamera view, HangarCameraSettings config)
        {
            controller = cameras;
            bench = target;
            focusCamera = focus;
            benchView = view;
            settings = config;
        }

        void OnEnable()
        {
            if (bench) bench.Installed += queue.Add;
            if (controller) controller.ViewChanged += OnView;
        }

        void OnDisable()
        {
            if (bench) bench.Installed -= queue.Add;
            if (controller) controller.ViewChanged -= OnView;
            Stop();
        }

        void OnView(Parts.PartDefinition _)
        {
            if (!controller.AtBench)
            {
                Stop();
                return;
            }

            var slots = queue.Take();
            if (slots.Length == 0 || focusCamera == null || benchView == null) return;
            Bounds? bounds = bench.PartBounds(slots[slots.Length - 1]);
            if (!(bounds is Bounds b)) return;

            Camera output = Camera.main;
            float aspect = output != null ? output.aspect : 16f / 9f;
            Quaternion rotation = benchView.transform.rotation;
            focusCamera.transform.SetPositionAndRotation(BenchFocusMath.Position(b, rotation, BenchFocusMath.Back), rotation);
            var lens = benchView.Lens;
            lens.OrthographicSize = BenchFocusMath.OrthoSize(b, rotation, aspect, settings.focusPadding, settings.focusMinSize,
                benchView.Lens.OrthographicSize);
            focusCamera.Lens = lens;
            focusCamera.Priority = 20;

            float blend = settings.blend.BlendTime;
            holdUntil = Time.time + blend + settings.focusSeconds;
            popStart = Time.time + blend;
            ResetPop();
            popping.AddRange(slots.SelectMany(bench.PartMounts));
        }

        void Update()
        {
            if (holdUntil < 0f) return;
            float pop = BenchFocusMath.PopScale(Time.time - popStart, settings.popSeconds, settings.popScale);
            foreach (var t in popping)
                if (t != null) t.localScale = Vector3.one * pop;
            if (Time.time >= holdUntil) Stop();
        }

        void Stop()
        {
            holdUntil = -1f;
            if (focusCamera != null) focusCamera.Priority = 0;
            ResetPop();
        }

        void ResetPop()
        {
            foreach (var t in popping)
                if (t != null) t.localScale = Vector3.one;
            popping.Clear();
        }
    }

    /// <summary>The slots installed since the bench was last shown, newest last, each once.</summary>
    public sealed class BenchFocusQueue
    {
        readonly List<string> slots = new List<string>();

        public void Add(string slot)
        {
            if (string.IsNullOrEmpty(slot)) return;
            slots.Remove(slot);
            slots.Add(slot);
        }

        public string[] Take()
        {
            var taken = slots.ToArray();
            slots.Clear();
            return taken;
        }
    }

    /// <summary>Plain maths for the bench close-up, covered by EditMode tests.</summary>
    public static class BenchFocusMath
    {
        /// <summary>How far behind the part the orthographic camera sits; only the near and far planes care.</summary>
        public const float Back = 3f;

        public static Vector3 Position(Bounds bounds, Quaternion rotation, float back) =>
            bounds.center - rotation * Vector3.forward * back;

        /// <summary>
        /// Orthographic size that fits the bounds, seen along <paramref name="rotation"/>, with padding; never below
        /// <paramref name="min"/> nor above <paramref name="max"/> (the whole-drone view).
        /// </summary>
        public static float OrthoSize(Bounds bounds, Quaternion rotation, float aspect, float padding, float min, float max)
        {
            Quaternion toView = Quaternion.Inverse(rotation);
            float halfX = 0f, halfY = 0f;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                Vector3 v = toView * Vector3.Scale(corner, bounds.extents);
                halfX = Mathf.Max(halfX, Mathf.Abs(v.x));
                halfY = Mathf.Max(halfY, Mathf.Abs(v.y));
            }

            float size = Mathf.Max(halfY, halfX / Mathf.Max(.1f, aspect)) * Mathf.Max(1f, padding);
            return Mathf.Clamp(size, min, Mathf.Max(min, max));
        }

        /// <summary>A quick swell and settle: 1 before and after, up to <paramref name="peak"/> halfway.</summary>
        public static float PopScale(float t, float seconds, float peak)
        {
            if (!(seconds > 0f) || t <= 0f || t >= seconds) return 1f;
            return 1f + (peak - 1f) * Mathf.Sin(t / seconds * Mathf.PI);
        }
    }
}
