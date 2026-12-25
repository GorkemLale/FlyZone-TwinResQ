using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.EditorTools;
using FlyZone.Missions;
using FlyZone.UI.Missions;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    sealed class FakeTelemetry : IDroneTelemetry
    {
        public Vector3 Position { get; set; }
        public Vector3 Velocity { get; set; }
        public Quaternion Attitude { get; set; } = Quaternion.identity;
        public float AltitudeAgl { get; set; }
        public bool OnGround { get; set; }
        public event Action Crashed;
        public event Action Landed;
        public void Crash() => Crashed?.Invoke();
        public void Land() => Landed?.Invoke();

        public void At(Vector3 position, Vector3 velocity = default)
        {
            Position = position;
            Velocity = velocity;
            AltitudeAgl = position.y;
            OnGround = false;
        }

        /// <summary>Standing on the ground, its centre 0.23 m up on the legs.</summary>
        public void StandAt(float x, float z)
        {
            At(new Vector3(x, 0.23f, z));
            OnGround = true;
        }
    }

    public class MissionRunnerTests
    {
        const float Dt = 0.02f;
        MissionDefinition mission;
        FakeTelemetry drone;
        MissionRunner runner;
        readonly List<int> completed = new List<int>();

        [SetUp]
        public void SetUp()
        {
            mission = ScriptableObject.CreateInstance<MissionDefinition>();
            mission.Configure("Test", new[]
            {
                ObjectiveDefinition.Takeoff(1f),
                ObjectiveDefinition.Hover(1f, 2f),
                ObjectiveDefinition.Gate(0),
                ObjectiveDefinition.Gate(1),
                ObjectiveDefinition.Land(),
            }, 60f, 20f, new ScoreWeights(1f, 1f, 1f), Vector3.zero, 1f);
            drone = new FakeTelemetry();
            drone.StandAt(0f, 0f);
            runner = new MissionRunner(mission, drone);
            completed.Clear();
            runner.ObjectiveCompleted += completed.Add;
        }

        [TearDown]
        public void TearDown()
        {
            runner.Dispose();
            Object.DestroyImmediate(mission);
        }

        [Test]
        public void AFailedMissionSaysHowFarItGot()
        {
            drone.At(new Vector3(0f, 1.5f, 0f));
            runner.Tick(.02f);
            drone.Crash();
            Assert.That(MissionHudViewModel.ResultScore(runner.Result), Is.EqualTo("No score this time"));
            Assert.That(MissionHudViewModel.ResultDetail(runner), Does.StartWith($"Objectives done: 1 of {mission.Objectives.Length}."));
        }

        void Run(float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += Dt) runner.Tick(Dt);
        }

        void ToLanding()
        {
            ToGates();
            runner.GatePassed(0, GateDirection.Forward);
            runner.GatePassed(1, GateDirection.Forward);
            Assert.That(runner.Current.Value.Kind, Is.EqualTo(ObjectiveKind.Land));
        }

        [Test]
        public void AWonMissionKeepsTheDroneDownUntilTheNextAttempt()
        {
            Assert.That(runner.KeepsDroneDown, Is.False, "on the pad before the first flight");
            ToLanding();
            Assert.That(runner.KeepsDroneDown, Is.False, "in the air");
            drone.StandAt(0.5f, 0f);
            runner.Tick(Dt);
            Assert.That(runner.KeepsDroneDown, Is.False, "it has only touched the pad");
            Run(0.6f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Completed));
            Assert.That(runner.KeepsDroneDown, Is.True);
            runner.Restart();
            Assert.That(runner.KeepsDroneDown, Is.False);
        }

        [Test]
        public void ALostMissionKeepsNothingDown()
        {
            ToLanding();
            drone.Crash();
            drone.StandAt(0f, 0f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Failed));
            Assert.That(runner.KeepsDroneDown, Is.False, "a crash and a late landing have rules of their own");
        }

        [Test]
        public void MotorsNeverStopInTheAirWhenAMissionIsWonThere()
        {
            mission.Configure("Up", new[] { ObjectiveDefinition.Takeoff(1f) }, 60f, 20f, new ScoreWeights(1f, 1f, 1f), Vector3.zero, 1f);
            runner.Restart();
            drone.At(new Vector3(0f, 1.5f, 0f));
            runner.Tick(Dt);
            Assert.That(runner.State, Is.EqualTo(MissionState.Completed));
            Assert.That(runner.KeepsDroneDown, Is.False);
            drone.StandAt(0f, 0f);
            Assert.That(runner.KeepsDroneDown, Is.True, "once it has landed");
        }

        // Play-test of 2026-12-25: after the landing Space and W flew on, although the mission was over.
        [Test]
        public void TheDirectorStopsTheMotorsAfterAWinAndLetsThemGoForTheNextAttempt()
        {
            var made = new[] { new GameObject("Drone"), new GameObject("Mission") };
            try
            {
                mission.Configure("Hop", new[] { ObjectiveDefinition.Takeoff(1f), ObjectiveDefinition.Land() }, 60f, 20f, new ScoreWeights(1f, 1f, 1f), Vector3.zero, 1f);
                var mock = made[0].AddComponent<MockDrone>();
                var motors = made[0].AddComponent<FlyZone.Drone.Input.FlightInput>();
                var director = made[1].AddComponent<MissionDirector>();
                director.Configure(mission, mock, null);
                void Call(string method) => typeof(MissionDirector).GetMethod(method,
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(director, null);
                Call("Awake");

                for (int attempt = 1; attempt <= 2; attempt++)
                {
                    mock.StartPath(new[] { Vector3.zero, Vector3.up * 2f, Vector3.zero }, 2f);
                    Assert.That(motors.TryArm(), Is.True, $"attempt {attempt}");
                    for (int step = 0; step < 500 && !director.Runner.Finished; step++)
                    {
                        Assert.That(motors.Armed, Is.True, "the pilot has the motors until the mission is won");
                        mock.Advance(Dt);
                        Call("FixedUpdate");
                    }
                    Assert.That(director.Runner.State, Is.EqualTo(MissionState.Completed));
                    Assert.That(motors.Armed, Is.False);
                    Assert.That(motors.TryArm(), Is.False);
                    director.Restart(); // R
                }
            }
            finally
            {
                foreach (GameObject go in made) Object.DestroyImmediate(go);
            }
        }

        void ToGates()
        {
            drone.At(new Vector3(0f, 1.5f, 0f));
            Run(2.1f);
            Assert.That(runner.CurrentIndex, Is.EqualTo(2), "takeoff and hover done");
        }

        [Test]
        public void ClockWaitsForLiftOff()
        {
            Run(5f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Waiting));
            Assert.That(runner.ElapsedSeconds, Is.Zero);
            drone.At(new Vector3(0f, 0.7f, 0f));
            Run(1f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Running));
            Assert.That(runner.ElapsedSeconds, Is.EqualTo(1f).Within(0.03f));
        }

        [Test]
        public void ObjectivesCompleteInOrder_AndTheMissionCompletesOnce()
        {
            int completions = 0;
            MissionResult? result = null;
            runner.MissionCompleted += r => { completions++; result = r; };

            ToGates();
            Assert.That(runner.GatePassed(0, GateDirection.Forward), Is.True);
            Assert.That(runner.GatePassed(1, GateDirection.Forward), Is.True);
            drone.StandAt(0.5f, 0f);
            Run(0.6f);

            Assert.That(completed, Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
            Assert.That(runner.State, Is.EqualTo(MissionState.Completed));
            Assert.That(completions, Is.EqualTo(1));
            Assert.That(result.Value.LandingDistance, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(result.Value.Score.Gates, Is.EqualTo(1f));
            Assert.That(result.Value.Score.Landing, Is.EqualTo(0.5f).Within(1e-4f));

            drone.Crash();
            Assert.That(runner.State, Is.EqualTo(MissionState.Completed), "a finished mission keeps its result");
        }

        [Test]
        public void OutOfOrderGate_IsIgnored()
        {
            ToGates();
            Assert.That(runner.GatePassed(1, GateDirection.Forward), Is.False);
            Assert.That(runner.CurrentIndex, Is.EqualTo(2));
            Assert.That(runner.GatePassed(0, GateDirection.Forward), Is.True);
            Assert.That(runner.GatePassed(0, GateDirection.Forward), Is.False, "the same gate does not count twice");
            Assert.That(runner.CurrentIndex, Is.EqualTo(3));
        }

        [Test]
        public void WrongDirectionPass_IsIgnored()
        {
            ToGates();
            Assert.That(runner.GatePassed(0, GateDirection.Backward), Is.False);
            Assert.That(runner.CurrentIndex, Is.EqualTo(2));
        }

        [Test]
        public void GatesBeforeTheirTurn_DoNotCount()
        {
            drone.At(new Vector3(0f, 1.5f, 0f), new Vector3(3f, 0f, 0f));
            runner.Tick(Dt);
            Assert.That(runner.CurrentIndex, Is.EqualTo(1), "takeoff done, hover not yet");
            Assert.That(runner.GatePassed(0, GateDirection.Forward), Is.False);
        }

        [Test]
        public void Hover_ResetsWhenTheDroneDrifts()
        {
            drone.At(new Vector3(0f, 1.5f, 0f));
            Run(1.5f);
            drone.Velocity = new Vector3(2f, 0f, 0f);
            runner.Tick(Dt);
            Assert.That(runner.HoverHeldSeconds, Is.Zero);
            drone.Velocity = Vector3.zero;
            Run(1.5f);
            Assert.That(runner.CurrentIndex, Is.EqualTo(1), "needs 2 s in one go");
            Run(0.6f);
            Assert.That(runner.CurrentIndex, Is.EqualTo(2));
        }

        [Test]
        public void Crash_FailsTheMission()
        {
            MissionFailReason? reason = null;
            runner.MissionFailed += r => reason = r;
            ToGates();
            drone.Crash();
            Assert.That(runner.State, Is.EqualTo(MissionState.Failed));
            Assert.That(reason, Is.EqualTo(MissionFailReason.Crashed));
            Assert.That(runner.GatePassed(0, GateDirection.Forward), Is.False);
        }

        [Test]
        public void Timeout_FailsTheMission()
        {
            MissionFailReason? reason = null;
            runner.MissionFailed += r => reason = r;
            ToGates();
            Run(58f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Failed));
            Assert.That(reason, Is.EqualTo(MissionFailReason.TimedOut));
            Assert.That(runner.Result, Is.Null);
        }

        [Test]
        public void LandingOutsideTheZone_DoesNotComplete_UntilTheDroneLandsInside()
        {
            ToGates();
            runner.GatePassed(0, GateDirection.Forward);
            runner.GatePassed(1, GateDirection.Forward);
            drone.StandAt(3f, 0f);
            Run(1f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Running));
            Assert.That(runner.LandedOutsideZone, Is.True);

            drone.At(new Vector3(0f, 0.23f, 0.2f));
            drone.Land();
            Assert.That(runner.State, Is.EqualTo(MissionState.Completed), "the drone's own Landed event counts in the zone");
        }

        // The QA plan's GV-06: a gate flown the wrong way or too early did nothing and said nothing.
        [Test]
        public void AGateThatDoesNotCountIsExplained()
        {
            ToGates();
            string Says(bool past = false) => FlyZone.UI.Missions.MissionHudViewModel.Status(runner, past);
            Assert.That(Says(), Is.EqualTo("Follow the yellow marker."));
            Assert.That(Says(true), Does.Contain("gate 1").And.Contain("go round"));

            Assert.That(runner.GatePassed(0, GateDirection.Backward), Is.False);
            Assert.That(Says(), Does.StartWith("That was the wrong way."));
            Assert.That(runner.GatePassed(1, GateDirection.Forward), Is.False);
            Assert.That(Says(), Is.EqualTo("That was gate 2. Gate 1 is next."));
            Run(5f);
            Assert.That(Says(), Is.EqualTo("Follow the yellow marker."), "the message goes away again");

            runner.GatePassed(1, GateDirection.Forward);
            Assert.That(runner.GatePassed(0, GateDirection.Forward), Is.True);
            Assert.That(runner.WrongGate, Is.Null, "a gate that counts clears it");
        }

        // The QA plan's GV-02: the pad is a painted square, and its corners counted as "not on the pad".
        [TestCase(0.8f, 0.8f, true)]
        [TestCase(-0.95f, 0.95f, true)]
        [TestCase(1.05f, 0f, false)]
        [TestCase(0.5f, -1.05f, false)]
        public void TheWholeSquarePadIsTheLandingZone(float x, float z, bool onThePad)
        {
            ToLanding();
            drone.StandAt(x, z);
            Run(1f);
            Assert.That(runner.State, Is.EqualTo(onThePad ? MissionState.Completed : MissionState.Running));
            Assert.That(runner.LandedOutsideZone, Is.EqualTo(!onThePad));
        }

        [Test]
        public void TheResultShowsWhereThePointsCameFrom()
        {
            var weights = new ScoreWeights(0.3f, 0.3f, 0.4f);
            var score = ScoreCalculator.Calculate(new ScoreInputs(90f, 90f, 240f, 2, 2, 0.31f, 1f), weights);
            CollectionAssert.AreEqual(new[] { (30, 30), (30, 30), (28, 40), (0, 0) }, ScoreCalculator.Points(score, weights));
            Assert.That(FlyZone.UI.Missions.MissionHudViewModel.ResultPoints(new MissionResult(90f, 0.31f, score), weights),
                Is.EqualTo("Time 30/30   ·   Gates 30/30   ·   Landing 28/40"));
            Assert.That(FlyZone.UI.Missions.MissionHudViewModel.ResultPoints(null, weights), Is.Empty);

            // Whatever the numbers, the parts add up to the score on the card.
            var random = new System.Random(3);
            for (int i = 0; i < 500; i++)
            {
                var w = new ScoreWeights(random.Next(4), random.Next(4), random.Next(4), 1 + random.Next(4));
                var s = ScoreCalculator.Calculate(new ScoreInputs(random.Next(240), 60f, 240f, random.Next(5), 4, (float)random.NextDouble() * 1.4f, 1f, random.Next(5)), w);
                var points = ScoreCalculator.Points(s, w);
                Assert.That(points.Sum(p => p.points), Is.EqualTo(s.Total));
                Assert.That(points.Sum(p => p.most), Is.EqualTo(100));
                Assert.That(points.All(p => p.points >= 0 && p.points <= p.most), Is.True, string.Join(" ", points));
            }
        }

        // The QA plan's GV-01: standing still in the air at 0.34 m, the drone was given the landing.
        [Test]
        public void ALowHoverOverThePad_IsNotALanding()
        {
            ToLanding();
            foreach (float height in new[] { 0.34f, 0.24f, 0.23f })
            {
                drone.At(new Vector3(0f, height, 0f));
                Run(5f);
                Assert.That(runner.State, Is.EqualTo(MissionState.Running), $"hovering at {height} m");
                Assert.That(runner.LandedOutsideZone, Is.False);
            }

            drone.StandAt(0f, 0f);
            Run(0.6f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Completed), "touching down completes it");
        }

        [Test]
        public void ABounce_StartsTheWaitAgain()
        {
            ToLanding();
            for (int i = 0; i < 5; i++)
            {
                drone.StandAt(0f, 0f);
                Run(0.4f);
                drone.OnGround = false;
                Run(0.1f);
            }
            Assert.That(runner.State, Is.EqualTo(MissionState.Running));
            drone.OnGround = true;
            Run(0.4f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Running), "0.5 s in one go");
            Run(0.2f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Completed));
        }

        // The crash detector needs a second to call this a crash; the landing must not be quicker.
        [Test]
        public void LyingOnItsSide_IsNotALanding()
        {
            ToLanding();
            drone.StandAt(0f, 0f);
            drone.Attitude = Quaternion.Euler(0f, 30f, 88f);
            Run(0.9f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Running));
            drone.Crash();
            Assert.That(runner.State, Is.EqualTo(MissionState.Failed));
        }

        [Test]
        public void SlidingOrTouchingSomethingHighUp_IsNotALanding()
        {
            ToLanding();
            drone.StandAt(0f, 0f);
            drone.Velocity = new Vector3(0.5f, 0f, 0f);
            Run(1f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Running), "still sliding");

            drone.At(new Vector3(0f, 2f, 0f));
            drone.OnGround = true; // against a gate's post
            Run(1f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Running));
        }

        [Test]
        public void OneTouchdown_GivesOneResult()
        {
            int results = 0;
            runner.MissionCompleted += _ => results++;
            ToLanding();
            drone.StandAt(0f, 0f);
            Run(0.6f);
            int score = runner.Result.Value.Score.Total;
            drone.Land();
            drone.StandAt(0.9f, 0f);
            Run(2f);
            drone.Land();
            Assert.That(results, Is.EqualTo(1));
            Assert.That(runner.Result.Value.Score.Total, Is.EqualTo(score));
        }

        // A drone that cannot sense contact never says OnGround; its Landed event is then the only way to land.
        [Test]
        public void WithoutContactSensing_OnlyTheLandedEventCounts()
        {
            ToLanding();
            drone.At(new Vector3(0f, 0.23f, 0f));
            Run(5f);
            Assert.That(runner.State, Is.EqualTo(MissionState.Running));
            drone.Land();
            Assert.That(runner.State, Is.EqualTo(MissionState.Completed));
        }

        [Test]
        public void Restart_OpensEveryObjectiveAgain()
        {
            ToGates();
            drone.Crash();
            runner.Restart();
            Assert.That(runner.State, Is.EqualTo(MissionState.Waiting));
            Assert.That(runner.CurrentIndex, Is.Zero);
            Assert.That(runner.ElapsedSeconds, Is.Zero);
            Assert.That(runner.FailReason, Is.Null);
        }
    }

    public class ScoreCalculatorTests
    {
        static readonly ScoreWeights Even = new ScoreWeights(1f, 1f, 1f);

        [Test]
        public void PerfectRun_Scores100_AndNoLandingLosesTheLandingShare()
        {
            Assert.That(ScoreCalculator.Calculate(new ScoreInputs(30f, 90f, 240f, 4, 4, 0f, 1f), Even).Total, Is.EqualTo(100));
            Assert.That(ScoreCalculator.Calculate(new ScoreInputs(30f, 90f, 240f, 4, 4, null, 1f), Even).Total, Is.EqualTo(67));
        }

        [Test]
        public void TimeScore_FallsFromParToTheLimit()
        {
            float At(float t) => ScoreCalculator.Calculate(new ScoreInputs(t, 90f, 240f, 4, 4, 0f, 1f), Even).Time;
            Assert.That(At(90f), Is.EqualTo(1f));
            Assert.That(At(165f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(At(240f), Is.EqualTo(0f));
            Assert.That(At(500f), Is.EqualTo(0f));
        }

        [Test]
        public void Score_IsDeterministicAndWithin0To100()
        {
            var random = new System.Random(15);
            for (int i = 0; i < 500; i++)
            {
                var inputs = new ScoreInputs((float)random.NextDouble() * 400f - 50f, (float)random.NextDouble() * 120f,
                    (float)random.NextDouble() * 300f, random.Next(-2, 8), random.Next(-1, 6),
                    random.Next(4) == 0 ? (float?)null : (float)random.NextDouble() * 4f - 1f, (float)random.NextDouble() * 2f - 0.5f);
                var weights = new ScoreWeights((float)random.NextDouble() * 2f - 0.5f, (float)random.NextDouble(), (float)random.NextDouble());
                int first = ScoreCalculator.Calculate(inputs, weights).Total;
                Assert.That(first, Is.InRange(0, 100));
                Assert.That(ScoreCalculator.Calculate(inputs, weights).Total, Is.EqualTo(first));
            }

            Assert.That(ScoreCalculator.Calculate(new ScoreInputs(float.NaN, 90f, 240f, 4, 4, float.NaN, 1f),
                new ScoreWeights(float.NaN, 0f, 0f)).Total, Is.Zero);
        }
    }

    public class GateCrossingTests
    {
        static readonly Vector2 Opening = new Vector2(2f, 3f);

        [Test]
        public void Classify_ForwardBackwardAndMisses()
        {
            Assert.That(GateCrossing.Classify(new Vector3(0f, 0f, -0.1f), new Vector3(0f, 0f, 0.1f), Opening), Is.EqualTo(GateDirection.Forward));
            Assert.That(GateCrossing.Classify(new Vector3(0f, 0f, 0.1f), new Vector3(0f, 0f, -0.1f), Opening), Is.EqualTo(GateDirection.Backward));
            Assert.That(GateCrossing.Classify(new Vector3(1.2f, 0f, -0.1f), new Vector3(1.2f, 0f, 0.1f), Opening), Is.EqualTo(GateDirection.None), "beside the post");
            Assert.That(GateCrossing.Classify(new Vector3(0f, 1.6f, -0.1f), new Vector3(0f, 1.6f, 0.1f), Opening), Is.EqualTo(GateDirection.None), "over the crossbar");
            Assert.That(GateCrossing.Classify(new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, -0.5f), Opening), Is.EqualTo(GateDirection.None), "not through yet");
            Assert.That(GateCrossing.Classify(new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, 0f), Opening), Is.EqualTo(GateDirection.Forward));
            Assert.That(GateCrossing.Classify(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 1f), Opening), Is.EqualTo(GateDirection.None), "a point on the plane counts once");
        }

        [Test]
        public void GateTrigger_UsesTheGatesPoseAndOpeningHeight()
        {
            var go = new GameObject("Gate");
            try
            {
                go.transform.SetPositionAndRotation(new Vector3(12f, 0f, 24f), Quaternion.Euler(0f, 90f, 0f));
                var gate = go.AddComponent<GateTrigger>();
                gate.Configure(1, Opening, null);
                var seen = new List<GateDirection>();
                gate.Passed += (g, d) => seen.Add(d);

                Assert.That(gate.Check(new Vector3(11f, 1.5f, 24f), new Vector3(13f, 1.5f, 24f)), Is.EqualTo(GateDirection.Forward), "its forward is +X");
                Assert.That(gate.Check(new Vector3(13f, 1.5f, 24f), new Vector3(11f, 1.5f, 24f)), Is.EqualTo(GateDirection.Backward));
                Assert.That(gate.Check(new Vector3(11f, 3.5f, 24f), new Vector3(13f, 3.5f, 24f)), Is.EqualTo(GateDirection.None), "above the opening");
                Assert.That(seen, Is.EqualTo(new[] { GateDirection.Forward, GateDirection.Backward }));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }

    public class MockMissionTests
    {
        [Test]
        public void WaypointPath_WaitsAtPausesAndCarriesTheRestOfTheStep()
        {
            var path = new WaypointPath(new[] { Vector3.zero, Vector3.up, Vector3.up * 2f }, Vector3.zero, new[] { 0f, 1f });
            path.Advance(1.5f, 1f);
            Assert.That(path.Position, Is.EqualTo(Vector3.up), "arrives at 1 s, then waits");
            Assert.That(path.Velocity, Is.EqualTo(Vector3.zero));
            path.Advance(0.75f, 1f);
            Assert.That(path.Position.y, Is.EqualTo(1.25f).Within(1e-5f), "0.5 s of waiting left, then 0.25 m");
            Assert.That(path.Velocity, Is.EqualTo(Vector3.up));
        }

        // The scripted MockDrone flies Training_01 on the TrainingField layout from start to finish.
        [Test]
        public void MockDrone_CompletesTraining01OnTheFieldLayout()
        {
            MissionDefinition mission = MissionDefinitionBuilder.LoadOrBuild();
            var objects = new List<GameObject>();
            try
            {
                var gates = new List<GateTrigger>();
                foreach (TrainingFieldLayout.GatePose pose in TrainingFieldLayout.Gates)
                {
                    var go = new GameObject(pose.Name);
                    objects.Add(go);
                    go.transform.SetPositionAndRotation(pose.BasePosition, Quaternion.Euler(0f, pose.YawDegrees, 0f));
                    var gate = go.AddComponent<GateTrigger>();
                    gate.Configure(gates.Count, new Vector2(TrainingFieldLayout.GateOpeningWidth, TrainingFieldLayout.GateOpeningHeight), null);
                    gates.Add(gate);
                }

                var mockGo = new GameObject("MockDrone");
                objects.Add(mockGo);
                var mock = mockGo.AddComponent<MockDrone>();
                mock.StartPath(TrainingFieldLayout.BuildDefaultWaypointLoop(), TrainingFieldLayout.DefaultMockDroneSpeedMps,
                    TrainingFieldLayout.BuildDefaultWaypointPauses());

                using var runner = new MissionRunner(mission, mock);
                const float dt = 0.02f;
                for (int step = 0; step < 10000 && !runner.Finished; step++)
                {
                    Vector3 from = mock.Position;
                    mock.Advance(dt);
                    foreach (GateTrigger gate in gates)
                    {
                        GateDirection direction = gate.Check(from, mock.Position);
                        if (direction != GateDirection.None) runner.GatePassed(gate.Index, direction);
                    }
                    runner.Tick(dt);
                }

                Assert.That(runner.State, Is.EqualTo(MissionState.Completed));
                Assert.That(runner.Result.Value.Score.Total, Is.EqualTo(100));
                Assert.That(runner.ElapsedSeconds, Is.LessThan(MissionDefinitionBuilder.ParTimeSeconds));
            }
            finally
            {
                foreach (GameObject go in objects) Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Training01_IsTakeoffHoverFourGatesInOrderThenLand()
        {
            MissionDefinition mission = MissionDefinitionBuilder.LoadOrBuild();
            Assert.That(UnityEditor.AssetDatabase.GetAssetPath(mission), Is.EqualTo(MissionDefinitionBuilder.Training01Path));
            ObjectiveDefinition[] steps = mission.Objectives;
            Assert.That(Array.ConvertAll(steps, s => s.Kind), Is.EqualTo(new[]
            {
                ObjectiveKind.Takeoff, ObjectiveKind.Hover, ObjectiveKind.PassGate, ObjectiveKind.PassGate,
                ObjectiveKind.PassGate, ObjectiveKind.PassGate, ObjectiveKind.Land,
            }));
            Assert.That(new[] { steps[2].GateIndex, steps[3].GateIndex, steps[4].GateIndex, steps[5].GateIndex }, Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(mission.GateCount, Is.EqualTo(TrainingFieldLayout.Gates.Length));
            Assert.That(mission.LandingZoneRadius, Is.EqualTo(TrainingFieldLayout.LandingPadSize * 0.5f));
            Assert.That(mission.LiftoffHeight, Is.GreaterThan(TrainingFieldLayout.DroneSpawnHeight), "resting on the pad is not lift-off");
            Assert.That(mission.LandedHeight, Is.GreaterThan(DroneModelSpec.SkidBottomBelowCenterM + TrainingFieldLayout.LandingPadHeight), "resting on the pad counts as landed");
        }

        [Test]
        public void RestartKeys_MatchTheDronesResetBindings()
        {
            Assert.That(MissionDirector.RestartBindings, Is.EquivalentTo(new[]
            {
                InputActionsBuilder.KeyResetPath, InputActionsBuilder.GamepadResetPath, InputActionsBuilder.JoystickResetPath,
            }));
        }
    }

    public class MissionHudTextTests
    {
        // The QA plan's GV-06: from behind or from the side, nothing showed where the next gate was.
        [Test]
        public void ThePointerStandsOverThePlaceOrShowsTheWay()
        {
            var screen = new Vector2(1920, 1080);
            var seen = MissionHudViewModel.Pointer(new Vector3(.5f, .4f, 20), new Vector3(.5f, .6f, 20), screen);
            Assert.That(seen.inView, Is.True);
            Assert.That(seen.at.x, Is.EqualTo(960).Within(.1f));
            Assert.That(seen.at.y, Is.EqualTo(432).Within(.1f), "over the gate, not in its opening");
            Assert.That(seen.tipDeg, Is.EqualTo(90f), "tip down");

            var close = MissionHudViewModel.Pointer(new Vector3(.5f, .5f, 2), new Vector3(.5f, 1.8f, 2), screen);
            Assert.That(close.inView, Is.True);
            Assert.That(close.at.y, Is.InRange(66f, 200f), "in front of the gate the pointer stays at the top of the screen");

            var right = MissionHudViewModel.Pointer(new Vector3(1.6f, .5f, 5), new Vector3(1.6f, .7f, 5), screen);
            Assert.That(right.inView, Is.False);
            Assert.That(right.tipDeg, Is.EqualTo(0f).Within(.1f));
            Assert.That(right.at.x, Is.InRange(1200f, 1500f), "clear of the objectives");

            var covered = MissionHudViewModel.Pointer(new Vector3(.9f, .8f, 20), new Vector3(.9f, .85f, 20), screen, new Rect(1480, 32, 400, 460));
            Assert.That(covered.inView, Is.False, "under the objectives nobody sees it");
            Assert.That(covered.tipDeg, Is.InRange(-60f, -10f), "up and to the right");
            Assert.That(new Rect(1480, 32, 400, 460).Contains(covered.at), Is.False);

            // Behind the camera the viewport is mirrored: this place is on the left.
            var behind = MissionHudViewModel.Pointer(new Vector3(1.6f, .5f, -5), new Vector3(1.6f, .7f, -5), screen);
            Assert.That(Mathf.Abs(behind.tipDeg), Is.EqualTo(180f).Within(.1f));
            var straightBehind = MissionHudViewModel.Pointer(new Vector3(.5f, .5f, -5), new Vector3(.5f, .5f, -5), screen);
            Assert.That(straightBehind.tipDeg, Is.EqualTo(90f).Within(.1f), "down the screen: turn round");
            Assert.That(MissionHudViewModel.PointerText(ObjectiveDefinition.Gate(1)), Is.EqualTo("2"));
            Assert.That(MissionHudViewModel.PointerText(ObjectiveDefinition.Land()), Is.EqualTo("H"));
        }

        [Test]
        public void ObjectiveRowsAndTimer()
        {
            Assert.That(MissionHudViewModel.ObjectiveText(ObjectiveDefinition.Takeoff(1f)), Is.EqualTo("Take off to 1 m"));
            Assert.That(MissionHudViewModel.ObjectiveText(ObjectiveDefinition.Hover(1f, 3f)), Is.EqualTo("Hover for 3 s"));
            Assert.That(MissionHudViewModel.ObjectiveText(ObjectiveDefinition.Gate(0)), Is.EqualTo("Fly through gate 1"));
            Assert.That(MissionHudViewModel.ObjectiveText(ObjectiveDefinition.Land()), Is.EqualTo("Land on the pad"));
            Assert.That(MissionHudViewModel.Timer(65.9f, 240f), Is.EqualTo("1:05 / 4:00"));

            Assert.That(MissionHudViewModel.RowState(0, 2, MissionState.Running), Is.EqualTo(ObjectiveRowState.Done));
            Assert.That(MissionHudViewModel.RowState(2, 2, MissionState.Running), Is.EqualTo(ObjectiveRowState.Current));
            Assert.That(MissionHudViewModel.RowState(2, 2, MissionState.Failed), Is.EqualTo(ObjectiveRowState.Todo));
            Assert.That(MissionHudViewModel.RowState(6, 7, MissionState.Completed), Is.EqualTo(ObjectiveRowState.Done));
        }

        [Test]
        public void ResultCard()
        {
            Assert.That(MissionHudViewModel.ResultTitle(MissionState.Completed, null), Is.EqualTo("MISSION COMPLETE"));
            Assert.That(MissionHudViewModel.ResultTitle(MissionState.Failed, MissionFailReason.Crashed), Is.EqualTo("CRASHED"));
            Assert.That(MissionHudViewModel.ResultTitle(MissionState.Failed, MissionFailReason.TimedOut), Is.EqualTo("TIME IS UP"));
            var result = new MissionResult(75f, 0.25f, new ScoreBreakdown(1f, 1f, 0.75f, 90));
            Assert.That(MissionHudViewModel.ResultScore(result), Is.EqualTo("Score  90 / 100"));
            Assert.That(MissionHudViewModel.ResultDetail(result, 4), Does.Contain("1:15").And.Contain("4/4").And.Contain("0.25 m"));
        }
    }
}
