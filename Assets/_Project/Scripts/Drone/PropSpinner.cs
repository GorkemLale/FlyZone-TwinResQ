using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>Spins the four prop visuals from motor output and swaps blades for a blur disc at speed.</summary>
    [RequireComponent(typeof(QuadBody), typeof(FlightController))]
    public sealed class PropSpinner : MonoBehaviour
    {
        [SerializeField, Tooltip("Prop rotors in QuadForceModel order: 0 FR, 1 RL, 2 FL, 3 RR. Each spins about its local Y.")]
        private Transform[] rotors = new Transform[4];

        [SerializeField, Tooltip("Blade renderers per rotor, hidden while the blur disc shows (same order as rotors).")]
        private GameObject[] blades = new GameObject[4];

        [SerializeField, Tooltip("Blur disc per rotor, shown at speed (same order as rotors).")]
        private GameObject[] discs = new GameObject[4];

        private QuadBody _body;
        private FlightController _controller;

        internal Transform[] Rotors => rotors;
        internal GameObject[] Blades => blades;
        internal GameObject[] Discs => discs;

        /// <summary>Points the spinner at another set of rotors (the visual of another frame, <see cref="FrameVisualSwitch"/>).</summary>
        public void Bind(Transform[] rotorSet, GameObject[] bladeSet, GameObject[] discSet)
        {
            rotors = rotorSet ?? new Transform[4];
            blades = bladeSet ?? new GameObject[4];
            discs = discSet ?? new GameObject[4];
        }

        private void Awake()
        {
            _body = GetComponent<QuadBody>();
            _controller = GetComponent<FlightController>();
        }

        private void Update()
        {
            int count = Mathf.Min(rotors.Length, 4);
            for (int i = 0; i < count; i++)
            {
                if (rotors[i] == null)
                {
                    continue;
                }

                var (degreesPerSecond, showDisc) = PropVisual.Evaluate(_body.MotorOutput(i), _controller.Armed, i);
                rotors[i].Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.Self);
                if (i < blades.Length && blades[i] != null && blades[i].activeSelf == showDisc)
                {
                    blades[i].SetActive(!showDisc);
                }

                if (i < discs.Length && discs[i] != null && discs[i].activeSelf != showDisc)
                {
                    discs[i].SetActive(showDisc);
                }
            }
        }
    }
}
