using System.Collections.Generic;
using FlyZone.Core;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using FlyZone.Missions;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    /// <summary>Issue #87: the flyable drone raises Crashed and Landed.</summary>
    public sealed class CrashDetectionTests
    {
        const float Dt = .02f;
        static readonly CrashLimits Limits = new CrashLimits(impactSpeed: 3.5f, tipAngle: 75f, tipSeconds: 1f,
            airborneHeight: .6f, landedSpeed: .3f, landedSeconds: .5f);

        readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        static CrashEvent Run(CrashDetector d, float seconds, bool touching, float altitude, float speed = 0f, float tilt = 0f)
        {
            CrashEvent last = CrashEvent.None;
            for (float t = 0f; t < seconds - 1e-4f; t += Dt)
            {
                CrashEvent e = d.Step(touching, altitude, speed, tilt, Dt, Limits);
                if (e != CrashEvent.None) last = e;
            }
            return last;
        }

        [Test]
        public void AHardImpactIsACrashOnceAndASoftBumpIsNot()
        {
            var d = new CrashDetector();
            Assert.AreEqual(CrashEvent.None, d.Impact(1.2f, Limits), "a bump");
            Assert.AreEqual(CrashEvent.None, d.Impact(float.NaN, Limits));
            Assert.AreEqual(CrashEvent.Crashed, d.Impact(3.5f, Limits));
            Assert.IsTrue(d.HasCrashed);
            Assert.AreEqual(CrashEvent.None, d.Impact(9f, Limits), "one crash until reset");
            Assert.AreEqual(CrashEvent.None, Run(d, 3f, true, .22f, 0f, 120f), "nothing more after a crash");
            d.Reset();
            Assert.IsFalse(d.HasCrashed);
            Assert.AreEqual(CrashEvent.Crashed, d.Impact(5f, Limits), "the next flight can crash again");
        }

        [Test]
        public void SittingOnThePadBeforeLiftOffIsNotALanding()
        {
            var d = new CrashDetector();
            Assert.AreEqual(CrashEvent.None, Run(d, 5f, true, .22f));
            Assert.IsFalse(d.Airborne);
        }

        [Test]
        public void AGentleTouchdownAfterFlightIsOneLanding()
        {
            var d = new CrashDetector();
            Assert.AreEqual(CrashEvent.None, Run(d, 1f, false, 1.5f, 1f));
            Assert.IsTrue(d.Airborne);
            Assert.AreEqual(CrashEvent.None, Run(d, .4f, true, .22f), "not settled long enough yet");
            Assert.AreEqual(CrashEvent.Landed, Run(d, .2f, true, .22f));
            Assert.IsFalse(d.Airborne);
            Assert.AreEqual(CrashEvent.None, Run(d, 3f, true, .22f), "one landing per touchdown");

            // Hop up again and land again.
            Run(d, .5f, false, 1f, 1f);
            Assert.AreEqual(CrashEvent.Landed, Run(d, 1f, true, .22f));
        }

        [Test]
        public void SlidingOrBouncingOnTheGroundIsNotYetALanding()
        {
            var d = new CrashDetector();
            Run(d, 1f, false, 2f, 1f);
            Assert.AreEqual(CrashEvent.None, Run(d, 2f, true, .22f, speed: 1f), "still sliding");
            Assert.AreEqual(CrashEvent.None, Run(d, .3f, true, .22f));
            Assert.AreEqual(CrashEvent.None, Run(d, .1f, false, .4f), "a bounce below airborne height resets the settle timer");
            Assert.AreEqual(CrashEvent.None, Run(d, .4f, true, .22f));
            Assert.AreEqual(CrashEvent.Landed, Run(d, .2f, true, .22f));
        }

        [Test]
        public void LyingTippedOverOnTheGroundIsACrash()
        {
            var d = new CrashDetector();
            Assert.AreEqual(CrashEvent.None, Run(d, .9f, true, .1f, 0f, 90f), "a moment on its side");
            Assert.AreEqual(CrashEvent.None, Run(d, 2f, false, 2f, 3f, 120f), "steep tilt in the air is not tipping over");
            Assert.AreEqual(CrashEvent.None, Run(d, .5f, true, .1f, 0f, 90f));
            Assert.AreEqual(CrashEvent.Crashed, Run(d, .6f, true, .1f, 0f, 90f));
            Assert.IsTrue(d.HasCrashed);
        }

        [Test]
        public void TheDefaultConfigHoldsTheLimitsWithSaneValues()
        {
            var config = Make(ScriptableObject.CreateInstance<DroneConfig>());
            config.ApplyDefaults();
            CrashLimits l = config.CrashLimits;
            Assert.AreEqual(DroneConfig.DefaultCrashImpactSpeedMps, l.ImpactSpeed);
            Assert.Greater(l.AirborneHeight, 0.222f + .1f, "airborne means the skids are clearly off the ground");
            Assert.Greater(l.ImpactSpeed, 1.5f, "settling onto the pad from spawn is never a crash");
            Assert.Greater(l.TipAngle, config.MaxTiltAngle, "a full-stick bank is not tipping over");

            config.CrashImpactSpeed = -1f;
            config.CrashTipAngle = float.NaN;
            config.LandedSettleSeconds = float.PositiveInfinity;
            config.ClampValues();
            Assert.Greater(config.CrashImpactSpeed, 0f);
            Assert.AreEqual(DroneConfig.DefaultCrashTipAngleDeg, config.CrashTipAngle);
            Assert.AreEqual(0f, config.LandedSettleSeconds);
        }

        T Make<T>(T o) where T : Object
        {
            created.Add(o);
            return o;
        }

        (QuadBody quad, DronePilot pilot, FlightInput input) Drone()
        {
            var config = Make(ScriptableObject.CreateInstance<DroneConfig>());
            config.ApplyDefaults();
            var go = Make(new GameObject("Drone"));
            go.AddComponent<Rigidbody>();
            var quad = go.AddComponent<QuadBody>();
            typeof(QuadBody).GetField("config", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(quad, config);
            var input = go.AddComponent<FlightInput>();
            go.AddComponent<FlightController>();
            var pilot = go.AddComponent<DronePilot>();
            pilot.Init();
            return (quad, pilot, input);
        }

        [Test]
        public void TheDroneRaisesItsTelemetryEventsAndACrashDisarmsIt()
        {
            var (quad, pilot, input) = Drone();
            IDroneTelemetry telemetry = quad;
            int crashes = 0, landings = 0;
            telemetry.Crashed += () => crashes++;
            telemetry.Landed += () => landings++;

            for (int i = 0; i < 50; i++) quad.StepDetection(false, 2f, 1f, 5f, Dt);
            for (int i = 0; i < 50; i++) quad.StepDetection(true, .22f, 0f, 2f, Dt);
            Assert.AreEqual(1, landings);

            input.ApplyRawAxes(0f, 0f, 0f, 0f);
            input.ApplyKeyboard(0f, false, 0f, 0f, 0f, 0f, Dt);
            Assert.IsTrue(input.TryArm());
            quad.ReportImpact(8f);
            Assert.AreEqual(1, crashes);
            Assert.IsTrue(quad.HasCrashed);
            pilot.OnCrashed(); // DronePilot subscribes in OnEnable, which EditMode does not run.
            Assert.IsFalse(input.Armed, "a crash stops the motors");

            pilot.ResetToSpawn();
            Assert.IsFalse(quad.HasCrashed, "R clears the crash");
            quad.ReportImpact(8f);
            Assert.AreEqual(2, crashes);
        }

        // Physics stops reporting contacts for a drone that rests with its motors off; seen in Play mode on the pad.
        [Test]
        public void ADroneAsleepOnTheGroundStillTouchesIt()
        {
            Assert.IsTrue(QuadBody.StillTouching(reported: true, asleep: false, before: false));
            Assert.IsTrue(QuadBody.StillTouching(reported: false, asleep: true, before: true));
            Assert.IsFalse(QuadBody.StillTouching(reported: false, asleep: false, before: true), "lifted off");
            Assert.IsFalse(QuadBody.StillTouching(reported: false, asleep: true, before: false));
        }

        [Test]
        public void AQuadBodyCrashFailsTheMission()
        {
            var (quad, _, _) = Drone();
            var mission = Make(ScriptableObject.CreateInstance<MissionDefinition>());
            using var runner = new MissionRunner(mission, quad);
            quad.ReportImpact(6f);
            Assert.AreEqual(MissionState.Failed, runner.State);
            Assert.AreEqual(MissionFailReason.Crashed, runner.FailReason);
        }

        // The ray from the centre also meets the drone's own landing-gear collider; it must measure to the ground.
        [Test]
        public void AltitudeIsMeasuredToTheGroundNotToTheDronesOwnLandingGear()
        {
            var ground = Make(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ground.transform.position = new Vector3(0f, -.5f, 0f);
            ground.transform.localScale = new Vector3(20f, 1f, 20f);

            var (quad, _, _) = Drone();
            var gear = quad.gameObject.AddComponent<BoxCollider>();
            gear.center = new Vector3(0f, -.12f, 0f);
            gear.size = new Vector3(.26f, .2f, .32f);
            quad.GetComponent<Rigidbody>().isKinematic = true;
            quad.transform.position = new Vector3(0f, 1.5f, 0f);
            quad.GetComponent<Rigidbody>().position = quad.transform.position;
            Physics.SyncTransforms();

            Assert.AreEqual(1.5f, quad.AltitudeAgl, .01f);
        }

        [Test]
        public void TheFlightHelpTellsACrashedPilotToReset()
        {
            StringAssert.Contains("Crashed! Press R", FlightHelpText.Status(false, 0f, true, .2f, .05f, .6f, crashed: true));
            StringAssert.DoesNotContain("Press Space", FlightHelpText.Status(false, 0f, true, .2f, .05f, .6f, crashed: true));
        }
    }
}
