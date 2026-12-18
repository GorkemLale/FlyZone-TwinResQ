using System.Linq;
using FlyZone.Drone;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class DroneModelTests
    {
        /// <summary>Shared structure check for a built drone prefab (also used by the prefab builder test).</summary>
        internal static void AssertModelStructure(GameObject prefab)
        {
            Transform visual = prefab.transform.Find(DronePrefabBuilder.VisualName);
            Assert.That(visual, Is.Not.Null);
            foreach (string part in new[]
                     {
                         DronePrefabBuilder.FrameName, DronePrefabBuilder.BatteryName,
                         DronePrefabBuilder.FlightControllerName, DronePrefabBuilder.LandingGearName,
                     })
            {
                Assert.That(visual.Find(part), Is.Not.Null, $"Missing {part}.");
            }

            foreach (string m in DroneModelSpec.MotorNames)
            {
                Assert.That(visual.Find($"Arm_{m}/Tube"), Is.Not.Null, $"Missing arm {m}.");
                Assert.That(visual.Find($"Arm_{m}/Esc"), Is.Not.Null, $"Missing ESC {m}.");
                Transform rotor = visual.Find($"Motor_{m}/{DronePrefabBuilder.RotorName}");
                Assert.That(rotor, Is.Not.Null, $"Missing rotor {m}.");
                Assert.That(rotor.Find(DronePrefabBuilder.BladesName).childCount, Is.EqualTo(2), $"Prop {m} has two blades.");
                Assert.That(rotor.Find(DronePrefabBuilder.DiscName).gameObject.activeSelf, Is.False);
            }

            Transform sockets = prefab.transform.Find(DronePrefabBuilder.SocketsName);
            Assert.That(sockets, Is.Not.Null);
            foreach (var (name, _) in DroneModelSpec.Sockets)
            {
                Assert.That(sockets.Find(name), Is.Not.Null, $"Missing {name}.");
            }

            Assert.That(prefab.GetComponentsInChildren<Collider>().Length, Is.EqualTo(2), "Only the two root boxes collide.");

            var spinner = prefab.GetComponent<PropSpinner>();
            Assert.That(spinner, Is.Not.Null);
            Assert.That(spinner.Rotors.Length, Is.EqualTo(4));
            Assert.That(spinner.Rotors.All(r => r != null) && spinner.Blades.All(b => b != null) && spinner.Discs.All(d => d != null), Is.True);
            Assert.That(spinner.Rotors[2].parent.name, Is.EqualTo("Motor_FL"), "Rotors follow QuadForceModel order.");
        }

        [Test]
        public void Spec_MatchesConfigAndSourcedDimensions()
        {
            Assert.That(DroneModelSpec.MotorRadiusM, Is.EqualTo(DroneConfig.DefaultArmLengthM).Within(1e-4f),
                "Model motor radius and flight-model arm length must agree.");
            Assert.That(DroneModelSpec.PropDiameterM, Is.EqualTo(0.3556f).Within(1e-4f));
            Assert.That(DroneModelSpec.BatterySize, Is.EqualTo(new Vector3(0.070f, 0.063f, 0.186f)));
            Assert.That(DroneModelSpec.FlightControllerSize, Is.EqualTo(new Vector3(0.044f, 0.0124f, 0.0848f)));
            Assert.That(DroneModelSpec.MotorDiameterM, Is.EqualTo(0.0418f));

            // Props on neighbouring motors must not overlap: motor spacing on a side > prop diameter.
            float side = Vector3.Distance(DroneModelSpec.MotorPosition(0, DroneModelSpec.MotorRadiusM),
                DroneModelSpec.MotorPosition(2, DroneModelSpec.MotorRadiusM));
            Assert.That(side, Is.GreaterThan(DroneModelSpec.PropDiameterM));

            // The stack above the skids fits the listed 260 mm landing-gear height.
            float top = DroneModelSpec.PlateHalfGapM + DroneModelSpec.PlateThicknessM + 0.004f + DroneModelSpec.FlightControllerSize.y;
            Assert.That(top + DroneModelSpec.SkidBottomBelowCenterM, Is.LessThanOrEqualTo(DroneModelSpec.LandingGearHeightM));

            // Spawn: skids just above the pad.
            Assert.That(TrainingFieldLayout.DroneSpawnHeight - DroneModelSpec.SkidBottomBelowCenterM,
                Is.InRange(TrainingFieldLayout.LandingPadHeight, TrainingFieldLayout.LandingPadHeight + 0.02f));
        }

        [Test]
        public void MotorPositions_FollowQuadXOrder()
        {
            Vector3 fr = DroneModelSpec.MotorPosition(0, 1f);
            Vector3 rl = DroneModelSpec.MotorPosition(1, 1f);
            Vector3 fl = DroneModelSpec.MotorPosition(2, 1f);
            Vector3 rr = DroneModelSpec.MotorPosition(3, 1f);
            Assert.That(fr.x > 0f && fr.z > 0f, Is.True);
            Assert.That(rl.x < 0f && rl.z < 0f, Is.True);
            Assert.That(fl.x < 0f && fl.z > 0f, Is.True);
            Assert.That(rr.x > 0f && rr.z < 0f, Is.True);
            Assert.That(fr.magnitude, Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void PropVisual_DirectionThresholdAndIdle()
        {
            Assert.That(PropVisual.SpinSign(0), Is.EqualTo(-1f), "FR is CCW.");
            Assert.That(PropVisual.SpinSign(1), Is.EqualTo(-1f), "RL is CCW.");
            Assert.That(PropVisual.SpinSign(2), Is.EqualTo(1f), "FL is CW.");
            Assert.That(PropVisual.SpinSign(3), Is.EqualTo(1f), "RR is CW.");

            Assert.That(PropVisual.Evaluate(0f, false, 0), Is.EqualTo((0f, false)));
            var idle = PropVisual.Evaluate(0f, true, 2);
            Assert.That(idle.DegreesPerSecond, Is.GreaterThan(0f), "Armed props idle-spin.");
            Assert.That(idle.ShowDisc, Is.False);

            var slow = PropVisual.Evaluate(PropVisual.DiscThreshold * 0.5f, false, 0);
            Assert.That(slow.ShowDisc, Is.False);
            Assert.That(slow.DegreesPerSecond, Is.LessThan(0f));

            var hover = PropVisual.Evaluate(0.6f, true, 3);
            Assert.That(hover.ShowDisc, Is.True);
            Assert.That(hover.DegreesPerSecond, Is.GreaterThan(PropVisual.MaxBladeTurnsPerSecond * 360f));
            Assert.That(PropVisual.Evaluate(1f, true, 3).DegreesPerSecond,
                Is.EqualTo(PropVisual.MaxDiscTurnsPerSecond * 360f).Within(1e-3f));
            Assert.That(PropVisual.Evaluate(float.NaN, false, 0), Is.EqualTo((0f, false)));
        }

        [Test]
        public void Blade_IsPitchedWithLeadingEdgeUpAndOutwardNormals()
        {
            Mesh blade = LowPolyMeshes.Blade(22f, 9f);
            try
            {
                Bounds b = blade.bounds;
                Assert.That(b.min.x, Is.EqualTo(0f).Within(1e-4f));
                Assert.That(b.max.x, Is.EqualTo(1f).Within(1e-4f));

                // Near the root, the leading edge (+z) sits above the trailing edge (-z).
                Vector3[] v = blade.vertices;
                Vector3 leading = v.Where(p => p.x < 0.13f && p.x > 0.11f).OrderByDescending(p => p.z).First();
                Vector3 trailing = v.Where(p => p.x < 0.13f && p.x > 0.11f).OrderBy(p => p.z).First();
                Assert.That(leading.y, Is.GreaterThan(trailing.y));

                int[] t = blade.triangles;
                Vector3[] n = blade.normals;
                Assert.That(t.Length % 3, Is.EqualTo(0));
                Assert.That(n.All(x => x.sqrMagnitude > 0.5f), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(blade);
            }
        }
    }
}
