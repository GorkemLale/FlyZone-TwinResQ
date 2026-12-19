using System.Linq;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Builds the flyable ZD550-class drone prefab: physics, controller, input, pilot glue and a
    /// code-built visual at real dimensions (<see cref="DroneModelSpec"/>), with empty sockets for parts the
    /// assembly bench adds later. Rebuilding overwrites the prefab in place (same GUID, same structure).
    /// </summary>
    public static class DronePrefabBuilder
    {
        public const string DefaultPrefabPath = "Assets/_Project/Prefabs/Drone/ZD550.prefab";
        public const string VisualName = "Visual";
        public const string FpvVisualName = "VisualFpv";
        public const string FrameName = "Frame";
        public const string BatteryName = "Battery";
        public const string FlightControllerName = "FlightController";
        public const string LandingGearName = "LandingGear";
        public const string SocketsName = "Sockets";
        public const string RotorName = "Rotor";
        public const string BladesName = "Blades";
        public const string DiscName = "BlurDisc";

        // Collision volumes (m): the rotor plane, and the frame plus landing gear down to the skids.
        // The centre of mass stays at the frame centre (QuadBody pins it), so these only shape contacts.
        internal static readonly Vector3 RotorColliderSize = new Vector3(
            DroneModelSpec.WheelbaseM / Mathf.Sqrt(2f) + DroneModelSpec.PropDiameterM, 0.07f,
            DroneModelSpec.WheelbaseM / Mathf.Sqrt(2f) + DroneModelSpec.PropDiameterM);
        internal static readonly Vector3 RotorColliderCenter = new Vector3(0f, 0.02f, 0f);
        internal static readonly Vector3 GearColliderSize = new Vector3(0.26f, DroneModelSpec.SkidBottomBelowCenterM - 0.025f, 0.32f);
        internal static readonly Vector3 GearColliderCenter = new Vector3(0f, -(DroneModelSpec.SkidBottomBelowCenterM + 0.025f) * 0.5f, 0f);

        [MenuItem("FlyZone/Build/Drone Prefab")]
        public static void Build()
        {
            BuildAtPath(DefaultPrefabPath);
        }

        internal static GameObject BuildAtPath(string prefabPath)
        {
            var config = AssetDatabase.LoadAssetAtPath<DroneConfig>(DefaultDroneConfigBuilder.DefaultAssetPath)
                ?? DefaultDroneConfigBuilder.BuildAtPath(DefaultDroneConfigBuilder.DefaultAssetPath);
            if (AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsBuilder.DefaultAssetPath) == null)
                InputActionsBuilder.BuildAtPath(InputActionsBuilder.DefaultAssetPath);
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsBuilder.DefaultAssetPath);
            var calibration = AssetDatabase.LoadAssetAtPath<InputCalibration>(DefaultInputCalibrationBuilder.DefaultAssetPath)
                ?? DefaultInputCalibrationBuilder.BuildAtPath(DefaultInputCalibrationBuilder.DefaultAssetPath);

            var root = new GameObject("ZD550");
            try
            {
                var body = root.AddComponent<Rigidbody>();
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.mass = config.TotalMass;

                var rotorCollider = root.AddComponent<BoxCollider>();
                rotorCollider.size = RotorColliderSize;
                rotorCollider.center = RotorColliderCenter;
                var gearCollider = root.AddComponent<BoxCollider>();
                gearCollider.size = GearColliderSize;
                gearCollider.center = GearColliderCenter;

                SetReference(root.AddComponent<QuadBody>(), "config", config);
                root.AddComponent<FlightController>();
                var input = root.AddComponent<FlightInput>();
                SetReference(input, "inputActions", actions);
                SetReference(input, "calibration", calibration);
                root.AddComponent<DronePilot>();
                root.AddComponent<FlightHelpOverlay>();
                AddMotorAudio(root);

                BuildVisual(root.transform, config.ArmLength);
                BuildFpvVisual(root.transform);
                BuildSockets(root.transform);
                WirePropSpinner(root);
                WireFrameSwitch(root, rotorCollider, gearCollider);

                EnsureFolder(prefabPath);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool success);
                if (!success) throw new System.InvalidOperationException($"Could not save prefab at {prefabPath}.");
                Debug.Log($"[FlyZone] Built drone prefab at {prefabPath}.");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void BuildVisual(Transform root, float armLength)
        {
            DroneModelAssets.BeginBuild();
            Mesh blade = DroneModelAssets.GetMesh("DR_Blade", () => LowPolyMeshes.Blade(22f, 9f));
            var visual = new GameObject(VisualName).transform;
            visual.SetParent(root, false);

            BuildFrame(visual);
            for (int i = 0; i < DroneModelSpec.MotorNames.Length; i++)
            {
                BuildArm(visual, i, armLength);
                BuildMotor(visual, i, armLength, blade);
            }

            BuildBattery(visual);
            BuildFlightController(visual);
            BuildLandingGear(visual);
        }

        static void BuildFrame(Transform visual)
        {
            var frame = Group(FrameName, visual, Vector3.zero);
            Vector2 plate = DroneModelSpec.CenterPlateSize;
            float t = DroneModelSpec.PlateThicknessM;
            float gap = DroneModelSpec.PlateHalfGapM;
            Box("TopPlate", frame, new Vector3(0f, gap + t * 0.5f, 0f), new Vector3(plate.x, t, plate.y), DroneModelAssets.Carbon);
            Box("BottomPlate", frame, new Vector3(0f, -gap - t * 0.5f, 0f), new Vector3(plate.x, t, plate.y), DroneModelAssets.Carbon);
            foreach (var (x, z, n) in new[] { (-1f, -1f, "SW"), (1f, -1f, "SE"), (-1f, 1f, "NW"), (1f, 1f, "NE") })
            {
                Cylinder($"Standoff_{n}", frame, new Vector3(x * 0.035f, 0f, z * 0.08f), new Vector3(0.006f, gap, 0.006f), DroneModelAssets.AnodizedRed);
            }
        }

        static void BuildArm(Transform visual, int index, float armLength)
        {
            string name = DroneModelSpec.MotorNames[index];
            Vector3 motor = DroneModelSpec.MotorPosition(index, armLength);
            var arm = Group($"Arm_{name}", visual, Vector3.zero);
            arm.localRotation = Quaternion.LookRotation(new Vector3(motor.x, 0f, motor.z).normalized, Vector3.up);

            float start = DroneModelSpec.ArmStartRadiusM;
            float d = DroneModelSpec.ArmTubeDiameterM;
            Tube("Tube", arm, new Vector3(0f, 0f, start), new Vector3(0f, 0f, armLength), d, DroneModelAssets.Carbon);
            Box("Hinge", arm, new Vector3(0f, 0f, DroneModelSpec.HingeRadiusM), new Vector3(0.03f, 0.026f, 0.034f), DroneModelAssets.AnodizedBlack);
            Tube("HingePin", arm, new Vector3(-0.017f, 0f, DroneModelSpec.HingeRadiusM), new Vector3(0.017f, 0f, DroneModelSpec.HingeRadiusM), 0.008f, DroneModelAssets.AnodizedRed);
            Box("MotorMount", arm, new Vector3(0f, DroneModelSpec.MotorMountTopM - 0.002f, armLength), new Vector3(0.046f, 0.004f, 0.046f), DroneModelAssets.Carbon);
            Box("TubeClamp", arm, new Vector3(0f, 0f, armLength - 0.008f), new Vector3(0.026f, 0.022f, 0.03f), DroneModelAssets.AnodizedBlack);
            Box("Esc", arm, new Vector3(0f, -d * 0.5f - DroneModelSpec.EscSize.y * 0.5f, DroneModelSpec.EscRadiusM), DroneModelSpec.EscSize, DroneModelAssets.EscWrap);
            Box("Wires", arm, new Vector3(0f, -d * 0.5f - 0.002f, (DroneModelSpec.EscRadiusM + armLength) * 0.5f), new Vector3(0.006f, 0.004f, armLength - DroneModelSpec.EscRadiusM - 0.03f), DroneModelAssets.Wire);

            // Orange on the front arms, white on the rear: the pilot reads the heading from the chase camera.
            bool front = motor.z > 0f;
            Tube("HeadingMarker", arm, new Vector3(0f, 0f, armLength - 0.075f), new Vector3(0f, 0f, armLength - 0.04f), d * 1.25f,
                front ? DroneModelAssets.FrontMarker : DroneModelAssets.RearMarker);
        }

        static void BuildMotor(Transform visual, int index, float armLength, Mesh blade)
        {
            string name = DroneModelSpec.MotorNames[index];
            var motor = Group($"Motor_{name}", visual, DroneModelSpec.MotorPosition(index, armLength));
            float dia = DroneModelSpec.MotorDiameterM;
            float baseY = DroneModelSpec.MotorMountTopM;
            Cylinder("Base", motor, new Vector3(0f, baseY + 0.004f, 0f), new Vector3(dia * 0.92f, 0.004f, dia * 0.92f), DroneModelAssets.MotorBase);
            Cylinder("Windings", motor, new Vector3(0f, baseY + 0.010f, 0f), new Vector3(dia * 0.84f, 0.002f, dia * 0.84f), DroneModelAssets.Copper);
            float bellBottom = baseY + 0.012f;
            float bellHeight = DroneModelSpec.MotorHeightM - 0.012f;
            Cylinder("Bell", motor, new Vector3(0f, bellBottom + bellHeight * 0.5f, 0f), new Vector3(dia, bellHeight * 0.5f, dia), DroneModelAssets.MotorBell);
            Cylinder("Cap", motor, new Vector3(0f, baseY + DroneModelSpec.MotorHeightM + 0.0015f, 0f), new Vector3(0.02f, 0.0015f, 0.02f), DroneModelAssets.AnodizedBlack);

            var rotor = Group(RotorName, motor, new Vector3(0f, DroneModelSpec.PropHeightM, 0f));
            float hub = DroneModelSpec.PropHubDiameterM;
            Cylinder("Hub", rotor, Vector3.zero, new Vector3(hub, 0.005f, hub), DroneModelAssets.PropCarbon);

            var blades = Group(BladesName, rotor, Vector3.zero);
            float radius = DroneModelSpec.PropDiameterM * 0.5f;
            float length = radius - hub * 0.5f;
            // The blade mesh suits a counter-clockwise rotor; mirror it for clockwise ones.
            float mirror = PropVisual.SpinSign(index) > 0f ? -1f : 1f;
            for (int b = 0; b < 2; b++)
            {
                var yaw = Quaternion.Euler(0f, b * 180f, 0f);
                Shape($"Blade_{b}", blade, blades, yaw * new Vector3(hub * 0.5f, 0f, 0f), yaw,
                    new Vector3(length, length, length * 1.5f * mirror), DroneModelAssets.PropCarbon);
            }

            GameObject disc = Cylinder(DiscName, rotor, Vector3.zero, new Vector3(radius * 2f, 0.0005f, radius * 2f), DroneModelAssets.PropDisc);
            disc.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            disc.SetActive(false);
        }

        static void BuildBattery(Transform visual)
        {
            Vector3 size = DroneModelSpec.BatterySize;
            float top = -DroneModelSpec.PlateHalfGapM - DroneModelSpec.PlateThicknessM;
            var battery = Group(BatteryName, visual, new Vector3(0f, top - size.y * 0.5f, 0f));
            Box("Pack", battery, Vector3.zero, size, DroneModelAssets.BatteryWrap);
            Box("Label", battery, Vector3.zero, new Vector3(size.x + 0.001f, size.y * 0.5f, size.z * 0.65f), DroneModelAssets.BatteryLabel);
            foreach (float z in new[] { -0.05f, 0.05f })
            {
                Box($"Strap_{(z < 0f ? "Rear" : "Front")}", battery, new Vector3(0f, 0.002f, z),
                    new Vector3(size.x + 0.004f, size.y + 0.008f, 0.02f), DroneModelAssets.Strap);
            }

            Tube("Lead_Pos", battery, new Vector3(0.012f, 0.02f, size.z * 0.5f), new Vector3(0.012f, 0.032f + 0.004f, size.z * 0.5f + 0.02f), 0.007f, DroneModelAssets.Wire);
            Tube("Lead_Neg", battery, new Vector3(-0.012f, 0.02f, size.z * 0.5f), new Vector3(-0.012f, 0.032f + 0.004f, size.z * 0.5f + 0.02f), 0.007f, DroneModelAssets.AnodizedBlack);
        }

        static void BuildFlightController(Transform visual)
        {
            float plateTop = DroneModelSpec.PlateHalfGapM + DroneModelSpec.PlateThicknessM;
            Vector3 size = DroneModelSpec.FlightControllerSize;
            var fc = Group(FlightControllerName, visual, new Vector3(0f, plateTop, 0.01f));
            Box("DamperFoam", fc, new Vector3(0f, 0.002f, 0f), new Vector3(size.x * 0.9f, 0.004f, size.z * 0.7f), DroneModelAssets.Foam);
            Box("Case", fc, new Vector3(0f, 0.004f + size.y * 0.5f, 0f), size, DroneModelAssets.FcCase);
            Box("Cover", fc, new Vector3(0f, 0.004f + size.y + 0.0005f, 0f), new Vector3(size.x * 0.92f, 0.001f, size.z * 0.94f), DroneModelAssets.FcTop);
            Box("Arrow", fc, new Vector3(0f, 0.004f + size.y + 0.0012f, 0.01f), new Vector3(0.005f, 0.0006f, 0.03f), DroneModelAssets.RearMarker);
        }

        static void BuildLandingGear(Transform visual)
        {
            var gear = Group(LandingGearName, visual, Vector3.zero);
            float bottomPlate = -DroneModelSpec.PlateHalfGapM - DroneModelSpec.PlateThicknessM;
            const float skidDia = 0.014f;
            float skidY = -DroneModelSpec.SkidBottomBelowCenterM + skidDia * 0.5f;
            foreach (float side in new[] { -1f, 1f })
            {
                string s = side < 0f ? "L" : "R";
                Box($"Mount_{s}", gear, new Vector3(side * 0.06f, bottomPlate - 0.006f, 0f), new Vector3(0.03f, 0.012f, 0.05f), DroneModelAssets.AnodizedBlack);
                Tube($"Leg_{s}_Front", gear, new Vector3(side * 0.06f, bottomPlate - 0.01f, 0.012f), new Vector3(side * 0.12f, skidY, 0.075f), 0.012f, DroneModelAssets.Carbon);
                Tube($"Leg_{s}_Rear", gear, new Vector3(side * 0.06f, bottomPlate - 0.01f, -0.012f), new Vector3(side * 0.12f, skidY, -0.075f), 0.012f, DroneModelAssets.Carbon);
                Tube($"Skid_{s}", gear, new Vector3(side * 0.12f, skidY, -0.16f), new Vector3(side * 0.12f, skidY, 0.16f), skidDia, DroneModelAssets.Carbon);
                Tube($"SkidFoam_{s}", gear, new Vector3(side * 0.12f, skidY, -0.12f), new Vector3(side * 0.12f, skidY, 0.12f), skidDia * 1.5f, DroneModelAssets.SkidFoam);
            }
        }

        // ---- 5-inch FPV visual (#101): TBS Source One V5 (SourceOneSpec), origin on the bottom plate's top face ----

        internal static float FpvMm(float mm) => mm * 0.001f;
        /// <summary>Lowest point of the FPV visual (the arms' underside) below the drone's origin.</summary>
        internal static float FpvBottomBelowCenterM => FpvMm(SourceOneSpec.DeckTop);
        internal static readonly Vector3 FpvRotorColliderSize = new Vector3(
            FpvMm(SourceOneSpec.Wheelbase) / Mathf.Sqrt(2f) + FpvPropDiameterM, 0.06f, FpvMm(SourceOneSpec.Wheelbase) / Mathf.Sqrt(2f) + FpvPropDiameterM);
        internal static readonly Vector3 FpvRotorColliderCenter = new Vector3(0f, 0.03f - FpvBottomBelowCenterM, 0f);
        internal static readonly Vector3 FpvBodyColliderSize = new Vector3(0.045f, 0.07f, 0.16f);
        internal static readonly Vector3 FpvBodyColliderCenter = new Vector3(0f, 0.035f - FpvBottomBelowCenterM, 0f);

        // Parts of the FPV build. Propeller: HQProp Ethix S5, 5 in three-blade (catalog hqprop-ethix-s5-5x4x3).
        // TODO(human): motor, battery, stack and camera sizes are visual approximations of a 2207 motor, a 1300 mAh
        // 6S pack, a 30.5 mm stack and a micro camera; replace from datasheets.
        internal const float FpvPropDiameterM = 5f * 0.0254f;
        static readonly float FpvMotorDiameterM = 0.028f, FpvMotorHeightM = 0.019f;
        static readonly Vector3 FpvBatterySize = new Vector3(0.035f, 0.038f, 0.075f);
        static readonly Vector3 FpvStackSize = new Vector3(0.036f, 0.016f, 0.036f);

        // Height above the origin of a millimetre height in the bench model (whose zero is the arms' underside).
        static float FpvY(float benchMm) => FpvMm(benchMm - SourceOneSpec.DeckTop);

        static void BuildFpvVisual(Transform root)
        {
            Mesh blade = DroneModelAssets.GetMesh("DR_Blade", () => LowPolyMeshes.Blade(22f, 9f));
            var visual = new GameObject(FpvVisualName).transform;
            visual.SetParent(root, false);
            var frame = Group(FrameName, visual, Vector3.zero);
            float reach = FpvMm(SourceOneSpec.Reach);
            for (int i = 0; i < DroneModelSpec.MotorNames.Length; i++)
            {
                string name = DroneModelSpec.MotorNames[i];
                Vector3 at = DroneModelSpec.MotorPosition(i, reach);
                var arm = Group($"Arm_{name}", frame, Vector3.zero);
                arm.localRotation = Quaternion.LookRotation(new Vector3(at.x, 0f, at.z).normalized, Vector3.up);
                float inner = 0.02f, outer = reach + FpvMm(SourceOneSpec.ArmTipBeyondMotor);
                Box("Arm", arm, new Vector3(0f, FpvY(SourceOneSpec.ArmThickness / 2), (inner + outer) * 0.5f),
                    new Vector3(FpvMm(SourceOneSpec.ArmWidth), FpvMm(SourceOneSpec.ArmThickness), outer - inner), DroneModelAssets.Carbon);
                Cylinder("MotorMount", arm, new Vector3(0f, FpvY(SourceOneSpec.ArmThickness / 2), reach),
                    new Vector3(FpvMm(SourceOneSpec.MotorPadDiameter), FpvMm(SourceOneSpec.ArmThickness) * 0.5f, FpvMm(SourceOneSpec.MotorPadDiameter)),
                    DroneModelAssets.Carbon);
                // Orange on the front arm tips, white on the rear: the pilot reads the heading from the chase camera.
                Box("HeadingMarker", arm, new Vector3(0f, FpvY(SourceOneSpec.ArmThickness) + 0.0005f, reach - 0.03f),
                    new Vector3(FpvMm(SourceOneSpec.ArmWidth) * 0.8f, 0.001f, 0.025f), at.z > 0f ? DroneModelAssets.FrontMarker : DroneModelAssets.RearMarker);
                BuildFpvMotor(visual, i, at, blade);
            }

            Box("BottomPlate", frame, new Vector3(0f, -FpvMm(SourceOneSpec.BottomPlate) * 0.5f, 0f),
                new Vector3(FpvMm(SourceOneSpec.PlateWidth), FpvMm(SourceOneSpec.BottomPlate), FpvMm(SourceOneSpec.PlateLength)), DroneModelAssets.Carbon);
            foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
            {
                // Bench front is -Z; flight front is +Z: the taller (30 mm) standoffs go to +Z here.
                float height = FpvMm(z > 0f ? SourceOneSpec.FrontStandoff : SourceOneSpec.RearStandoff);
                Cylinder("Standoff", frame, new Vector3(x * FpvMm(SourceOneSpec.StandoffX), height * 0.5f, z * FpvMm(SourceOneSpec.StandoffZ)),
                    new Vector3(FpvMm(SourceOneSpec.StandoffDiameter), height * 0.5f, FpvMm(SourceOneSpec.StandoffDiameter)), DroneModelAssets.AnodizedBlack);
            }
            float slope = SourceOneSpec.TopPlateSlope;
            float topMid = FpvMm((SourceOneSpec.FrontStandoff + SourceOneSpec.RearStandoff) * 0.5f + SourceOneSpec.TopPlate * 0.5f);
            var tilt = Quaternion.Euler(-slope, 0f, 0f); // front (+Z) up
            Part("TopPlate", PrimitiveType.Cube, frame, new Vector3(0f, topMid, 0f), tilt,
                new Vector3(FpvMm(SourceOneSpec.TopPlateWidth), FpvMm(SourceOneSpec.TopPlate), FpvMm(SourceOneSpec.TopPlateLength)), DroneModelAssets.Carbon);
            float camLength = FpvMm(SourceOneSpec.CameraPlateLength), camFront = -FpvMm(SourceOneSpec.CameraPlateFrontZ);
            float camHeight = FpvMm(SourceOneSpec.FrontStandoff) - 0.002f;
            foreach (float x in new[] { -1f, 1f })
                Box("CameraPlate", frame, new Vector3(x * FpvMm(SourceOneSpec.CameraWidth + SourceOneSpec.CameraPlate) * 0.5f, camHeight * 0.5f, camFront - camLength * 0.5f),
                    new Vector3(FpvMm(SourceOneSpec.CameraPlate), camHeight, camLength), DroneModelAssets.Carbon);

            // Electronics: a 4-in-1 ESC and flight controller stacked in the middle, the camera tilted up in its cage,
            // the battery strapped on the top plate, the receiver antennas out of the back.
            var stack = Group("Stack", visual, Vector3.zero);
            Box("Esc4in1", stack, new Vector3(0f, 0.004f, 0f), new Vector3(FpvStackSize.x, 0.006f, FpvStackSize.z), DroneModelAssets.EscWrap);
            Box("FlightController", stack, new Vector3(0f, 0.013f, 0f), new Vector3(FpvStackSize.x, 0.004f, FpvStackSize.z), DroneModelAssets.FcCase);
            foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
                Cylinder("Grommet", stack, new Vector3(x * 0.01525f, 0.008f, z * 0.01525f), new Vector3(0.005f, 0.008f, 0.005f), DroneModelAssets.Foam);
            var camera = Group("FpvCamera", visual, new Vector3(0f, 0.012f, camFront - 0.012f));
            camera.localRotation = Quaternion.Euler(-25f, 0f, 0f); // TODO(human): typical freestyle uptilt, not a Source One spec
            Box("Body", camera, Vector3.zero, new Vector3(FpvMm(SourceOneSpec.CameraWidth) - 0.001f, 0.019f, 0.018f), DroneModelAssets.AnodizedBlack);
            Cylinder("Lens", camera, new Vector3(0f, 0f, 0.012f), new Vector3(0.012f, 0.004f, 0.012f), DroneModelAssets.FcTop);
            camera.Find("Lens").localRotation = Quaternion.Euler(90f, 0f, 0f);
            var receiver = Group("Receiver", visual, new Vector3(0f, 0.004f, -0.045f));
            Box("Board", receiver, Vector3.zero, new Vector3(0.012f, 0.004f, 0.02f), DroneModelAssets.FcCase);
            foreach (float x in new[] { -1f, 1f })
                Tube($"Antenna_{(x < 0f ? "L" : "R")}", receiver, new Vector3(x * 0.004f, 0f, -0.01f), new Vector3(x * 0.03f, 0.03f, -0.07f), 0.003f, DroneModelAssets.Wire);

            var battery = Group(BatteryName, visual, new Vector3(0f, topMid + FpvMm(SourceOneSpec.TopPlate) * 0.5f + FpvBatterySize.y * 0.5f, -0.005f));
            battery.localRotation = tilt;
            Box("Pack", battery, Vector3.zero, FpvBatterySize, DroneModelAssets.BatteryWrap);
            Box("Label", battery, Vector3.zero, new Vector3(FpvBatterySize.x + 0.001f, FpvBatterySize.y * 0.5f, FpvBatterySize.z * 0.65f), DroneModelAssets.BatteryLabel);
            foreach (float z in new[] { -0.02f, 0.02f })
                Box($"Strap_{(z < 0f ? "Rear" : "Front")}", battery, new Vector3(0f, 0.001f, z),
                    new Vector3(FpvBatterySize.x + 0.003f, FpvBatterySize.y + 0.004f, 0.012f), DroneModelAssets.Strap);
            Tube("Lead_Pos", battery, new Vector3(0.006f, 0f, -FpvBatterySize.z * 0.5f), new Vector3(0.006f, -0.01f, -FpvBatterySize.z * 0.5f - 0.025f), 0.004f, DroneModelAssets.Wire);
            Tube("Lead_Neg", battery, new Vector3(-0.006f, 0f, -FpvBatterySize.z * 0.5f), new Vector3(-0.006f, -0.01f, -FpvBatterySize.z * 0.5f - 0.025f), 0.004f, DroneModelAssets.AnodizedBlack);
            visual.gameObject.SetActive(false);
        }

        static void BuildFpvMotor(Transform visual, int index, Vector3 at, Mesh blade)
        {
            string name = DroneModelSpec.MotorNames[index];
            var motor = Group($"Motor_{name}", visual, at);
            float dia = FpvMotorDiameterM, baseY = FpvY(SourceOneSpec.ArmTop);
            Cylinder("Base", motor, new Vector3(0f, baseY + 0.003f, 0f), new Vector3(dia * 0.92f, 0.003f, dia * 0.92f), DroneModelAssets.MotorBase);
            Cylinder("Windings", motor, new Vector3(0f, baseY + 0.0075f, 0f), new Vector3(dia * 0.84f, 0.0015f, dia * 0.84f), DroneModelAssets.Copper);
            float bellBottom = baseY + 0.009f, bellHeight = FpvMotorHeightM - 0.009f;
            Cylinder("Bell", motor, new Vector3(0f, bellBottom + bellHeight * 0.5f, 0f), new Vector3(dia, bellHeight * 0.5f, dia), DroneModelAssets.MotorBell);
            Cylinder("Cap", motor, new Vector3(0f, baseY + FpvMotorHeightM + 0.001f, 0f), new Vector3(0.012f, 0.001f, 0.012f), DroneModelAssets.AnodizedRed);

            var rotor = Group(RotorName, motor, new Vector3(0f, baseY + FpvMotorHeightM + 0.004f, 0f));
            const float hub = 0.014f;
            Cylinder("Hub", rotor, Vector3.zero, new Vector3(hub, 0.003f, hub), DroneModelAssets.PropCarbon);
            var blades = Group(BladesName, rotor, Vector3.zero);
            float radius = FpvPropDiameterM * 0.5f, length = radius - hub * 0.5f;
            float mirror = PropVisual.SpinSign(index) > 0f ? -1f : 1f;
            for (int b = 0; b < 3; b++)
            {
                var yaw = Quaternion.Euler(0f, b * 120f, 0f);
                Shape($"Blade_{b}", blade, blades, yaw * new Vector3(hub * 0.5f, 0f, 0f), yaw,
                    new Vector3(length, length, length * 1.8f * mirror), DroneModelAssets.PropCarbon);
            }
            GameObject disc = Cylinder(DiscName, rotor, Vector3.zero, new Vector3(radius * 2f, 0.0005f, radius * 2f), DroneModelAssets.PropDisc);
            disc.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            disc.SetActive(false);
        }

        static FrameVisualSwitch.Look LookOf(Transform visual, float bottom, Vector3 rotorSize, Vector3 rotorCentre, Vector3 bodySize, Vector3 bodyCentre)
        {
            int count = DroneModelSpec.MotorNames.Length;
            var look = new FrameVisualSwitch.Look
            {
                visual = visual.gameObject, rotors = new Transform[count], blades = new GameObject[count], discs = new GameObject[count],
                bottomBelowCenter = bottom, rotorColliderSize = rotorSize, rotorColliderCenter = rotorCentre,
                bodyColliderSize = bodySize, bodyColliderCenter = bodyCentre,
            };
            for (int i = 0; i < count; i++)
            {
                Transform rotor = visual.Find($"Motor_{DroneModelSpec.MotorNames[i]}/{RotorName}");
                look.rotors[i] = rotor;
                look.blades[i] = rotor.Find(BladesName).gameObject;
                look.discs[i] = rotor.Find(DiscName).gameObject;
            }
            return look;
        }

        static void WireFrameSwitch(GameObject root, BoxCollider rotorCollider, BoxCollider gearCollider)
        {
            var frameSwitch = root.AddComponent<FrameVisualSwitch>();
            var so = new SerializedObject(frameSwitch);
            void Set(string field, FrameVisualSwitch.Look look) => SceneBuilderUtility.FindRequiredProperty(so, field).boxedValue = look;
            Set("standard", LookOf(root.transform.Find(VisualName), DroneModelSpec.SkidBottomBelowCenterM,
                RotorColliderSize, RotorColliderCenter, GearColliderSize, GearColliderCenter));
            Set("fpv", LookOf(root.transform.Find(FpvVisualName), FpvBottomBelowCenterM,
                FpvRotorColliderSize, FpvRotorColliderCenter, FpvBodyColliderSize, FpvBodyColliderCenter));
            var ids = SceneBuilderUtility.FindRequiredProperty(so, "fpvFrameIds");
            var list = SourceOneSpec.FrameIds.OrderBy(id => id).ToArray();
            ids.arraySize = list.Length;
            for (int i = 0; i < list.Length; i++) ids.GetArrayElementAtIndex(i).stringValue = list[i];
            var colliders = SceneBuilderUtility.FindRequiredProperty(so, "colliders");
            colliders.arraySize = 2;
            colliders.GetArrayElementAtIndex(0).objectReferenceValue = rotorCollider;
            colliders.GetArrayElementAtIndex(1).objectReferenceValue = gearCollider;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A 3D source near the drone for the synthesised motor sound.</summary>
        static void AddMotorAudio(GameObject root)
        {
            var source = root.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = MotorAudioMinDistanceM;
            source.maxDistance = MotorAudioMaxDistanceM;
            source.dopplerLevel = 0.3f;
            root.AddComponent<MotorAudio>();
        }

        internal const float MotorAudioMinDistanceM = 3f;
        internal const float MotorAudioMaxDistanceM = 80f;

        static void BuildSockets(Transform root)
        {
            var sockets = Group(SocketsName, root, Vector3.zero);
            foreach (var (name, position) in DroneModelSpec.Sockets)
            {
                Group(name, sockets, position);
            }
        }

        static void WirePropSpinner(GameObject root)
        {
            var spinner = root.AddComponent<PropSpinner>();
            var so = new SerializedObject(spinner);
            SerializedProperty rotors = so.FindProperty("rotors");
            SerializedProperty blades = so.FindProperty("blades");
            SerializedProperty discs = so.FindProperty("discs");
            int count = DroneModelSpec.MotorNames.Length;
            rotors.arraySize = count;
            blades.arraySize = count;
            discs.arraySize = count;
            Transform visual = root.transform.Find(VisualName);
            for (int i = 0; i < count; i++)
            {
                Transform rotor = visual.Find($"Motor_{DroneModelSpec.MotorNames[i]}/{RotorName}");
                rotors.GetArrayElementAtIndex(i).objectReferenceValue = rotor;
                blades.GetArrayElementAtIndex(i).objectReferenceValue = rotor.Find(BladesName).gameObject;
                discs.GetArrayElementAtIndex(i).objectReferenceValue = rotor.Find(DiscName).gameObject;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Transform Group(string name, Transform parent, Vector3 localPosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            return t;
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, string material)
        {
            return Part(name, PrimitiveType.Cube, parent, pos, Quaternion.identity, size, material);
        }

        static GameObject Cylinder(string name, Transform parent, Vector3 pos, Vector3 scale, string material)
        {
            return Part(name, PrimitiveType.Cylinder, parent, pos, Quaternion.identity, scale, material);
        }

        /// <summary>A round tube from <paramref name="from"/> to <paramref name="to"/> (local space).</summary>
        static GameObject Tube(string name, Transform parent, Vector3 from, Vector3 to, float diameter, string material)
        {
            Vector3 dir = to - from;
            return Part(name, PrimitiveType.Cylinder, parent, (from + to) * 0.5f,
                Quaternion.FromToRotation(Vector3.up, dir.normalized), new Vector3(diameter, dir.magnitude * 0.5f, diameter), material);
        }

        static GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, string material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = DroneModelAssets.Get(material);
            return go;
        }

        static GameObject Shape(string name, Mesh mesh, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, string material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = DroneModelAssets.Get(material);
            return go;
        }

        static void SetReference(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SceneBuilderUtility.FindRequiredProperty(so, field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureFolder(string assetPath)
        {
            EnsureFolderPath(System.IO.Path.GetDirectoryName(assetPath).Replace('\\', '/'));
        }

        static void EnsureFolderPath(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolderPath(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
