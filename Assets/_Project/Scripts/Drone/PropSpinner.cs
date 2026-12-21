using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>Turns the four propellers after their motors and fades their blades into a blur disc (<see cref="PropVisual"/>).</summary>
    [RequireComponent(typeof(QuadBody), typeof(FlightController))]
    public sealed class PropSpinner : MonoBehaviour
    {
        [SerializeField, Tooltip("Prop rotors in QuadForceModel order: 0 FR, 1 RL, 2 FL, 3 RR. Each spins about its local Y.")]
        private Transform[] rotors = new Transform[4];

        [SerializeField, Tooltip("Blade renderers per rotor, hidden while the blur disc shows (same order as rotors).")]
        private GameObject[] blades = new GameObject[4];

        [SerializeField, Tooltip("Blur disc per rotor, shown at speed (same order as rotors).")]
        private GameObject[] discs = new GameObject[4];

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private PropVisual[] _props = Props(false);
        private readonly float[] _shown = new float[4]; // how much of each disc is drawn now
        private MaterialPropertyBlock _block;
        private QuadBody _body;
        private FlightController _controller;

        internal Transform[] Rotors => rotors;
        internal GameObject[] Blades => blades;
        internal GameObject[] Discs => discs;

        /// <summary>Points the spinner at another set of rotors (the drone built on the bench, <see cref="BuiltDroneVisual"/>).</summary>
        /// <param name="propsOut">The propellers went on "props out": every one turns the other way.</param>
        public void Bind(Transform[] rotorSet, GameObject[] bladeSet, GameObject[] discSet, bool propsOut = false)
        {
            _props = Props(propsOut);
            PropsOut = propsOut;
            rotors = rotorSet ?? new Transform[4];
            blades = bladeSet ?? new GameObject[4];
            discs = discSet ?? new GameObject[4];
            System.Array.Clear(_shown, 0, _shown.Length);
        }

        /// <summary>True when every propeller turns the other way from PX4's quad X ("props out").</summary>
        internal bool PropsOut { get; private set; }

        private static PropVisual[] Props(bool propsOut) =>
            new[] { new PropVisual(0, propsOut), new PropVisual(1, propsOut), new PropVisual(2, propsOut), new PropVisual(3, propsOut) };

        private void Awake()
        {
            _body = GetComponent<QuadBody>();
            _controller = GetComponent<FlightController>();
        }

        private void Update()
        {
            for (int i = 0; i < 4; i++)
            {
                Turn(i, _body.MotorOutput(i), _controller.Armed, Time.deltaTime);
            }
        }

        internal void Turn(int i, float output, bool armed, float dt)
        {
            if (i >= rotors.Length || rotors[i] == null)
            {
                return;
            }

            var prop = _props[i];
            rotors[i].Rotate(0f, prop.Step(dt, output, armed), 0f, Space.Self);
            if (i < blades.Length && blades[i] != null && blades[i].activeSelf != prop.ShowBlades)
            {
                blades[i].SetActive(prop.ShowBlades);
            }

            if (i < discs.Length && discs[i] != null && !Mathf.Approximately(_shown[i], prop.Disc))
            {
                _shown[i] = prop.Disc;
                Fade(discs[i], prop.Disc);
            }
        }

        // The disc keeps its colour (the learner may have chosen one); only its opacity changes.
        private void Fade(GameObject disc, float shown)
        {
            if (disc.activeSelf != shown > 0f)
            {
                disc.SetActive(shown > 0f);
            }

            if (shown <= 0f)
            {
                return;
            }

            foreach (var part in disc.GetComponentsInChildren<Renderer>())
            {
                _block ??= new MaterialPropertyBlock();
                part.GetPropertyBlock(_block);
                var full = part.sharedMaterial.GetColor(BaseColor);
                var color = _block.HasColor(BaseColor) ? _block.GetColor(BaseColor) : full;
                color.a = full.a * shown;
                _block.SetColor(BaseColor, color);
                part.SetPropertyBlock(_block);
            }
        }
    }
}
