using UnityEngine;
using M = FlyZone.EditorTools.TrainingFieldAssets;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Builds TrainingField props from <see cref="TrainingFieldDressing"/> specs using Unity primitives
    /// (shared built-in meshes) and the generated low-poly meshes. Each prop's local origin is the centre
    /// of its footprint at <see cref="PropSpec.BaseY"/>.
    /// </summary>
    internal sealed class TrainingFieldPropBuilder
    {
        private readonly Mesh _cone;
        private readonly Mesh _prism;
        private readonly Mesh _rock;

        public TrainingFieldPropBuilder(Mesh cone, Mesh prism, Mesh rock)
        {
            _cone = cone;
            _prism = prism;
            _rock = rock;
        }

        public Mesh Rock => _rock;
        public Mesh Cone => _cone;

        public GameObject Build(PropSpec spec, Transform parent)
        {
            var root = new GameObject(spec.Name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(spec.Center.x, spec.BaseY, spec.Center.y);
            Transform t = root.transform;
            Vector2 s = spec.Size;
            float h = spec.Height;

            switch (spec.Kind)
            {
                case PropKind.House: House(t, s, h, spec.Variant); break;
                case PropKind.Warehouse: Warehouse(t, s, h); break;
                case PropKind.WaterTower: WaterTower(t, h); break;
                case PropKind.Rubble: RubblePile(t, s, h); break;
                case PropKind.Container: Container(t, s, spec.Variant); break;
                case PropKind.Truck: Truck(t, s); break;
                case PropKind.Car: Car(t, s); break;
                case PropKind.Tent: Tent(t, s, h); break;
                case PropKind.PilotStation: PilotStation(t, s); break;
                case PropKind.WindSock: WindSock(t, h); break;
                case PropKind.HeightMast: HeightMast(t, h); break;
                case PropKind.HoverBox: HoverBox(t, s); break;
                case PropKind.SlalomPole: SlalomPole(t, h, spec.Variant); break;
                case PropKind.SearchMarker: SearchMarker(t, s); break;
            }

            return root;
        }

        private void House(Transform t, Vector2 s, float h, int variant)
        {
            string[] walls = { M.PlasterWarm, M.PlasterCool, M.PlasterSand };
            string[] roofs = { M.RoofTerracotta, M.RoofSlate, M.RoofTerracotta };
            Box("Walls", t, new Vector3(0f, h * 0.5f, 0f), new Vector3(s.x, h, s.y), walls[variant % walls.Length]);
            // Ridge along x: the prism's ridge runs along its local z, so turn it 90°.
            Shape("Roof", _prism, t, new Vector3(0f, h, 0f), Quaternion.Euler(0f, 90f, 0f),
                new Vector3(s.y + 0.5f, 1.6f, s.x + 0.5f), roofs[variant % roofs.Length], collider: true);
            float front = -s.y * 0.5f - 0.03f;
            Box("Door", t, new Vector3(0f, 1.0f, front), new Vector3(1.0f, 2.0f, 0.06f), M.MetalDark, collider: false);
            Box("Window_L", t, new Vector3(-s.x * 0.3f, 1.75f, front), new Vector3(0.9f, 0.8f, 0.06f), M.Glass, collider: false);
            Box("Window_R", t, new Vector3(s.x * 0.3f, 1.75f, front), new Vector3(0.9f, 0.8f, 0.06f), M.Glass, collider: false);
        }

        private static void Warehouse(Transform t, Vector2 s, float h)
        {
            Box("Walls", t, new Vector3(0f, h * 0.5f, 0f), new Vector3(s.x, h, s.y), M.WarehouseWall);
            Box("Roof", t, new Vector3(0f, h + 0.1f, 0f), new Vector3(s.x + 0.3f, 0.2f, s.y + 0.3f), M.RoofSlate);
            float front = -s.y * 0.5f - 0.03f;
            Box("RollerDoor", t, new Vector3(-s.x * 0.2f, 1.7f, front), new Vector3(3.2f, 3.4f, 0.06f), M.MetalDark, collider: false);
            Box("SideDoor", t, new Vector3(s.x * 0.3f, 1.0f, front), new Vector3(1.0f, 2.0f, 0.06f), M.MetalDark, collider: false);
            Box("Stripe", t, new Vector3(0f, h - 0.4f, front), new Vector3(s.x, 0.25f, 0.06f), M.SafetyOrange, collider: false);
        }

        private void WaterTower(Transform t, float h)
        {
            const float legHeight = 7f;
            foreach (var (x, z, n) in new[] { (-1f, -1f, "SW"), (1f, -1f, "SE"), (-1f, 1f, "NW"), (1f, 1f, "NE") })
            {
                Cylinder("Leg_" + n, t, new Vector3(x, legHeight * 0.5f, z), new Vector3(0.24f, legHeight * 0.5f, 0.24f), M.Metal);
            }

            Box("Brace_X", t, new Vector3(0f, 3.5f, 0f), new Vector3(2.0f, 0.12f, 0.12f), M.Metal, collider: false);
            Box("Brace_Z", t, new Vector3(0f, 3.5f, 0f), new Vector3(0.12f, 0.12f, 2.0f), M.Metal, collider: false);
            Cylinder("Tank", t, new Vector3(0f, legHeight + 1.25f, 0f), new Vector3(3f, 1.25f, 3f), M.TankWhite);
            Shape("TankRoof", _cone, t, new Vector3(0f, legHeight + 2.5f, 0f), Quaternion.identity,
                new Vector3(3.2f, h - legHeight - 2.5f, 3.2f), M.RoofSlate, collider: true);
        }

        private void RubblePile(Transform t, Vector2 s, float h)
        {
            var random = new System.Random(TrainingFieldDressing.RubbleSeed);
            for (int i = 0; i < 14; i++)
            {
                var size = new Vector3(R(random, 0.6f, 2.0f), R(random, 0.15f, 0.4f), R(random, 0.5f, 1.4f));
                var pos = new Vector3(R(random, -s.x * 0.35f, s.x * 0.35f), R(random, 0.1f, h * 0.6f), R(random, -s.y * 0.35f, s.y * 0.35f));
                var rot = Quaternion.Euler(R(random, -35f, 35f), R(random, 0f, 360f), R(random, -35f, 35f));
                GameObject slab = Box($"Slab_{i:00}", t, pos, size, i % 3 == 0 ? M.RubbleDark : M.Rubble);
                slab.transform.localRotation = rot;
            }

            for (int i = 0; i < 6; i++)
            {
                float k = R(random, 0.5f, 1.1f);
                var pos = new Vector3(R(random, -s.x * 0.45f, s.x * 0.45f), k * 0.2f, R(random, -s.y * 0.45f, s.y * 0.45f));
                Shape($"Chunk_{i:00}", _rock, t, pos, Quaternion.Euler(0f, R(random, 0f, 360f), 0f),
                    new Vector3(k, k * 0.6f, k), M.RubbleDark, collider: false);
            }

            Box("WallStub_A", t, new Vector3(-s.x * 0.25f, 0.9f, s.y * 0.4f), new Vector3(2.4f, 1.8f, 0.25f), M.PlasterWarm);
            GameObject stub = Box("WallStub_B", t, new Vector3(s.x * 0.4f, 0.6f, 0f), new Vector3(0.25f, 1.2f, 2.0f), M.PlasterWarm);
            stub.transform.localRotation = Quaternion.Euler(0f, 0f, -8f);
        }

        private static void Container(Transform t, Vector2 s, int variant)
        {
            float h = TrainingFieldDressing.ContainerHeight;
            string mat = M.ContainerMaterials[variant % M.ContainerMaterials.Length];
            Box("Body", t, new Vector3(0f, h * 0.5f, 0f), new Vector3(s.x, h, s.y), mat);
            bool alongZ = s.y > s.x;
            Vector3 doorPos = alongZ ? new Vector3(0f, h * 0.5f, s.y * 0.5f + 0.02f) : new Vector3(s.x * 0.5f + 0.02f, h * 0.5f, 0f);
            Vector3 doorSize = alongZ ? new Vector3(s.x - 0.1f, h - 0.1f, 0.04f) : new Vector3(0.04f, h - 0.1f, s.y - 0.1f);
            Box("Doors", t, doorPos, doorSize, M.MetalDark, collider: false);
            Box("TopRail", t, new Vector3(0f, h - 0.02f, 0f), new Vector3(s.x + 0.04f, 0.08f, s.y + 0.04f), M.MetalDark, collider: false);
        }

        private static void Truck(Transform t, Vector2 s)
        {
            float halfL = s.y * 0.5f;
            Box("Chassis", t, new Vector3(0f, 0.6f, 0f), new Vector3(2.2f, 0.4f, s.y - 0.2f), M.MetalDark);
            Box("Cab", t, new Vector3(0f, 1.65f, -halfL + 0.95f), new Vector3(2.4f, 1.7f, 1.8f), M.VehicleWhite);
            Box("Windshield", t, new Vector3(0f, 2.0f, -halfL + 0.03f), new Vector3(2.1f, 0.8f, 0.06f), M.Glass, collider: false);
            Box("LightBar", t, new Vector3(0f, 2.58f, -halfL + 0.95f), new Vector3(1.4f, 0.16f, 0.3f), M.SafetyOrange, collider: false);
            Box("CargoBox", t, new Vector3(0f, 1.85f, halfL - 2.25f), new Vector3(2.5f, 2.1f, 4.4f), M.VehicleWhite);
            Box("Stripe", t, new Vector3(0f, 1.45f, halfL - 2.25f), new Vector3(2.54f, 0.32f, 4.44f), M.SafetyOrange, collider: false);
            Wheels(t, 1.15f, new[] { -halfL + 1.1f, halfL - 1.3f }, 0.9f, 0.3f);
        }

        private static void Car(Transform t, Vector2 s)
        {
            Box("Body", t, new Vector3(0f, 0.6f, 0f), new Vector3(s.x, 0.6f, s.y), M.VehicleBlue);
            Box("Cabin", t, new Vector3(0f, 1.18f, 0.2f), new Vector3(s.x - 0.2f, 0.56f, s.y * 0.5f), M.Glass);
            Wheels(t, s.x * 0.5f, new[] { -s.y * 0.32f, s.y * 0.32f }, 0.64f, 0.22f);
        }

        private static void Wheels(Transform t, float halfTrack, float[] axlesZ, float diameter, float width)
        {
            int i = 0;
            foreach (float z in axlesZ)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    GameObject wheel = Cylinder($"Wheel_{i++}", t, new Vector3(side * halfTrack, diameter * 0.5f, z),
                        new Vector3(diameter, width * 0.5f, diameter), M.Rubber, collider: false);
                    wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
            }
        }

        private void Tent(Transform t, Vector2 s, float h)
        {
            Shape("Canvas", _prism, t, Vector3.zero, Quaternion.identity, new Vector3(s.x, h, s.y), M.SafetyOrange, collider: true);
            Box("Entrance", t, new Vector3(0f, 0.7f, -s.y * 0.5f - 0.02f), new Vector3(1.0f, 1.4f, 0.04f), M.MetalDark, collider: false);
        }

        private static void PilotStation(Transform t, Vector2 s)
        {
            Outline(t, s.x - 0.1f, 0.12f, M.PaintWhite);
            const float legH = 2.5f;
            foreach (var (x, z, n) in new[] { (-1.3f, -1.3f, "SW"), (1.3f, -1.3f, "SE"), (-1.3f, 1.3f, "NW"), (1.3f, 1.3f, "NE") })
            {
                Cylinder("Leg_" + n, t, new Vector3(x, legH * 0.5f, z), new Vector3(0.07f, legH * 0.5f, 0.07f), M.Metal);
            }

            Box("Canopy", t, new Vector3(0f, legH + 0.06f, 0f), new Vector3(3f, 0.12f, 3f), M.CanopyBlue);

            // The desk faces the gate loop (north-east).
            var desk = new GameObject("Desk").transform;
            desk.SetParent(t, false);
            desk.localRotation = Quaternion.Euler(0f, 45f, 0f);
            Box("Table", desk, new Vector3(0f, 0.37f, 0.3f), new Vector3(1.6f, 0.74f, 0.7f), M.MetalDark);
            Box("GroundStation", desk, new Vector3(0f, 0.76f, 0.3f), new Vector3(0.45f, 0.03f, 0.32f), M.Rubber, collider: false);
            GameObject screen = Box("Screen", desk, new Vector3(0f, 0.9f, 0.45f), new Vector3(0.45f, 0.3f, 0.02f), M.Glass, collider: false);
            screen.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
            Box("Case", desk, new Vector3(0.55f, 0.85f, 0.3f), new Vector3(0.4f, 0.18f, 0.3f), M.SafetyOrange, collider: false);
        }

        private void WindSock(Transform t, float h)
        {
            Cylinder("Pole", t, new Vector3(0f, h * 0.5f, 0f), new Vector3(0.1f, h * 0.5f, 0.1f), M.PaintWhite);
            // The cone's apex is its local +y: roll it onto +x, then yaw downwind.
            Quaternion downwind = Quaternion.Euler(0f, -25f, -90f);
            Vector3 mount = new Vector3(0.05f, h - 0.35f, 0f);
            Shape("Sock", _cone, t, mount, downwind, new Vector3(0.6f, 1.7f, 0.6f), M.SafetyOrange, collider: false);
            Shape("Band", _cone, t, mount + downwind * new Vector3(0f, 0.6f, 0f), downwind,
                new Vector3(0.46f, 0.25f, 0.46f), M.PaintWhite, collider: false);
        }

        private static void HeightMast(Transform t, float h)
        {
            // One-metre bands so the learner can read altitude against the mast.
            int bands = Mathf.RoundToInt(h);
            for (int i = 0; i < bands; i++)
            {
                Cylinder($"Band_{i + 1}m", t, new Vector3(0f, i + 0.5f, 0f), new Vector3(0.25f, 0.5f, 0.25f),
                    i % 2 == 0 ? M.SignalRed : M.PaintWhite, collider: i == 0);
            }
        }

        private void HoverBox(Transform t, Vector2 s)
        {
            const float side = 4f;
            Outline(t, side, 0.12f, M.PaintWhite);
            Mark("Cross_X", t, Vector3.zero, new Vector3(1.0f, 0f, 0.12f), M.PaintWhite);
            Mark("Cross_Z", t, Vector3.zero, new Vector3(0.12f, 0f, 1.0f), M.PaintWhite);
            float c = s.x * 0.5f - 0.2f;
            foreach (var (x, z, n) in new[] { (-c, -c, "SW"), (c, -c, "SE"), (-c, c, "NW"), (c, c, "NE") })
            {
                TrafficCone("Cone_" + n, t, new Vector3(x, 0f, z));
            }
        }

        private void TrafficCone(string name, Transform parent, Vector3 position)
        {
            var cone = new GameObject(name).transform;
            cone.SetParent(parent, false);
            cone.localPosition = position;
            Box("Base", cone, new Vector3(0f, 0.02f, 0f), new Vector3(0.4f, 0.04f, 0.4f), M.SafetyOrange, collider: false);
            Shape("Body", _cone, cone, new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(0.32f, 0.6f, 0.32f), M.SafetyOrange, collider: false);
            Shape("Band", _cone, cone, new Vector3(0f, 0.3f, 0f), Quaternion.identity, new Vector3(0.18f, 0.12f, 0.18f), M.PaintWhite, collider: false);
        }

        private static void SlalomPole(Transform t, float h, int variant)
        {
            Cylinder("Base", t, new Vector3(0f, 0.04f, 0f), new Vector3(0.5f, 0.04f, 0.5f), M.Rubber, collider: false);
            Cylinder("Pole", t, new Vector3(0f, h * 0.5f, 0f), new Vector3(0.2f, h * 0.5f, 0.2f),
                variant == 0 ? M.SafetyOrange : M.GateBlue);
            Cylinder("Cap", t, new Vector3(0f, h - 0.1f, 0f), new Vector3(0.22f, 0.1f, 0.22f), M.PaintWhite, collider: false);
        }

        private static void SearchMarker(Transform t, Vector2 s)
        {
            float bar = s.x * 0.95f;
            GameObject a = Mark("Bar_A", t, Vector3.zero, new Vector3(bar, 0f, 0.4f), M.SafetyOrange);
            a.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            GameObject b = Mark("Bar_B", t, Vector3.zero, new Vector3(bar, 0f, 0.4f), M.SafetyOrange);
            b.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
        }

        private static void Outline(Transform t, float side, float width, string material)
        {
            float half = side * 0.5f - width * 0.5f;
            Mark("Line_S", t, new Vector3(0f, 0f, -half), new Vector3(side, 0f, width), material);
            Mark("Line_N", t, new Vector3(0f, 0f, half), new Vector3(side, 0f, width), material);
            Mark("Line_W", t, new Vector3(-half, 0f, 0f), new Vector3(width, 0f, side - width * 2f), material);
            Mark("Line_E", t, new Vector3(half, 0f, 0f), new Vector3(width, 0f, side - width * 2f), material);
        }

        /// <summary>A painted ground marking 1 cm thick whose top sits at <see cref="TrainingFieldDressing.MarkingTopY"/>.</summary>
        internal static GameObject Mark(string name, Transform parent, Vector3 position, Vector3 size, string material)
        {
            const float thickness = 0.01f;
            position.y = TrainingFieldDressing.MarkingTopY - thickness * 0.5f;
            size.y = thickness;
            return Box(name, parent, position, size, material, collider: false);
        }

        internal static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, string material, bool collider = true)
        {
            return Primitive(PrimitiveType.Cube, name, parent, position, size, material, collider);
        }

        internal static GameObject Cylinder(string name, Transform parent, Vector3 position, Vector3 scale, string material, bool collider = true)
        {
            return Primitive(PrimitiveType.Cylinder, name, parent, position, scale, material, collider);
        }

        internal static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale,
            string material, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!collider)
            {
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }

            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = M.Get(material);
            return go;
        }

        internal static GameObject Shape(string name, Mesh mesh, Transform parent, Vector3 position, Quaternion rotation,
            Vector3 scale, string material, bool collider, Mesh colliderMesh = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = M.Get(material);
            if (collider)
            {
                var meshCollider = go.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = colliderMesh != null ? colliderMesh : mesh;
                meshCollider.convex = true;
            }

            return go;
        }

        private static float R(System.Random random, float min, float max)
        {
            return TrainingFieldDressing.Range(random, min, max);
        }
    }
}
