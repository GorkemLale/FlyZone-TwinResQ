using System;
using System.Linq;
using FlyZone.Core;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Shows the drone with the frame the Hangar build uses (#101): the ZD550-class visual on its landing gear, or
    /// the 5-inch FPV visual (flat carbon X, no landing gear) for the frames listed here. On an FPV frame it
    /// shrinks the contact boxes to the small frame, points the prop spinner at its rotors and lowers the drone by
    /// the landing-gear height it no longer has, so it starts resting on the pad. Visual and contacts only:
    /// mass, thrust and arm length come from the loadout (<see cref="LoadoutApplier"/>).
    /// Runs before <see cref="DronePilot"/> stores the spawn pose.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class FrameVisualSwitch : MonoBehaviour
    {
        [Serializable]
        public sealed class Look
        {
            public GameObject visual;
            public Transform[] rotors = new Transform[4];
            public GameObject[] blades = new GameObject[4];
            public GameObject[] discs = new GameObject[4];
            [Tooltip("Lowest point of the visual below the drone's origin (m): the skids, or the arms' underside.")]
            public float bottomBelowCenter;
            public Vector3 rotorColliderSize, rotorColliderCenter, bodyColliderSize, bodyColliderCenter;
        }

        [SerializeField] Look standard = new Look();
        [SerializeField] Look fpv = new Look();
        [SerializeField, Tooltip("Catalog ids of frames drawn with the FPV visual.")]
        string[] fpvFrameIds = Array.Empty<string>();
        [SerializeField, Tooltip("Rotor-plane and body contact boxes, in that order.")]
        BoxCollider[] colliders = new BoxCollider[2];

        /// <summary>True when the FPV visual shows.</summary>
        public bool ShowsFpv { get; private set; }

        internal string[] FpvFrameIds => fpvFrameIds;

        /// <summary>Whether a frame id is drawn with the FPV visual.</summary>
        public bool IsFpvFrame(string frameId) => frameId != null && fpvFrameIds.Contains(frameId);

        void Awake()
        {
            string frame = null;
            LoadoutSession.Current?.Build.TryGetValue("frame", out frame);
            Apply(IsFpvFrame(frame));
        }

        /// <summary>Switches the visual and the contact boxes; moves the drone when the switch changes its height.</summary>
        public void Apply(bool useFpv)
        {
            if (fpv.visual == null) useFpv = false;
            var from = ShowsFpv ? fpv : standard;
            var to = useFpv ? fpv : standard;
            ShowsFpv = useFpv;
            if (standard.visual != null) standard.visual.SetActive(!useFpv);
            if (fpv.visual != null) fpv.visual.SetActive(useFpv);
            if (colliders.Length > 0 && colliders[0] != null) { colliders[0].size = to.rotorColliderSize; colliders[0].center = to.rotorColliderCenter; }
            if (colliders.Length > 1 && colliders[1] != null) { colliders[1].size = to.bodyColliderSize; colliders[1].center = to.bodyColliderCenter; }
            var spinner = GetComponent<PropSpinner>();
            if (spinner != null) spinner.Bind(to.rotors, to.blades, to.discs);
            // Keep the lowest point where it was: the drone keeps standing on the pad.
            transform.position += transform.up * (to.bottomBelowCenter - from.bottomBelowCenter);
        }
    }
}
