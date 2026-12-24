using System.Reflection;
using FlyZone.Drone;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class FlightControllerTests
    {
        [Test]
        public void DisarmingClearsHeldCommandsAndResetsControlHistory()
        {
            var drone = new GameObject("FlightController test");
            var config = ScriptableObject.CreateInstance<DroneConfig>();
            try
            {
                var flight = drone.AddComponent<FlightController>();
                var quad = drone.GetComponent<QuadBody>();
                using (var serialized = new SerializedObject(quad))
                {
                    serialized.FindProperty("config").objectReferenceValue = config;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                // Invoke only the controller callbacks, leaving Rigidbody physics idle in EditMode.
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(FlightController).GetMethod("Awake", flags).Invoke(flight, null);
                var tick = typeof(FlightController).GetMethod("FixedUpdate", flags);
                var commands = typeof(QuadBody).GetField("commands", flags);
                flight.Throttle = 0.5f;
                flight.Roll = 1f;
                flight.Armed = true;
                tick.Invoke(flight, null);
                var first = (Vector4)commands.GetValue(quad);
                Assert.That(first.x, Is.GreaterThan(first.y));

                flight.Armed = false;
                tick.Invoke(flight, null);
                Assert.That(commands.GetValue(quad), Is.EqualTo(Vector4.zero));

                flight.Armed = true;
                flight.Roll = 0f;
                tick.Invoke(flight, null);
                Assert.That(commands.GetValue(quad), Is.EqualTo(Vector4.one * 0.5f));

                // Standing on the ground, whatever it leans on: the motors idle alike.
                drone.GetComponent<Rigidbody>().rotation = Quaternion.Euler(4f, 0f, 3f);
                flight.Idle = true;
                flight.Throttle = 0.1f;
                tick.Invoke(flight, null);
                Assert.That(commands.GetValue(quad), Is.EqualTo(Vector4.one * 0.1f));
                flight.Idle = false;
                tick.Invoke(flight, null);
                Assert.That(commands.GetValue(quad), Is.Not.EqualTo(Vector4.one * 0.1f), "in the air it levels itself");
            }
            finally
            {
                Object.DestroyImmediate(drone);
                Object.DestroyImmediate(config);
            }
        }
    }
}
