using System.Collections.Generic;
using System.Linq;
using FlyZone.Missions;
using UnityEngine;
using M = FlyZone.EditorTools.TrainingFieldAssets;
using P = FlyZone.EditorTools.TrainingFieldPropBuilder;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// The search-and-rescue part of the Gameplay scene (#128): three training mannequins, the places where they can be
    /// and the drone's camera. The places follow the dressed TrainingField; everybody is outdoors (brief §8: no flight
    /// inside structures).
    /// </summary>
    internal static class SearchMissionBuilder
    {
        internal const string RootName = "SearchArea";
        internal const int PeopleCount = 3;
        /// <summary>Free space every spot keeps around it, so nobody lies in a wall (a test checks it).</summary>
        internal const float SpotClearanceM = .9f;

        /// <summary>One area per person. Spots are (x, heading, z).</summary>
        internal static SearchPlace[] Places() => new[]
        {
            new SearchPlace
            {
                Name = "Village", Centre = new Vector3(12f, 0f, 40f),
                Spots = new[]
                {
                    new Vector3(6.5f, 200f, 38.5f),  // between two houses
                    new Vector3(15.8f, 170f, 39.5f), // between the other two
                    new Vector3(12.3f, 90f, 44f),    // between the warehouse and the rubble
                    new Vector3(23.6f, 250f, 44.5f), // behind the rubble
                    new Vector3(-3f, 120f, 43.5f),   // beside the warehouse
                },
            },
            new SearchPlace
            {
                Name = "Container yard", Centre = new Vector3(38f, 0f, 13f),
                Spots = new[]
                {
                    new Vector3(37f, 270f, 9f),      // between the two rows
                    new Vector3(41.5f, 180f, 15f),   // behind the second row
                    new Vector3(32.3f, 60f, 14f),    // in front of it
                    new Vector3(41f, 20f, 24.3f),    // behind the last container
                    new Vector3(44.2f, 270f, 4f),    // at the far end
                },
            },
            new SearchPlace { Name = "Trees", Centre = new Vector3(-34f, 0f, 36f), Spots = TreeSpots() },
        };

        // Beside the trunks of the north-west grove, under the edge of the canopy.
        static Vector3[] TreeSpots()
        {
            var trees = TrainingFieldDressing.BuildTrees();
            var spots = new List<Vector3>();
            foreach (var tree in trees.Where(t => t.Position.x > -44f && t.Position.x < -24f && t.Position.y > 28f && t.Position.y < 44f))
            {
                float angle = spots.Count * 137.5f; // spread around the trunks
                var at = tree.Position + new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad)) * 2f;
                if (trees.All(t => Vector2.Distance(t.Position, at) > SpotClearanceM + .6f) && TrainingFieldDressing.PerimeterArea.Contains(at))
                    spots.Add(new Vector3(at.x, angle % 360f, at.y));
            }
            return spots.ToArray();
        }

        internal static SearchArea Build(Transform parent)
        {
            var root = new GameObject(RootName);
            root.transform.SetParent(parent, false);

            var cameraGo = new GameObject("SearchCamera");
            cameraGo.transform.SetParent(root.transform, false);
            var lens = cameraGo.AddComponent<Camera>();
            lens.farClipPlane = 400f;
            lens.depth = -5f;
            lens.enabled = false; // the HUD switches it on with the picture
            FieldLook.SetUpCamera(lens);
            var camera = cameraGo.AddComponent<SearchCamera>();
            camera.Configure(HangarBenchBuilder.CatalogAsset());

            var people = new[]
            {
                Person(root.transform, "Person_Waving", M.SignalRed, M.VehicleBlue, Waving),
                Person(root.transform, "Person_Sitting", M.GateYellow, M.MetalDark, Sitting),
                Person(root.transform, "Person_Lying", M.CanopyBlue, M.Bark, Lying),
            };
            var places = Places();
            for (int i = 0; i < people.Length; i++)
                people[i].transform.position = new Vector3(places[i].Spots[0].x, 0f, places[i].Spots[0].z);

            var area = root.AddComponent<SearchArea>();
            area.Configure(places, people, camera);
            root.SetActive(false); // MissionDirector switches it on for a search mission
            return area;
        }

        // ---- mannequins: rounded limbs between joints, in metres, facing +Z ----

        sealed class Pose
        {
            public Vector3 Hips, Chest, Head;
            public Vector3[] LeftLeg, RightLeg, LeftArm, RightArm; // hip/shoulder, knee/elbow, foot/hand
            public bool Waves;
        }

        static readonly Pose Waving = new Pose
        {
            Hips = new Vector3(0, .93f, 0), Chest = new Vector3(0, 1.34f, 0), Head = new Vector3(0, 1.66f, .01f),
            LeftLeg = V(-.1f, .88f, 0, -.12f, .48f, .03f, -.13f, .07f, 0), RightLeg = V(.1f, .88f, 0, .13f, .48f, .03f, .15f, .07f, 0),
            LeftArm = V(-.2f, 1.42f, 0, -.28f, 1.15f, .02f, -.27f, .9f, .08f), RightArm = V(.2f, 1.42f, 0, .36f, 1.66f, 0, .33f, 1.95f, 0), Waves = true,
        };

        static readonly Pose Sitting = new Pose
        {
            Hips = new Vector3(0, .14f, 0), Chest = new Vector3(0, .55f, -.06f), Head = new Vector3(0, .86f, .02f),
            LeftLeg = V(-.1f, .14f, .05f, -.14f, .5f, .36f, -.14f, .07f, .58f), RightLeg = V(.1f, .14f, .05f, .14f, .5f, .36f, .14f, .07f, .58f),
            LeftArm = V(-.2f, .63f, -.05f, -.25f, .45f, .16f, -.08f, .42f, .38f), RightArm = V(.2f, .63f, -.05f, .25f, .45f, .16f, .08f, .4f, .4f),
        };

        static readonly Pose Lying = new Pose
        {
            Hips = new Vector3(0, .13f, -.05f), Chest = new Vector3(0, .14f, .37f), Head = new Vector3(.02f, .13f, .7f),
            LeftLeg = V(-.1f, .12f, -.1f, -.16f, .13f, -.5f, -.2f, .07f, -.9f), RightLeg = V(.1f, .12f, -.1f, .2f, .3f, -.42f, .16f, .07f, -.72f),
            LeftArm = V(-.2f, .13f, .45f, -.44f, .07f, .5f, -.62f, .06f, .7f), RightArm = V(.2f, .13f, .45f, .27f, .1f, .2f, .08f, .25f, .12f),
        };

        static Vector3[] V(params float[] c) => new[] { new Vector3(c[0], c[1], c[2]), new Vector3(c[3], c[4], c[5]), new Vector3(c[6], c[7], c[8]) };

        static MissingPerson Person(Transform parent, string name, string jacket, string trousers, Pose pose)
        {
            var person = new GameObject(name);
            person.transform.SetParent(parent, false);
            var body = new GameObject("Body").transform;
            body.SetParent(person.transform, false);

            // Trunk: wider than deep.
            var up = (pose.Chest - pose.Hips).normalized;
            var trunk = P.Primitive(PrimitiveType.Capsule, "Trunk", body, (pose.Hips + pose.Chest) / 2 + up * .03f,
                new Vector3(.38f, Vector3.Distance(pose.Hips, pose.Chest) / 2 + .13f, .25f), jacket, collider: false).transform;
            // The trunk's thin side points where the chest faces: forward when upright, up when lying.
            var facing = Mathf.Abs(up.z) > .9f ? Vector3.up : Vector3.forward;
            trunk.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, up), up);
            P.Primitive(PrimitiveType.Sphere, "Pelvis", body, pose.Hips, new Vector3(.34f, .26f, .26f), trousers, collider: false);
            Limb(body, "Neck", pose.Chest + up * .12f, pose.Head, .11f, M.MannequinSkin);
            P.Primitive(PrimitiveType.Sphere, "Head", body, pose.Head, new Vector3(.19f, .23f, .21f), M.MannequinSkin, collider: false);
            var back = Quaternion.FromToRotation(Vector3.up, up) * (Mathf.Abs(up.z) > .9f ? Vector3.down : Vector3.back);
            if (Mathf.Abs(up.z) > .9f) back = Vector3.down * .4f + up * .6f;
            P.Primitive(PrimitiveType.Sphere, "Hair", body, pose.Head + up * .03f + back.normalized * .022f, new Vector3(.205f, .21f, .21f), M.Rubber, collider: false);

            foreach (var leg in new[] { pose.LeftLeg, pose.RightLeg })
            {
                Limb(body, "Thigh", leg[0], leg[1], .16f, trousers);
                Limb(body, "Shin", leg[1], leg[2], .125f, trousers);
                var toes = Mathf.Abs(up.z) > .9f ? Vector3.up : Vector3.forward;
                Limb(body, "Shoe", leg[2] - toes * .03f, leg[2] + toes * .13f, .1f, M.Rubber);
            }
            Arm(body, pose.LeftArm, jacket);
            var arm = new GameObject("RightArm").transform;
            arm.SetParent(body, false);
            arm.localPosition = pose.RightArm[0];
            Arm(arm, pose.RightArm.Select(p => p - pose.RightArm[0]).ToArray(), jacket);

            var points = new[] { ("Head", pose.Head), ("Chest", pose.Chest), ("Hips", pose.Hips), ("Feet", (pose.LeftLeg[2] + pose.RightLeg[2]) / 2) }
                .Select(p =>
                {
                    var point = new GameObject("Point_" + p.Item1).transform;
                    point.SetParent(person.transform, false);
                    point.localPosition = p.Item2;
                    return point;
                }).ToArray();

            var bounds = new Bounds(pose.Hips, Vector3.zero);
            foreach (var p in points) bounds.Encapsulate(p.localPosition);
            bounds.Expand(new Vector3(.35f, .15f, .25f));
            var box = person.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;

            // A green diamond over a person who has been found.
            var marker = P.Box("FoundMarker", person.transform, Vector3.up * (pose.Head.y + 1.3f), new Vector3(.5f, .5f, .08f), M.GateGreen, collider: false);
            marker.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var cross = P.Box("FoundMarkerSide", marker.transform, Vector3.zero, Vector3.one, M.GateGreen, collider: false).transform;
            cross.localScale = new Vector3(.16f, 1f, 6.25f);
            marker.SetActive(false);

            var missing = person.AddComponent<MissingPerson>();
            missing.Configure(points, marker, pose.Waves ? arm : null);
            return missing;
        }

        static void Arm(Transform parent, Vector3[] arm, string sleeve)
        {
            Limb(parent, "UpperArm", arm[0], arm[1], .11f, sleeve);
            Limb(parent, "Forearm", arm[1], arm[2], .095f, sleeve);
            P.Primitive(PrimitiveType.Sphere, "Hand", parent, arm[2] + (arm[2] - arm[1]).normalized * .06f, Vector3.one * .1f, M.MannequinSkin, collider: false);
        }

        static void Limb(Transform parent, string name, Vector3 from, Vector3 to, float diameter, string material)
        {
            var limb = P.Primitive(PrimitiveType.Capsule, name, parent, (from + to) / 2, new Vector3(diameter, Vector3.Distance(from, to) / 2 + diameter / 4, diameter), material, collider: false);
            limb.transform.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
        }
    }
}
