using FlyZone.Core;
using FlyZone.Hangar.Bench;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.Hangar.Cameras
{
    /// <summary>
    /// Drives the bench view camera with <see cref="BenchOrbit"/>: right/middle-drag orbits around the drone,
    /// mouse wheel and +/- zoom within safe limits, and Home returns smoothly to the default bench framing.
    /// Never runs while another view, menu, UI panel or mounting step owns the input.
    /// </summary>
    public sealed class BenchOrbitCamera : MonoBehaviour
    {
        const float OrbitDegreesPerPixel = .28f;
        const float KeyZoomStepsPerSecond = 3.5f;
        const float PivotAboveTable = .18f;
        const float TableClearance = .08f;
        const float MinDroneClearance = .38f;
        const float MaxDroneClearance = .60f;
        const float MaxDistance = 2.80f;

        [SerializeField] CinemachineCamera benchView;
        [SerializeField] AssemblyBench bench;
        [SerializeField] Vector3 defaultPosition;
        [SerializeField] Quaternion defaultRotation = Quaternion.identity;

        HangarCameraController controller;
        CinemachineBrain brain;
        BenchOrbit orbit;
        bool dragging;

        internal BenchOrbit Orbit => orbit;

        public void Configure(CinemachineCamera view, AssemblyBench target, Vector3 homePosition, Quaternion homeRotation)
        {
            benchView = view;
            bench = target;
            defaultPosition = homePosition;
            defaultRotation = homeRotation;
        }

        internal void Attach(HangarCameraController cameras, CinemachineBrain cameraBrain)
        {
            controller = cameras;
            brain = cameraBrain;
            EnsureOrbit();
            UpdateClearance();
        }

        void OnEnable()
        {
            if (bench) bench.Changed += UpdateClearance;
        }

        void OnDisable()
        {
            dragging = false;
            if (bench) bench.Changed -= UpdateClearance;
        }

        void Update()
        {
            if (!benchView || !controller || !controller.isActiveAndEnabled) return;
            EnsureOrbit();

            if (!controller.AtBench)
            {
                dragging = false;
                if ((brain == null || !brain.IsBlending) && !orbit.IsAtDefault)
                {
                    orbit.SnapToDefault();
                    Apply();
                }
                return;
            }

            if ((controller.Busy != null && controller.Busy()) || !Menus.GameHasInput)
            {
                dragging = false;
                return;
            }

            ReadMouse();
            ReadKeyboard(Time.deltaTime);
            orbit.Tick(Time.deltaTime);
            Apply();
        }

        void ReadMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 at = mouse.position.ReadValue();
            bool covered = controller.Covered != null && controller.Covered(at);
            bool pressed = mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame;
            bool held = mouse.rightButton.isPressed || mouse.middleButton.isPressed;

            if (pressed && !covered) dragging = true;
            if (!held) dragging = false;

            if (dragging)
            {
                Vector2 delta = mouse.delta.ReadValue();
                if (delta.sqrMagnitude > 0f)
                    orbit.Orbit(delta.x * OrbitDegreesPerPixel, -delta.y * OrbitDegreesPerPixel);
            }

            if (!covered)
            {
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 1e-3f)
                    orbit.ZoomSteps(ScrollNotches(scrollY));
            }
        }

        void ReadKeyboard(float deltaTime)
        {
            var keys = Keyboard.current;
            if (keys == null) return;

            float zoom = (keys.equalsKey.isPressed || keys.numpadPlusKey.isPressed ? 1f : 0f)
                - (keys.minusKey.isPressed || keys.numpadMinusKey.isPressed ? 1f : 0f);
            if (zoom != 0f) orbit.ZoomSteps(zoom * KeyZoomStepsPerSecond * deltaTime);
            if (keys.homeKey.wasPressedThisFrame) orbit.Reset();
        }

        internal static float ScrollNotches(float scrollY) =>
            Mathf.Clamp(Mathf.Abs(scrollY) >= 20f ? scrollY / 120f : Mathf.Sign(scrollY) * Mathf.Min(1f, Mathf.Abs(scrollY) * .5f), -3f, 3f);

        void EnsureOrbit()
        {
            if (orbit != null) return;
            Vector3 origin = bench ? bench.transform.position : Vector3.zero;
            float tableY = origin.y + (bench ? bench.RestHeight : .75f);
            Vector3 pivot = new Vector3(origin.x, tableY + PivotAboveTable, origin.z);
            var room = new Bounds();
            room.SetMinMax(
                new Vector3(origin.x - 2.55f, tableY + TableClearance, origin.z - 3.90f),
                new Vector3(origin.x + 2.55f, origin.y + 2.40f, origin.z + .62f));
            orbit = new BenchOrbit(pivot, defaultPosition, defaultRotation,
                minDistance: .50f, maxDistance: MaxDistance,
                minPitch: -5f, maxPitch: 78f,
                minHeight: tableY + TableClearance, damping: 12f,
                roomBounds: room);
        }

        void UpdateClearance()
        {
            if (orbit == null || !bench || bench.Mounts == null) return;
            float radius = 0f;
            foreach (var m in bench.Mounts)
            {
                if (!m.Shows || !m.mount) continue;
                foreach (var r in m.mount.GetComponentsInChildren<Renderer>(false))
                {
                    var b = r.bounds;
                    Vector3 far = new Vector3(
                        Mathf.Max(Mathf.Abs(b.min.x - orbit.Pivot.x), Mathf.Abs(b.max.x - orbit.Pivot.x)),
                        Mathf.Max(Mathf.Abs(b.min.y - orbit.Pivot.y), Mathf.Abs(b.max.y - orbit.Pivot.y)),
                        Mathf.Max(Mathf.Abs(b.min.z - orbit.Pivot.z), Mathf.Abs(b.max.z - orbit.Pivot.z)));
                    radius = Mathf.Max(radius, far.magnitude);
                }
            }
            if (radius > 0f)
                orbit.SetMinDistance(Mathf.Clamp(radius + .10f, MinDroneClearance, MaxDroneClearance));
        }

        void Apply() => benchView.transform.SetPositionAndRotation(orbit.Position, orbit.Rotation);
    }
}
