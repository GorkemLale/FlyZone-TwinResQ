using System.Collections.Generic;
using System.Reflection;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    /// <summary>Issue #95: acro (rate) flight mode.</summary>
    public sealed class AcroModeTests
    {
        const float Dt = .01f;

        readonly List<Object> created = new List<Object>();

        [SetUp]
        public void SetUp() => SettingsInMemory.Fresh();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        DroneConfig Config()
        {
            var c = ScriptableObject.CreateInstance<DroneConfig>();
            created.Add(c);
            c.ApplyDefaults();
            return c;
        }

        // Rotation only: controller → motor lag → force model torque → body rates (with angular damping) → attitude.
        sealed class Spin
        {
            readonly DroneConfig config;
            readonly AngleModeController controller = new AngleModeController();
            Vector4 thrust;
            public Quaternion Attitude = Quaternion.identity;
            public Vector3 Rate; // body rad/s

            public Spin(DroneConfig config)
            {
                this.config = config;
                float hover = config.HoverThrottle * config.MotorMaxThrust;
                thrust = new Vector4(hover, hover, hover, hover);
            }

            public void Run(float seconds, float roll, FlightMode mode)
            {
                Vector3 inertia = QuadForceModel.InertiaTensor(config);
                for (float t = 0f; t < seconds - 1e-4f; t += Dt)
                {
                    Vector4 motors = controller.Step(config.HoverThrottle, roll, 0f, 0f, Attitude, Rate, Dt, config, mode);
                    for (int i = 0; i < 4; i++) thrust[i] = MotorModel.Step(thrust[i], motors[i], Dt, config);
                    var (_, torque) = QuadForceModel.Evaluate(thrust, config);
                    Rate += new Vector3(torque.x / inertia.x, torque.y / inertia.y, torque.z / inertia.z) * Dt;
                    Rate /= 1f + config.AngularDrag * Dt;
                    Attitude *= Quaternion.AngleAxis(Rate.magnitude * Dt * Mathf.Rad2Deg, Rate.sqrMagnitude > 0f ? Rate.normalized : Vector3.forward);
                }
            }

            public float Bank
            {
                get
                {
                    Vector3 up = Quaternion.Inverse(Attitude) * Vector3.up;
                    return Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg;
                }
            }
        }

        [Test]
        public void InAcroFullStickSpinsAtTheMaxRateAndCentredSticksKeepTheTilt()
        {
            var config = Config();
            var spin = new Spin(config);
            spin.Run(.6f, .5f, FlightMode.Acro);
            Assert.AreEqual(.5f * config.MaxRollRate, spin.Rate.z * Mathf.Rad2Deg, .15f * config.MaxRollRate,
                "half stick asks for half the max roll rate");

            spin.Run(1.5f, 0f, FlightMode.Acro);
            float held = spin.Bank;
            Assert.Greater(held, 20f, "the drone kept a clear bank");
            Assert.AreEqual(0f, spin.Rate.z * Mathf.Rad2Deg, 3f, "centred sticks stop the rotation");
            spin.Run(1.5f, 0f, FlightMode.Acro);
            Assert.AreEqual(held, spin.Bank, 3f, "and the tilt stays: no self-level in acro");

            spin.Run(3f, 0f, FlightMode.Angle);
            Assert.AreEqual(0f, spin.Bank, 2f, "angle mode levels it again");
        }

        [Test]
        public void AcroGivesNoLevellingTorqueWhileAngleModeDoes()
        {
            var config = Config();
            Quaternion tilted = Quaternion.Euler(0f, 0f, 25f);
            Vector4 acro = new AngleModeController().Step(.5f, 0f, 0f, 0f, tilted, Vector3.zero, Dt, config, FlightMode.Acro);
            Vector4 angle = new AngleModeController().Step(.5f, 0f, 0f, 0f, tilted, Vector3.zero, Dt, config, FlightMode.Angle);
            Assert.AreEqual(0f, QuadForceModel.Evaluate(acro * config.MotorMaxThrust, config).torque.z, 1e-4f);
            Assert.Less(QuadForceModel.Evaluate(angle * config.MotorMaxThrust, config).torque.z, 0f, "angle mode rolls it back");
        }

        (GameObject go, DronePilot pilot, FlightInput input, FlightController controller) Drone(DroneConfig config)
        {
            var go = new GameObject("Drone");
            created.Add(go);
            go.AddComponent<Rigidbody>();
            var quad = go.AddComponent<QuadBody>();
            typeof(QuadBody).GetField("config", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(quad, config);
            var input = go.AddComponent<FlightInput>();
            var controller = go.AddComponent<FlightController>();
            var pilot = go.AddComponent<DronePilot>();
            pilot.Init();
            return (go, pilot, input, controller);
        }

        [Test]
        public void MTogglesTheModeHandsOverTheThrottleAndResetGoesBackToAngle()
        {
            var config = Config();
            config.AltHoldOnByDefault = true;
            var (_, pilot, input, controller) = Drone(config);
            Assert.AreEqual(FlightMode.Angle, pilot.Mode, "every flight starts in angle mode");

            input.ApplyRawAxes(0f, 0f, 0f, 0f);
            input.ApplyKeyboard(0f, false, 0f, 0f, 0f, 0f, Dt);
            Assert.IsTrue(input.TryArm());
            typeof(DronePilot).GetField("lastThrottle", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(pilot, .61f);

            pilot.ToggleFlightMode();
            Assert.AreEqual(FlightMode.Acro, pilot.Mode);
            Assert.AreEqual(.61f, input.Throttle, 1e-5f, "the assist's throttle carries on in acro");
            Assert.IsTrue(pilot.AltitudeHoldOn, "the assist stays chosen");
            Assert.IsNull(pilot.HeldAltitude, "but holds nothing while acro is on");

            pilot.ToggleFlightMode();
            Assert.AreEqual(FlightMode.Angle, pilot.Mode);

            pilot.ToggleFlightMode();
            pilot.ResetToSpawn();
            Assert.AreEqual(FlightMode.Angle, pilot.Mode, "back on the pad it levels itself again");
            Assert.AreEqual(FlightMode.Angle, controller.Mode);
        }

        [Test]
        public void AnInstructorCanLockAcroOut()
        {
            var config = Config();
            config.AllowAcroMode = false;
            var (_, pilot, _, _) = Drone(config);
            pilot.ToggleFlightMode();
            Assert.AreEqual(FlightMode.Angle, pilot.Mode);
            Assert.IsTrue(Config().AllowAcroMode, "allowed by default");
        }

        [Test]
        public void TheHelpListsMAndWarnsInAcro()
        {
            CollectionAssert.Contains(FlyZone.Core.Text.KeyList.Flight, ("M", "flight mode (angle / acro)"));
            string acro = FlightHelpText.Status(true, .6f, true, 1f, .05f, altitudeHold: true, acro: true);
            StringAssert.Contains("ACRO mode (M)", acro);
            StringAssert.DoesNotContain("Altitude hold", acro, "the paused assist line gives way");
            StringAssert.DoesNotContain("ACRO", FlightHelpText.Status(true, .6f, true, 1f, .05f, altitudeHold: true));
        }
    }
}
