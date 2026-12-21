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
        public void PropVisual_TurnsTheWayItsMotorDoesAndRestsOnTheGround()
        {
            float[] signs = { -1f, -1f, 1f, 1f }; // FR and RL counter-clockwise, FL and RR clockwise
            for (int i = 0; i < 4; i++)
            {
                Assert.That(PropVisual.SpinSign(i), Is.EqualTo(signs[i]));
                Assert.That(PropVisual.SpinSign(i, propsOut: true), Is.EqualTo(-signs[i]), "props out: the other way");
                Assert.That(Mathf.Sign(new PropVisual(i, true).Step(0.02f, 0.6f, true)), Is.EqualTo(-signs[i]));
                var prop = new PropVisual(i);
                Assert.That(prop.Step(0.02f, 0f, false), Is.EqualTo(0f));
                Assert.That((prop.Disc, prop.ShowBlades), Is.EqualTo((0f, true)), "switched off: plain blades");
                Assert.That(Mathf.Sign(prop.Step(0.02f, 0.6f, true)), Is.EqualTo(signs[i]));
            }
        }

        // Issue #152: the mixer takes a motor down to nothing while the drone tilts, and its propeller seemed to stop.
        [Test]
        public void PropVisual_NeverSeemsToStopWhileTheDroneIsArmed([Values(30, 60, 144)] int framesPerSecond)
        {
            var prop = new PropVisual(2);
            float dt = 1f / framesPerSecond;
            for (float t = 0f; t < 1f; t += dt)
            {
                prop.Step(dt, 0.4f, true);
            }

            var random = new System.Random(3);
            float output = 0.4f, before = prop.Speed;
            for (float t = 0f; t < 20f; t += dt)
            {
                if (random.NextDouble() < 6 * dt)
                {
                    output = new[] { 0f, 0.02f, 0.19f, 0.21f, 0.5f, 1f, float.NaN }[random.Next(7)];
                }

                float turned = prop.Step(dt, output, true);
                Assert.That(prop.ShowBlades, Is.False, "a still picture of the blades in the air");
                Assert.That(prop.Disc, Is.EqualTo(1f));
                Assert.That(prop.Speed, Is.GreaterThanOrEqualTo(PropVisual.IdleSpeed - 1e-3f));
                Assert.That(turned, Is.InRange(360f * PropVisual.MaxBladeTurnsPerSecond * dt * 0.99f, 90f).Or.EqualTo(PropVisual.MaxStepDegrees));
                Assert.That(Mathf.Abs(prop.Speed - before), Is.LessThan(1f - Mathf.Exp(-dt / PropVisual.SpinUpSeconds) + 1e-3f), "no jumps");
                before = prop.Speed;
            }
        }

        [Test]
        public void PropVisual_SpeedsUpWithThrustAndRunsOutAfterTheMotorsAreOff()
        {
            float Settled(float output)
            {
                var one = new PropVisual(3);
                for (int i = 0; i < 200; i++)
                {
                    one.Step(0.02f, output, true);
                }

                return one.Speed;
            }

            Assert.That(Settled(0f), Is.EqualTo(PropVisual.IdleSpeed).Within(1e-3f));
            Assert.That(Settled(0.36f), Is.EqualTo(0.6f).Within(1e-3f), "thrust grows with the square of the speed");
            Assert.That(Settled(1f), Is.EqualTo(1f).Within(1e-3f));

            var prop = new PropVisual(0);
            var discs = new System.Collections.Generic.List<float>();
            for (int i = 0; i < 30; i++)
            {
                prop.Step(0.02f, 0.5f, true);
                discs.Add(prop.Disc);
            }

            Assert.That(discs, Is.Ordered, "the disc fades in");
            Assert.That(discs.Any(d => d > 0f && d < 1f), Is.True);
            float last = float.MinValue, seconds = 0f;
            while (prop.Speed > 0f && seconds < 10f)
            {
                float turned = prop.Step(0.02f, 0f, false);
                Assert.That(turned, Is.LessThanOrEqualTo(0f).And.GreaterThanOrEqualTo(last), "slower and slower, never backwards");
                last = turned;
                seconds += 0.02f;
            }

            Assert.That(seconds, Is.InRange(1f, 4f));
            Assert.That(prop.ShowBlades, Is.True);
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
