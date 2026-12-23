using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FlyZone.Missions
{
    /// <summary>
    /// The drone's own camera in the search mission, shown as a picture on the screen. With a gimbal camera on the build it
    /// stays level and tilts with Q and E, and zooms with Z if its lens can; without one it is the FPV camera, fixed to the
    /// drone. It only looks: nothing here steers the drone.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class SearchCamera : MonoBehaviour
    {
        [SerializeField, Tooltip("The parts catalog, for what the build's camera can do.")] TextAsset catalogJson;

        [Header("Gimbal camera")]
        // TODO(human): the catalog's gimbal cameras publish no field of view we could read; this is a guess to tune.
        [SerializeField, Range(10f, 120f)] float gimbalFov = 45f;
        [SerializeField] Vector3 gimbalOffset = new Vector3(0f, -.14f, .16f);
        [SerializeField, Tooltip("Looking straight down is -90.")] float minTilt = -90f, maxTilt = 20f, startTilt = -30f;
        [SerializeField, Min(1f)] float tiltDegreesPerSecond = 45f;

        [Header("FPV camera (no gimbal)")]
        [SerializeField, Range(10f, 120f)] float fixedFov = 90f;
        [SerializeField] Vector3 fixedOffset = new Vector3(0f, .03f, .2f);
        [SerializeField, Tooltip("Upward tilt, the same as the flight view's.")] float fixedUptilt = 15f;

        static readonly Vector2Int Picture = new Vector2Int(960, 600);
        // In the air the picture starts past the drone's own camera and legs; close to the ground it has to start sooner, or
        // it would look into the ground.
        const float NearInTheAir = .25f, NearOnTheGround = .02f;
        readonly RaycastHit[] below = new RaycastHit[8];

        Camera lens;
        Transform drone;
        RenderTexture texture;
        InputAction tilt, zoom;
        Menus.GamePress zoomKey;
        readonly Menus.HeldButtons menuKeys = new Menus.HeldButtons();

        public SearchKit Kit { get; private set; }
        public float Tilt { get; private set; }
        public float Zoom { get; private set; } = 1f;
        public Camera Lens => lens ? lens : lens = GetComponent<Camera>();
        public float Aspect => (float)Picture.x / Picture.y;
        public float Fov => Kit.Gimbal ? SearchOptics.Zoomed(gimbalFov, Zoom) : fixedFov;
        public float Range => SearchOptics.Range(Fov);
        /// <summary>From higher above the ground than this the camera recognises nobody. A gimbal camera can look straight down.</summary>
        public float HighestUseful => Kit.Gimbal ? Range : SearchOptics.HighestAbove(Fov, fixedUptilt);
        public RenderTexture Texture => texture;

        public void Configure(TextAsset catalog) => catalogJson = catalog;

        /// <summary>Starts filming from the drone with the camera of the build.</summary>
        public void Begin(Transform carrier, IReadOnlyDictionary<string, string> build)
        {
            drone = carrier;
            Kit = ReadKit(build);
            if (texture == null && Application.isPlaying)
                texture = new RenderTexture(Picture.x, Picture.y, 24) { name = "Search camera", antiAliasing = 2 };
            Lens.targetTexture = texture;
            ResetView();
        }

        SearchKit ReadKit(IReadOnlyDictionary<string, string> build)
        {
            if (build == null || catalogJson == null) return new SearchKit(false, 1f, false);
            var parts = Catalog.Parse(catalogJson.text).Parts;
            Part Of(string slot) => build.TryGetValue(slot, out string id) ? parts.FirstOrDefault(p => p.Slot == slot && p.Id == id) : null;
            return SearchKit.From(Of("gimbalCamera"), Of("companionComputer"));
        }

        public void ResetView()
        {
            Tilt = startTilt;
            Zoom = 1f;
            Follow();
        }

        public void TiltBy(float degrees)
        {
            if (Kit.Gimbal) Tilt = Mathf.Clamp(Tilt + degrees, minTilt, maxTilt);
        }

        /// <summary>1×, 2×, 4×, as far as the lens goes, and back to 1×.</summary>
        public void NextZoom() => Zoom = Zoom * 2f <= Kit.MaxZoom ? Zoom * 2f : 1f;

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            tilt = new InputAction("Tilt camera", InputActionType.Value);
            tilt.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/q").With("Positive", "<Keyboard>/e");
            tilt.AddCompositeBinding("1DAxis").With("Negative", "<Gamepad>/dpad/down").With("Positive", "<Gamepad>/dpad/up");
            zoom = new InputAction("Zoom camera", InputActionType.Button);
            zoom.AddBinding("<Keyboard>/z");
            zoom.AddBinding("<Gamepad>/dpad/right");
            zoom.performed += _ => zoomKey.Record();
            tilt.Enable();
            zoom.Enable();
        }

        void OnDisable()
        {
            tilt?.Dispose();
            zoom?.Dispose();
            tilt = zoom = null;
        }

        void OnDestroy()
        {
            if (texture != null) texture.Release();
        }

        void LateUpdate()
        {
            if (zoomKey.Consume()) NextZoom();
            if (tilt != null)
            {
                bool blocked = false;
                foreach (var control in tilt.controls)
                    if (control is ButtonControl button)
                        blocked |= menuKeys.Blocked(button, button.isPressed, button.wasPressedThisFrame);
                if (Menus.GameHasInput && !blocked) TiltBy(tilt.ReadValue<float>() * tiltDegreesPerSecond * Time.deltaTime);
            }
            Follow();
        }

        internal void Follow()
        {
            if (drone == null) return;
            Lens.fieldOfView = Fov;
            Lens.aspect = Aspect;
            Quaternion attitude = drone.rotation;
            var offset = Kit.Gimbal ? gimbalOffset : fixedOffset;
            // The gimbal takes out roll and pitch and keeps only the heading; a fixed camera moves with the drone.
            Quaternion look = Kit.Gimbal
                ? Quaternion.LookRotation(Heading(attitude)) * Quaternion.Euler(-Tilt, 0f, 0f)
                : attitude * Quaternion.Euler(-fixedUptilt, 0f, 0f);
            transform.SetPositionAndRotation(drone.position + attitude * offset, look);
            Lens.nearClipPlane = Mathf.Clamp(RoomBelow() * .5f, NearOnTheGround, NearInTheAir);
        }

        float RoomBelow()
        {
            float room = 2f * NearInTheAir;
            int count = Physics.RaycastNonAlloc(transform.position, Vector3.down, below, room, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!below[i].collider.transform.IsChildOf(drone)) room = Mathf.Min(room, below[i].distance);
            return room;
        }

        static Vector3 Heading(Quaternion attitude)
        {
            var ahead = Vector3.ProjectOnPlane(attitude * Vector3.forward, Vector3.up);
            return ahead.sqrMagnitude > 1e-4f ? ahead.normalized : Vector3.forward;
        }
    }
}
