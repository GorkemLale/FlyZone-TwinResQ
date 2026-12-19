using System.Linq;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class FirstFlightTests
    {
        [Test]
        public void PilotMapping_InvertsRollSoStickRightBanksRight()
        {
            PilotCommand cmd = PilotMapping.Map(0.6f, 1f, 0.25f, -0.5f, armed: true);

            Assert.That(cmd.Armed, Is.True);
            Assert.That(cmd.Throttle, Is.EqualTo(0.6f));
            Assert.That(cmd.Roll, Is.EqualTo(-1f), "Controller roll +Z banks left, so stick right must map to negative roll.");
            Assert.That(cmd.Pitch, Is.EqualTo(0.25f));
            Assert.That(cmd.Yaw, Is.EqualTo(-0.5f));
        }

        [Test]
        public void PilotMapping_StickRightProducesTorqueThatLowersTheRightSide()
        {
            var config = ScriptableObject.CreateInstance<DroneConfig>();
            try
            {
                PilotCommand cmd = PilotMapping.Map(0.6f, 1f, 0f, 0f, armed: true);
                var controller = new AngleModeController();
                Vector4 motors = controller.Step(cmd.Throttle, cmd.Roll, cmd.Pitch, cmd.Yaw,
                    Quaternion.identity, Vector3.zero, 0.01f, config);
                Vector4 thrust = motors * config.MotorMaxThrust;
                var (_, torque) = QuadForceModel.Evaluate(thrust, config);

                // Negative torque about +Z rotates +X (right side) downwards: a right bank.
                Assert.That(torque.z, Is.LessThan(0f));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void PilotMapping_DisarmedSendsNoSetpoints()
        {
            PilotCommand cmd = PilotMapping.Map(0.9f, 1f, 1f, 1f, armed: false);

            Assert.That(cmd.Armed, Is.False);
            Assert.That(new[] { cmd.Throttle, cmd.Roll, cmd.Pitch, cmd.Yaw }, Is.All.EqualTo(0f));
        }

        [Test]
        public void DronePilot_ResetReturnsToSpawnDisarmedAndAtRest()
        {
            var go = new GameObject("PilotTest");
            try
            {
                go.transform.SetPositionAndRotation(new Vector3(1f, 0.2f, 2f), Quaternion.Euler(0f, 30f, 0f));
                go.AddComponent<Rigidbody>();
                go.AddComponent<QuadBody>();
                var controller = go.AddComponent<FlightController>();
                go.AddComponent<FlightInput>();
                var pilot = go.AddComponent<DronePilot>();
                pilot.Init();

                controller.Armed = true;
                go.transform.SetPositionAndRotation(new Vector3(5f, 7f, -3f), Quaternion.Euler(20f, 0f, 10f));
                pilot.ResetToSpawn();

                Assert.That(controller.Armed, Is.False);
                Assert.That(go.transform.position, Is.EqualTo(new Vector3(1f, 0.2f, 2f)));
                Assert.That(Quaternion.Angle(go.transform.rotation, Quaternion.Euler(0f, 30f, 0f)), Is.LessThan(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void DronePrefabBuilder_BuildsWiredPrefabAndRebuildsSameStructure()
        {
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/_Project/Prefabs/ZD550_BuilderTest.prefab");
            try
            {
                GameObject first = DronePrefabBuilder.BuildAtPath(path);
                string guid = AssetDatabase.AssetPathToGUID(path);
                string[] firstNames = first.GetComponentsInChildren<Transform>().Select(t => t.name).ToArray();

                Assert.That(first.GetComponent<Rigidbody>(), Is.Not.Null);
                Assert.That(first.GetComponent<QuadBody>().Config, Is.Not.Null);
                Assert.That(first.GetComponent<FlightController>(), Is.Not.Null);
                Assert.That(first.GetComponent<DronePilot>(), Is.Not.Null);
                var input = new SerializedObject(first.GetComponent<FlightInput>());
                Assert.That(input.FindProperty("inputActions").objectReferenceValue, Is.Not.Null);
                Assert.That(input.FindProperty("calibration").objectReferenceValue, Is.Not.Null);
                DroneModelTests.AssertModelStructure(first);
                var audio = first.GetComponent<AudioSource>();
                Assert.That(first.GetComponent<MotorAudio>(), Is.Not.Null, "the drone sounds its motors (#97)");
                Assert.That(audio.spatialBlend, Is.EqualTo(1f), "as a 3D source");
                Assert.That(audio.playOnAwake, Is.False, "MotorAudio starts its own clip");

                GameObject second = DronePrefabBuilder.BuildAtPath(path);
                Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(guid));
                Assert.That(second.GetComponentsInChildren<Transform>().Select(t => t.name), Is.EqualTo(firstNames));
            }
            finally
            {
                AssetDatabase.DeleteAsset(path);
            }
        }
    }
}
