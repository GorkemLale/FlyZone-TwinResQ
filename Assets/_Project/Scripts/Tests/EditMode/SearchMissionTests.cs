using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.EditorTools;
using FlyZone.Missions;
using FlyZone.UI.Hangar;
using FlyZone.UI.Missions;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    // Issue #128: find the missing people with the drone's camera.
    public sealed class SearchMissionTests
    {
        const float Dt = .02f;
        readonly List<Object> created = new List<Object>();
        ISettingsStore before;

        [SetUp]
        public void SetUp()
        {
            before = GameSettings.UseStore(new MemorySettingsStore());
            LoadoutSession.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.UseStore(before);
            LoadoutSession.Clear();
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        GameObject New(string name)
        {
            var go = new GameObject(name);
            created.Add(go);
            return go;
        }

        static void Build(params (string slot, string id)[] parts) => LoadoutSession.Set(new DroneLoadout(2f, 12f, .25f,
            parts.Append(("frame", "readytosky-zd550")).ToDictionary(p => p.Item1, p => p.Item2)));

        // The mission as the scene builder makes it, with a stand-in drone.
        (SearchArea area, MissionRunner runner, FakeTelemetry telemetry, Transform drone) Mission()
        {
            var mission = ScriptableObject.CreateInstance<MissionDefinition>();
            created.Add(mission);
            mission.Configure("Search", new[] { ObjectiveDefinition.Takeoff(2f), ObjectiveDefinition.FindPeople(3), ObjectiveDefinition.Land() },
                420f, 180f, new ScoreWeights(.35f, 0f, .25f, .4f), Vector3.zero, 1f);
            var area = SearchMissionBuilder.Build(New("Manager").transform);
            area.gameObject.SetActive(true);
            var drone = New("Drone").transform;
            var telemetry = new FakeTelemetry();
            var runner = new MissionRunner(mission, telemetry);
            area.Begin(drone);
            area.Scatter(new System.Random(1));
            telemetry.At(new Vector3(0, 5, 0));
            runner.Tick(Dt);
            Assert.AreEqual(ObjectiveKind.FindPeople, runner.Current.Value.Kind);
            return (area, runner, telemetry, drone);
        }

        // Puts the drone at an offset from the person, its nose towards them.
        static void Face(Transform drone, FakeTelemetry telemetry, MissingPerson person, float back, float up)
        {
            var middle = person.Middle;
            drone.SetPositionAndRotation(new Vector3(middle.x, up, middle.z - back), Quaternion.identity);
            telemetry.At(drone.position);
            Physics.SyncTransforms();
        }

        static void Watch(SearchArea area, MissionRunner runner, Transform drone, float seconds)
        {
            for (float t = 0; t < seconds - 1e-4f; t += Dt) area.Step(runner, drone.position, Dt);
        }

        [Test]
        public void HoldingAllThreeInThePictureFindsThemAndLandingEndsTheMission()
        {
            Build(("gimbalCamera", "siyi-a8-mini"));
            var (area, runner, telemetry, drone) = Mission();
            for (int i = 0; i < 3; i++)
            {
                var person = area.People[i];
                Face(drone, telemetry, person, 10, 6);
                area.Camera.ResetView();
                Watch(area, runner, drone, 1);
                Assert.AreSame(person, area.Seen);
                Assert.IsFalse(person.Found, "one second is not enough");
                Watch(area, runner, drone, 1.1f);
                Assert.IsTrue(person.Found);
                Assert.AreEqual(i + 1, runner.PeopleFound);
            }
            Assert.AreEqual(ObjectiveKind.Land, runner.Current.Value.Kind);
            telemetry.StandAt(0, 0);
            for (int i = 0; i < 40; i++) runner.Tick(Dt);
            Assert.AreEqual(MissionState.Completed, runner.State);
            Assert.AreEqual(100, runner.Result.Value.Score.Total);
            StringAssert.Contains("3/3", MissionHudViewModel.ResultDetail(runner));
        }

        // The QA plan's GV-05: only one of two people in the picture got a box and the seconds on the screen.
        [Test]
        public void TwoPeopleInThePictureAreBothWatchedAndTheOneHeldLongerIsShown()
        {
            Build(("gimbalCamera", "siyi-a8-mini"));
            var (area, runner, telemetry, drone) = Mission();
            var (first, second, third) = (area.People[0], area.People[1], area.People[2]);
            third.PlaceAt(third.Place, new Vector3(0, 0, -40), 0);
            Face(drone, telemetry, first, 10, 6);
            second.PlaceAt(second.Place, first.transform.position + Vector3.right * 40, 0);
            Physics.SyncTransforms();
            Watch(area, runner, drone, 1);
            second.PlaceAt(second.Place, first.transform.position + Vector3.right * 2, 0);
            Physics.SyncTransforms();
            Watch(area, runner, drone, .5f);
            Assert.AreEqual((Sight.Seen, Sight.Seen, Sight.None), (first.Sight, second.Sight, third.Sight));
            Assert.AreSame(first, area.Seen, "held for longer: found next");
            Watch(area, runner, drone, .6f);
            Assert.IsTrue(first.Found);
            Assert.AreEqual(Sight.None, first.Sight);
            Assert.AreSame(second, area.Seen);
            Watch(area, runner, drone, 1);
            Assert.AreEqual(2, runner.PeopleFound);
        }

        [Test]
        public void OnlyThePartOfThePersonInThePictureCounts()
        {
            Build(("gimbalCamera", "siyi-a8-mini"));
            var (area, runner, telemetry, drone) = Mission();
            var person = area.People.First(p => area.Places[p.Place].Name == "Trees");
            Face(drone, telemetry, person, 10, 6);
            Watch(area, runner, drone, .1f);
            Assert.AreEqual(Sight.Seen, person.Sight);

            // One hand far outside the picture is clear; the rest of the body is behind a wall.
            var far = person.Points[0];
            far.position += Vector3.right * 60;
            for (int i = 1; i < person.Points.Length; i++) person.Points[i].position += Vector3.left * (60f / (person.Points.Length - 1));
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            created.Add(wall);
            wall.transform.position = person.Middle + Vector3.back * 2 + Vector3.up;
            wall.transform.localScale = new Vector3(100, 8, .3f);
            far.position += Vector3.back * 6;
            Physics.SyncTransforms();
            Watch(area, runner, drone, .1f);
            Assert.AreEqual(Sight.None, person.Sight);
        }

        [Test]
        public void SomebodyBehindAWallOutOfThePictureOrTooFarIsNotFound()
        {
            Build(("gimbalCamera", "siyi-a8-mini"));
            var (area, runner, telemetry, drone) = Mission();
            // Pick the person in the trees (north-west) so looking north or south never brings another area into view.
            var person = area.People.First(p => area.Places[p.Place].Name == "Trees");

            Face(drone, telemetry, person, 45, 6);
            Watch(area, runner, drone, 3);
            Assert.IsNull(area.Seen, "too far");

            Face(drone, telemetry, person, 10, 6);
            drone.rotation = Quaternion.Euler(0, 180, 0);
            Watch(area, runner, drone, 3);
            Assert.IsNull(area.Seen, "behind the drone");

            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            created.Add(wall);
            wall.transform.position = person.Middle + Vector3.back * 2 + Vector3.up;
            wall.transform.localScale = new Vector3(8, 8, .3f);
            Face(drone, telemetry, person, 10, 6);
            Watch(area, runner, drone, 3);
            Assert.IsNull(area.Seen, "behind the wall");
            Assert.AreEqual(0, runner.PeopleFound);
        }

        [Test]
        public void LookingAwayLosesTheHold()
        {
            Build(("gimbalCamera", "siyi-a8-mini"));
            var (area, runner, telemetry, drone) = Mission();
            Face(drone, telemetry, area.People[0], 10, 6);
            Watch(area, runner, drone, 1.5f);
            drone.rotation = Quaternion.Euler(0, 180, 0);
            Watch(area, runner, drone, 1);
            Assert.AreEqual(.5f, area.People[0].Held, .05f);
        }

        [Test]
        public void TheBuildDecidesWhatTheCameraCanDo()
        {
            SearchCamera Camera(params (string, string)[] parts)
            {
                Build(parts);
                return Mission().area.Camera;
            }
            var fpv = Camera();
            Assert.IsFalse(fpv.Kit.Gimbal);
            fpv.TiltBy(-40);
            Assert.AreEqual(12, fpv.Range, .1f);

            var gimbal = Camera(("gimbalCamera", "siyi-a8-mini"));
            Assert.Greater(gimbal.Range, 2 * fpv.Range);
            gimbal.NextZoom();
            Assert.AreEqual(1, gimbal.Zoom, "no optical zoom");
            gimbal.TiltBy(-500);
            Assert.AreEqual(-90, gimbal.Tilt, "straight down");

            var zoom = Camera(("gimbalCamera", "siyi-zr30"), ("companionComputer", "raspberry-pi-5"));
            float wide = zoom.Range;
            zoom.NextZoom();
            Assert.Greater(zoom.Range, 1.5f * wide);
            zoom.NextZoom();
            Assert.AreEqual(4, zoom.Zoom);
            zoom.NextZoom();
            Assert.AreEqual(1, zoom.Zoom);
            Assert.IsTrue(zoom.Kit.Companion);
            Assert.IsFalse(gimbal.Kit.Companion);
        }

        [Test]
        public void AGimbalStaysLevelWhenTheDroneTilts()
        {
            Build(("gimbalCamera", "siyi-a8-mini"));
            var (area, _, _, drone) = Mission();
            drone.rotation = Quaternion.Euler(25, 70, -20);
            area.Camera.Follow();
            var look = area.Camera.transform;
            Assert.AreEqual(0, look.right.y, 1e-3f, "no roll");
            Assert.AreEqual(Mathf.Sin(area.Camera.Tilt * Mathf.Deg2Rad), look.forward.y, 1e-3f);
            Assert.AreEqual(0, SearchOptics.Bearing(Vector3.zero, drone.rotation, look.forward), .5f, "looks where the nose points");
        }

        [Test]
        public void OnTheGroundThePictureDoesNotStartBelowTheGround()
        {
            Build(("gimbalCamera", "siyi-a8-mini"));
            var (area, _, _, drone) = Mission();
            var ground = New("Ground");
            ground.AddComponent<BoxCollider>().size = new Vector3(50, 1, 50);
            ground.transform.position = new Vector3(300, -.5f, 300);
            drone.position = new Vector3(300, 5, 300);
            Physics.SyncTransforms();
            area.Camera.Follow();
            float inTheAir = area.Camera.Lens.nearClipPlane;
            drone.position = new Vector3(300, .25f, 300);
            area.Camera.Follow();
            Assert.Less(area.Camera.Lens.nearClipPlane, area.Camera.transform.position.y);
            Assert.Less(area.Camera.Lens.nearClipPlane, inTheAir);
        }

        [Test]
        public void OnlyACompanionComputerPointsOutSomebodyFarAway()
        {
            foreach (bool companion in new[] { false, true })
            {
                var parts = new List<(string, string)> { ("gimbalCamera", "siyi-a8-mini") };
                if (companion) parts.Add(("companionComputer", "modalai-voxl-2"));
                Build(parts.ToArray());
                var (area, runner, telemetry, drone) = Mission();
                area.Scatter(new System.Random(1)); // a fixed place: elsewhere a second person can be in the picture too
                Face(drone, telemetry, area.People[0], 40, 15);
                Watch(area, runner, drone, 3);
                Assert.IsNull(area.Seen);
                Assert.AreEqual(companion, area.Hint == area.People[0]);
                Assert.IsFalse(area.People[0].Found, "a hint is not a find");
                // The next round builds its own mission; these people would stand in its way.
                Object.DestroyImmediate(area.transform.root.gameObject);
            }
        }

        [Test]
        public void EachApproachCloserThanThreeMetresCountsOnceAndCostsPoints()
        {
            var (area, runner, telemetry, drone) = Mission();
            void At(float distance)
            {
                drone.position = area.People[0].Points[0].position + Vector3.up * distance;
                telemetry.At(drone.position);
                Watch(area, runner, drone, .2f);
            }
            At(6);
            Assert.AreEqual(0, runner.CloseCalls);
            At(2.5f);
            At(2);
            At(3.5f); // still too near to count as having left
            At(2.5f);
            Assert.AreEqual(1, runner.CloseCalls);
            Assert.IsTrue(area.TooClose);
            At(6);
            Assert.IsFalse(area.TooClose);
            At(2);
            Assert.AreEqual(2, runner.CloseCalls);

            var weights = new ScoreWeights(.35f, 0, .25f, .4f);
            int Score(int calls) => ScoreCalculator.Calculate(new ScoreInputs(60, 180, 420, 0, 0, 0f, 1, calls), weights).Total;
            Assert.AreEqual(100, Score(0));
            Assert.AreEqual(80, Score(2));
            Assert.AreEqual(60, Score(99));
        }

        [Test]
        public void EveryAttemptHasOnePersonPerAreaAtAnotherPlace()
        {
            var (area, runner, _, _) = Mission();
            var seen = new HashSet<string>();
            var random = new System.Random(5);
            for (int i = 0; i < 12; i++)
            {
                area.Scatter(random);
                CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, area.People.Select(p => p.Place));
                Assert.IsTrue(area.People.All(p => !p.Found && p.Held == 0));
                seen.Add(string.Join("|", area.People.Select(p => p.transform.position.ToString("F1"))));
            }
            Assert.Greater(seen.Count, 8);
            runner.Restart();
            Assert.AreEqual((0, 0), (runner.PeopleFound, runner.CloseCalls));
        }

        [Test]
        public void NobodyIsInsideAnythingAndEverybodyCanBeSeenFromAbove()
        {
            var trees = TrainingFieldDressing.BuildTrees();
            foreach (var place in SearchMissionBuilder.Places())
            {
                Assert.GreaterOrEqual(place.Spots.Length, 4, place.Name);
                foreach (var spot in place.Spots)
                {
                    var at = new Vector2(spot.x, spot.z);
                    Assert.IsTrue(TrainingFieldDressing.PerimeterArea.Contains(at), $"{place.Name} {at} inside the rope");
                    foreach (var prop in TrainingFieldDressing.Props.Where(p => p.Kind != PropKind.SearchMarker))
                        Assert.IsFalse(TrainingFieldDressing.Expand(prop.Footprint, SearchMissionBuilder.SpotClearanceM).Contains(at), $"{place.Name} {at} in {prop.Name}");
                    foreach (var tree in trees)
                        Assert.Greater(Vector2.Distance(tree.Position, at), SearchMissionBuilder.SpotClearanceM, $"{place.Name} {at} in a tree");
                    Assert.Less(Vector2.Distance(at, new Vector2(place.Centre.x, place.Centre.z)), 22, $"{place.Name} {at} is far from the place the HUD points to");
                }
            }
        }

        [Test]
        public void AFixedCameraMustFlyLowAndTheGuideSaysSo()
        {
            const float fov = 90, uptilt = 15;
            float highest = SearchOptics.HighestAbove(fov, uptilt);
            Assert.That(highest, Is.InRange(5f, 6f));
            // Anybody it recognises from this high is in the lowest part of the picture, at the edge of its reach.
            bool Recognised(float height) => Enumerable.Range(0, 240).Select(i => new Vector3(0, -height, i * .05f)).Any(p =>
                p.magnitude <= SearchOptics.Range(fov) && SearchOptics.InPicture(Vector3.zero, Quaternion.Euler(-uptilt, 0, 0), fov, 1.6f, p));
            Assert.IsTrue(Recognised(highest - .1f));
            Assert.IsFalse(Recognised(highest + .1f));

            var language = Loc.Current;
            Loc.Set(Language.English);
            string Guide(float distance, float height) => SearchHudViewModel.Guide(false, 3, null, 2, false, "Village", 0, distance, height, highest);
            Assert.AreEqual("Too high for this camera. Fly lower than 5 m.", Guide(12, 9));
            StringAssert.StartsWith("Somebody is missing here", Guide(12, 4));
            StringAssert.StartsWith("Somebody is missing here", Guide(40, 9), "on the way it is right to fly over the roofs");
            Loc.Set(language);
        }

        [Test]
        public void MannequinsAreLifeSizeAndStandOnTheGround()
        {
            var area = SearchMissionBuilder.Build(New("Manager").transform);
            area.gameObject.SetActive(true);
            foreach (var person in area.People)
            {
                var all = person.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                Assert.AreEqual(0, all.min.y, .06f, person.name);
                Assert.That(Mathf.Max(all.size.x, all.size.y, all.size.z), Is.InRange(.9f, 2.1f), person.name);
            }
        }

        [Test]
        public void TheMissionChoiceIsRememberedAndGoesRound()
        {
            Assert.AreEqual(MissionChoice.Training, GameSettings.Mission);
            GameSettings.NextMission();
            Assert.AreEqual(MissionChoice.SearchRescue, GameSettings.Mission);
            GameSettings.ResetToDefaults();
            Assert.AreEqual(MissionChoice.SearchRescue, GameSettings.Mission);
            GameSettings.NextMission();
            Assert.AreEqual(MissionChoice.Training, GameSettings.Mission);
        }

        [Test]
        public void TheGuideSaysTheMostUrgentThing()
        {
            var language = Loc.Current;
            Loc.Set(Language.English);
            string Guide(bool close, float? held, bool hint) => SearchHudViewModel.Guide(close, 3, held, 2, hint, "Village", 50, 32);
            Assert.AreEqual("Too close! Stay at least 3 m away from people.", Guide(true, 1, true));
            Assert.AreEqual("Keep them in the picture… 1.2 / 2 s", Guide(false, 1.2f, true));
            Assert.AreEqual("The computer has noticed something. Get closer or zoom in.", Guide(false, null, true));
            Assert.AreEqual("Somebody is missing here: Village   ↗ 32 m", Guide(false, null, false));
            Assert.AreEqual("Everybody is found. Fly back and land.", SearchHudViewModel.Guide(false, 3, null, 2, false, null, 0, 0));
            Assert.AreEqual("←", SearchHudViewModel.Arrow(-90));
            Assert.AreEqual("↓", SearchHudViewModel.Arrow(180));
            Assert.AreEqual("↑", SearchHudViewModel.Arrow(-10));
            Assert.AreEqual("Mission: Search and rescue   (N)", BenchPanelViewModel.MissionButton(MissionChoice.SearchRescue));
            Assert.IsNull(BenchPanelViewModel.MissionHint(MissionChoice.Training, false, false));
            Assert.IsNull(BenchPanelViewModel.MissionHint(MissionChoice.SearchRescue, true, true));
            Loc.Set(language);
        }
    }
}
