using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public sealed class MotorWireTests
    {
        readonly List<Object> created = new List<Object>();
        AssemblyBench bench;
        Transform drone;
        Mesh baked;

        [SetUp]
        public void SetUp()
        {
            bench = BenchFixture.Create(created);
            drone = bench.Mounts[0].mount.parent;
            baked = new Mesh();
            created.Add(baked);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o) Object.DestroyImmediate(o);
            created.Clear();
        }

        // PartMeshes.Wire ends each strip with two cap triangles, centre first. Measure the rendered
        // endpoints in drone millimetres, including the actual skinning and the scale of each model.
        (Vector3 start, Vector3 end) Ends(Renderer wire)
        {
            if (wire is SkinnedMeshRenderer skin) skin.BakeMesh(baked, true);
            var mesh = wire is SkinnedMeshRenderer ? baked : wire.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            var indices = mesh.triangles;
            Vector3 Centre(int offset) => drone.InverseTransformPoint(wire.transform.TransformPoint(vertices[indices[indices.Length - offset]]));
            return (Centre(6), Centre(3));
        }

        [Test]
        public void ThreeLeadsPerMotorMeetDistinctEscLeadsOnEveryFrame()
        {
            foreach (var frame in bench.Build.Choices("frame"))
            foreach (var motor in bench.Build.Choices("motor"))
            foreach (var esc in bench.Build.Choices("esc"))
            {
                bench.Install("frame", frame.Id);
                bench.Install("motor", motor.Id);
                bench.Install("esc", esc.Id);
                string label = $"{frame.Id}, {motor.Id}, {esc.Id}";
                bool stack = PartScale.IsStackBoard(esc);
                var shown = drone.GetComponentsInChildren<Renderer>();
                Renderer[] All(string name) => shown.Where(r => r.name == name).ToArray();
                Assert.AreEqual(12, All("Wire").Length, label);
                Assert.AreEqual(stack ? 0 : 12, All("Bullet").Length, label);
                Assert.AreEqual(stack ? 0 : 12, All("MotorWire").Length, label);
                Assert.AreEqual(stack ? 12 : 0, All("PadWire").Length, label);
                Assert.IsEmpty(All("MotorWires"), label);
                var contacts = All(stack ? "WireSolder" : "Bullet").Select(r => drone.InverseTransformPoint(r.transform.position)).ToList();
                Assert.AreEqual(12, contacts.Count, label);
                string lead = stack ? "PadWire" : "MotorWire";
                var ends = All(lead).Select(Ends).ToList();
                var controllers = bench.PartMounts("esc");
                Assert.AreEqual(stack ? 1 : 4, controllers.Length, label);
                foreach (var controller in controllers)
                    Assert.AreEqual(stack ? 12 : 3, controller.GetComponentsInChildren<Renderer>().Count(r => r.name == lead), label);
                var motors = bench.PartMounts("motor");
                Assert.AreEqual(4, motors.Length, label);
                foreach (var mount in motors)
                {
                    var wires = mount.GetComponentsInChildren<Renderer>().Where(r => r.name == "Wire").ToArray();
                    Assert.AreEqual(3, wires.Length, label);
                    foreach (var wire in wires)
                    {
                        var (start, end) = Ends(wire);
                        var matches = ends.Where(e => Vector3.Distance(end, e.end) <= 1).ToArray();
                        Assert.AreEqual(1, matches.Length, $"{label} at {end}, nearest ESC lead end {ends.OrderBy(e => Vector3.Distance(end, e.end)).Select(e => e.end).FirstOrDefault()}, motor at {mount.localPosition}");
                        var other = matches.Single();
                        ends.Remove(other);
                        Assert.Less(Vector3.Distance(start, mount.localPosition), 25, label);
                        if (stack)
                        {
                            var pad = other.start - controllers.Single().localPosition;
                            Assert.AreEqual(Mathf.Sign(start.x) * 17.4f, pad.x, 1, label);
                            Assert.AreEqual(3, pad.y, 1, label);
                            Assert.IsTrue(Enumerable.Range(0, 3).Any(i => Mathf.Abs(pad.z - Mathf.Sign(start.z) * (8.2f - 2.9f * i)) < 1), label);
                            Assert.AreEqual(1, contacts.RemoveAll(p => Vector3.Distance(p, other.start) <= 1), label);
                        }
                        else
                            Assert.AreEqual(1, contacts.RemoveAll(p => Vector3.Distance(p, end) <= 1 && Vector3.Distance(p, other.end) <= 1), label);
                    }
                }
            }
        }

        [Test]
        public void WorkshopMovesTheExistingBulletsAndRestoresThemWhenStopped()
        {
            bench.Install("motor", "tmotor-mn3508-kv380");
            bench.Install("esc", "tmotor-air-40a");
            var tools = new GameObject("Tools");
            created.Add(tools);
            var workshop = tools.AddComponent<MountingWorkshop>();
            workshop.Configure(null, bench, null, null, null, HangarPartModels.Workshop(tools.transform), null);
            var bullets = drone.GetComponentsInChildren<Renderer>().Where(r => r.name == "Bullet").ToArray();
            workshop.Begin(new[] { "esc" });
            workshop.Step(MountingJob.BringSeconds + .1f, false);
            workshop.Step(MountingJob.FastenSeconds / 2, true);
            Assert.AreEqual(3, workshop.Points.Count);
            Assert.IsTrue(bullets.Any(b => b.gameObject.activeInHierarchy && b.transform.localPosition.y > 0));
            Assert.IsFalse(drone.GetComponentsInChildren<Transform>().Any(t => t.name == "Connector"));
            workshop.Stop();
            Assert.AreEqual(12, bullets.Length);
            Assert.IsTrue(bullets.All(b => b.gameObject.activeInHierarchy && b.transform.localPosition == Vector3.zero));
            bench.Remove("esc");
            Assert.IsFalse(bullets.Any(b => b.gameObject.activeInHierarchy));
        }
    }
}
