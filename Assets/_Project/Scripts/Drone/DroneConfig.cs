using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Flight model tunables for a quadcopter. Defaults represent a ZD550-class
    /// reference aircraft (~3.0 kg, hovering at 60% throttle).
    /// </summary>
    [CreateAssetMenu(fileName = "NewDroneConfig", menuName = "FlyZone/Drone Config", order = 0)]
    public class DroneConfig : ScriptableObject
    {
        public const float MinMassKg = 0.01f;
        public const float MinArmLengthM = 0.01f;
        public const float MinMotorMaxThrustN = 0.01f;
        public const float MinMotorTimeConstantS = 0.001f;
        public const float MaxAllowedTiltAngleDeg = 89f;

        public const float DefaultTotalMassKg = 3.0f;
        public const float DefaultArmLengthM = 0.275f; // TODO(human): verify exact ZD550 motor-to-center radius
        public const float DefaultHoverThrottle = 0.60f;
        // Chosen so m * g / (4 * T_max) = 3.0 * 9.81 / (4 * 12.2625) = 0.60 exactly.
        public const float DefaultMotorMaxThrustN =
            (DefaultTotalMassKg * DroneConfigMath.StandardGravityMps2)
            / (DroneConfigMath.QuadcopterMotorCount * DefaultHoverThrottle);
        public const float DefaultMotorTimeConstantS = 0.05f; // TODO(human): tune
        public const float DefaultLinearDrag = 0.2f; // TODO(human): tune
        public const float DefaultAngularDrag = 0.5f; // TODO(human): tune
        public const float DefaultYawTorqueCoefficient = 0.02f; // TODO(human): tune
        public const float DefaultMaxRollRateDegPerSec = 220f; // TODO(human): tune
        public const float DefaultMaxPitchRateDegPerSec = 220f; // TODO(human): tune
        public const float DefaultMaxYawRateDegPerSec = 120f; // TODO(human): tune
        public const float DefaultMaxTiltAngleDeg = 35f; // TODO(human): tune
        public const float DefaultCrashImpactSpeedMps = 3.5f; // TODO(human): tune (how hard a hit breaks props or gear)
        public const float DefaultCrashTipAngleDeg = 75f; // TODO(human): tune
        public const float DefaultCrashTipSeconds = 1.0f; // TODO(human): tune
        // The skids sit 0.222 m below the centre (DroneModelSpec), so 0.6 m means the skids are clearly off the ground.
        public const float DefaultAirborneHeightM = 0.6f; // TODO(human): tune
        public const float DefaultLandedMaxSpeedMps = 0.3f; // TODO(human): tune
        public const float DefaultLandedSettleSeconds = 0.5f; // TODO(human): tune
        public const bool DefaultAltHoldOn = true; // TODO(human): decide (assist on for beginners)
        public const float DefaultAltHoldMaxClimbRateMps = 3.5f; // TODO(human): tune
        public const float DefaultAltHoldMaxDescentRateMps = 2.0f; // TODO(human): tune
        public const float DefaultAltHoldAltitudeGain = 2.0f; // TODO(human): tune
        public const float DefaultAltHoldMaxAccelMps2 = 8f; // TODO(human): tune
        public const float DefaultAltHoldStickDeadband = 0.1f; // TODO(human): tune
        // W and S are all or nothing: a tap moves the drone a little, a long press brings the full climb rate.
        public const float DefaultAltHoldKeyStart = 0.3f; // TODO(human): tune
        public const float DefaultAltHoldKeyRampSeconds = 1.6f; // TODO(human): tune
        public const float DefaultPosHoldPositionGain = 1.2f; // TODO(human): tune
        public const float DefaultPosHoldMaxSpeedMps = 2.0f; // TODO(human): tune
        public const float DefaultPosHoldMaxTiltDeg = 20f; // TODO(human): tune
        // Hover assist: after a climb or a flight the drone stops first. It takes the height once it is slower than this, and the
        // place once it is slow and level, or at the latest after this time.
        public const float AltHoldTakeSpeedMps = 0.2f; // TODO(human): tune
        public const float PosHoldTakeSpeedMps = 0.3f; // TODO(human): tune
        public const float PosHoldTakeTiltDeg = 5f; // TODO(human): tune
        public const float PosHoldBrakeSeconds = 3f; // TODO(human): tune
        // The rate gains below were tuned on the ZD550 defaults; other builds get them scaled to the same response (#102).
        public const bool DefaultScaleRateGains = true;
        public const bool DefaultAllowAcroMode = true; // TODO(human): decide (instructors may lock acro out)
        public const float DefaultFieldHalfExtent = 54f;
        public const float DefaultFlightCeiling = 30f;
        public const float DefaultFenceWarningDistance = 9f;
        public const float DefaultFenceResetDistance = 4f;
        public const float DefaultFenceSpeedGain = 1.5f;
        public const float DefaultFenceBraking = 12f;

        public const float DefaultWindSpeedMps = 0.8f; // TODO(human): tune (light air, so the first hover stays easy; 0 = still air)
        public const float DefaultWindFromDegrees = 90f; // TODO(human): tune (from +X, the east)
        public const float DefaultWindGustSpeedMps = 0.5f; // TODO(human): tune
        public const float DefaultWindGustPeriodS = 5f; // TODO(human): tune
        public const float DefaultWindDirectionWobbleDeg = 25f; // TODO(human): tune
        public const float DefaultWindVerticalTurbulenceMps = 0.2f; // TODO(human): tune

        // Heading hold (angle mode, yaw stick centred): it takes the heading once a turn is slower than this, and takes a new
        // one when something has knocked the drone further round than this.
        public const float HeadingHoldMaxRateDegPerSec = 10f; // TODO(human): tune
        public const float HeadingHoldMaxErrorDeg = 45f; // TODO(human): tune

        private static readonly PidGains DefaultAttitudeRollPid = new PidGains(4.5f, 0f, 0f, 0f); // TODO(human): tune
        private static readonly PidGains DefaultAttitudePitchPid = new PidGains(4.5f, 0f, 0f, 0f); // TODO(human): tune
        private static readonly PidGains DefaultAttitudeYawPid = new PidGains(2.0f, 0f, 0f, 0f); // TODO(human): tune
        private static readonly PidGains DefaultRateRollPid = new PidGains(0.004f, 0.001f, 0.00005f, 0.3f); // TODO(human): tune
        private static readonly PidGains DefaultRatePitchPid = new PidGains(0.004f, 0.001f, 0.00005f, 0.3f); // TODO(human): tune
        private static readonly PidGains DefaultRateYawPid = new PidGains(0.2f, 0.1f, 0f, 0.3f); // TODO(human): tune
        private static readonly PidGains DefaultAltHoldClimbPid = new PidGains(5f, 0.8f, 0f, 3f); // TODO(human): tune
        private static readonly PidGains DefaultPosHoldSpeedPid = new PidGains(2.4f, 0.8f, 0f, 1.5f); // TODO(human): tune

        [Header("Airframe & Propulsion")]
        [Min(MinMassKg)]
        [Tooltip("Total aircraft mass including battery and payload (kg).")]
        [SerializeField] private float totalMass = DefaultTotalMassKg;

        [Min(MinArmLengthM)]
        [Tooltip("Distance from the drone center to each motor shaft (m).")]
        [SerializeField] private float armLength = DefaultArmLengthM;

        [Min(MinMotorMaxThrustN)]
        [Tooltip("Maximum static thrust per motor and propeller at full throttle (N).")]
        [SerializeField] private float motorMaxThrust = DefaultMotorMaxThrustN;

        [Min(MinMotorTimeConstantS)]
        [Tooltip("First-order motor and ESC lag time constant tau (s).")]
        [SerializeField] private float motorTimeConstant = DefaultMotorTimeConstantS;

        [Min(0f)]
        [Tooltip("Linear aerodynamic damping applied to the Rigidbody (1/s).")]
        [SerializeField] private float linearDrag = DefaultLinearDrag;

        [Min(0f)]
        [Tooltip("Angular aerodynamic damping applied to the Rigidbody (1/s).")]
        [SerializeField] private float angularDrag = DefaultAngularDrag;

        [Min(0f)]
        [Tooltip("Ratio of rotor reaction yaw torque to motor thrust (N*m/N, equivalent to m).")]
        [SerializeField] private float yawTorqueCoefficient = DefaultYawTorqueCoefficient;

        [Header("Attitude PID (Outer Loop)")]
        [Tooltip("Roll attitude PID gains (error in deg, target rate output in deg/s; Kp in 1/s, Ki in 1/s^2, Kd dimensionless).")]
        [SerializeField] private PidGains attitudeRollPid = DefaultAttitudeRollPid;

        [Tooltip("Pitch attitude PID gains (error in deg, target rate output in deg/s; Kp in 1/s, Ki in 1/s^2, Kd dimensionless).")]
        [SerializeField] private PidGains attitudePitchPid = DefaultAttitudePitchPid;

        [Tooltip("Yaw attitude PID gains (error in deg, target rate output in deg/s; Kp in 1/s, Ki in 1/s^2, Kd dimensionless).")]
        [SerializeField] private PidGains attitudeYawPid = DefaultAttitudeYawPid;

        [Header("Rate PID (Inner Loop)")]
        [Tooltip("Roll rate PID gains (error in deg/s, normalized output [-1, 1]; Kp in s/deg, Ki in 1/deg, Kd in s^2/deg).")]
        [SerializeField] private PidGains rateRollPid = DefaultRateRollPid;

        [Tooltip("Pitch rate PID gains (error in deg/s, normalized output [-1, 1]; Kp in s/deg, Ki in 1/deg, Kd in s^2/deg).")]
        [SerializeField] private PidGains ratePitchPid = DefaultRatePitchPid;

        [Tooltip("Yaw rate PID gains (error in deg/s, normalized output [-1, 1]; Kp in s/deg, Ki in 1/deg, Kd in s^2/deg).")]
        [SerializeField] private PidGains rateYawPid = DefaultRateYawPid;

        [Header("Rate Gain Scaling")]
        [Tooltip("Scale the rate loop's output by how much stronger or weaker this drone turns than the one the rate gains " +
                 "were tuned on (thrust / (mass x arm), and / arm² for yaw), so a light, short-armed build responds like the " +
                 "reference instead of oscillating. Off sends the gains unchanged.")]
        [SerializeField] private bool scaleRateGains = DefaultScaleRateGains;

        [Tooltip("Total mass of the drone the rate gains were tuned on (kg).")]
        [SerializeField] private float gainsTunedForMass = DefaultTotalMassKg;

        [Tooltip("Arm length of the drone the rate gains were tuned on (m).")]
        [SerializeField] private float gainsTunedForArmLength = DefaultArmLengthM;

        [Tooltip("Per-motor maximum thrust of the drone the rate gains were tuned on (N).")]
        [SerializeField] private float gainsTunedForMotorThrust = DefaultMotorMaxThrustN;

        [Header("Control Limits")]
        [Min(0f)]
        [Tooltip("Maximum commanded roll angular rate (deg/s).")]
        [SerializeField] private float maxRollRate = DefaultMaxRollRateDegPerSec;

        [Min(0f)]
        [Tooltip("Maximum commanded pitch angular rate (deg/s).")]
        [SerializeField] private float maxPitchRate = DefaultMaxPitchRateDegPerSec;

        [Min(0f)]
        [Tooltip("Maximum commanded yaw angular rate (deg/s).")]
        [SerializeField] private float maxYawRate = DefaultMaxYawRateDegPerSec;

        [Range(0f, MaxAllowedTiltAngleDeg)]
        [Tooltip("Maximum commanded roll or pitch tilt angle in angle mode (deg).")]
        [SerializeField] private float maxTiltAngle = DefaultMaxTiltAngleDeg;

        [Header("Crash & Landing Detection")]
        [Min(0.1f)]
        [Tooltip("A collision at this relative speed or faster is a crash (m/s).")]
        [SerializeField] private float crashImpactSpeed = DefaultCrashImpactSpeedMps;

        [Range(10f, 180f)]
        [Tooltip("Lying on the ground tilted this far or more counts as tipped over (deg).")]
        [SerializeField] private float crashTipAngle = DefaultCrashTipAngleDeg;

        [Min(0f)]
        [Tooltip("How long the drone may lie tipped over before it counts as a crash (s).")]
        [SerializeField] private float crashTipSeconds = DefaultCrashTipSeconds;

        [Min(0f)]
        [Tooltip("Height of the drone's centre above the ground that counts as airborne (m). A landing needs a flight first.")]
        [SerializeField] private float airborneHeight = DefaultAirborneHeightM;

        [Min(0f)]
        [Tooltip("Touching the ground slower than this counts as settled for a landing (m/s).")]
        [SerializeField] private float landedMaxSpeed = DefaultLandedMaxSpeedMps;

        [Min(0f)]
        [Tooltip("How long the drone must stay settled on the ground for a landing (s).")]
        [SerializeField] private float landedSettleSeconds = DefaultLandedSettleSeconds;

        [Header("Flight Modes")]
        [Tooltip("Let the pilot switch to acro (rate) mode with M. Off keeps every flight in self-level angle mode.")]
        [SerializeField] private bool allowAcroMode = DefaultAllowAcroMode;

        [Header("Hover Assist: Height")]
        [Tooltip("Start each flight with the hover assist on (G toggles it).")]
        [SerializeField] private bool altHoldOnByDefault = DefaultAltHoldOn;

        [Min(0.1f)]
        [Tooltip("Climb rate at full up command (m/s).")]
        [SerializeField] private float altHoldMaxClimbRate = DefaultAltHoldMaxClimbRateMps;

        [Min(0.1f)]
        [Tooltip("Descent rate at full down command (m/s).")]
        [SerializeField] private float altHoldMaxDescentRate = DefaultAltHoldMaxDescentRateMps;

        [Min(0f)]
        [Tooltip("Height loop gain: climb-rate target per metre of height error (1/s).")]
        [SerializeField] private float altHoldAltitudeGain = DefaultAltHoldAltitudeGain;

        [Tooltip("Climb-rate PI gains (error in m/s, output vertical acceleration in m/s^2; Kp in 1/s, Ki in 1/s^2).")]
        [SerializeField] private PidGains altHoldClimbPid = DefaultAltHoldClimbPid;

        [Min(0.1f)]
        [Tooltip("Largest vertical acceleration the assist asks for, up or down (m/s^2).")]
        [SerializeField] private float altHoldMaxAccel = DefaultAltHoldMaxAccelMps2;

        [Range(0f, 0.9f)]
        [Tooltip("Hold band around the throttle stick's middle, as a fraction of its half travel.")]
        [SerializeField] private float altHoldStickDeadband = DefaultAltHoldStickDeadband;

        [Range(0.05f, 1f)]
        [Tooltip("Share of the climb or descent rate that W or S asks for at the moment it is pressed.")]
        [SerializeField] private float altHoldKeyStart = DefaultAltHoldKeyStart;

        [Min(0f)]
        [Tooltip("How long W or S is held until it asks for the full rate (s).")]
        [SerializeField] private float altHoldKeyRampSeconds = DefaultAltHoldKeyRampSeconds;

        [Header("Hover Assist: Place")]
        [Min(0f)]
        [Tooltip("Place loop gain: speed target per metre away from the held place (1/s).")]
        [SerializeField] private float posHoldPositionGain = DefaultPosHoldPositionGain;

        [Tooltip("Ground-speed PI gains (error in m/s, output horizontal acceleration in m/s^2; Kp in 1/s, Ki in 1/s^2). " +
                 "The integral leans the drone into a steady wind; Kd is not used.")]
        [SerializeField] private PidGains posHoldSpeedPid = DefaultPosHoldSpeedPid;

        [Min(0.1f)]
        [Tooltip("Fastest return to the held place (m/s).")]
        [SerializeField] private float posHoldMaxSpeed = DefaultPosHoldMaxSpeedMps;

        [Range(1f, MaxAllowedTiltAngleDeg)]
        [Tooltip("Largest tilt used to brake and to hold the place (deg).")]
        [SerializeField] private float posHoldMaxTilt = DefaultPosHoldMaxTiltDeg;

        [Header("Flight Area")]
        [Tooltip("Distance from the pad to each side (m). TrainingField spans ±60 m.")]
        [SerializeField] private float fieldHalfExtent = DefaultFieldHalfExtent;
        [Tooltip("Maximum height above field level (m).")]
        [SerializeField] private float flightCeiling = DefaultFlightCeiling;
        [Tooltip("Distance inside the fence where warnings and angle-mode braking start (m).")]
        [SerializeField] private float fenceWarningDistance = DefaultFenceWarningDistance;
        [Tooltip("Overshoot before returning to the pad in any mode (m). Keep inside the ground edge.")]
        [SerializeField] private float fenceResetDistance = DefaultFenceResetDistance;
        [Tooltip("Allowed outward speed per metre remaining, reversed outside (1/s).")]
        [SerializeField] private float fenceSpeedGain = DefaultFenceSpeedGain;
        [Tooltip("Maximum change in speed per second near each limit (m/s²).")]
        [SerializeField] private float fenceBraking = DefaultFenceBraking;

        [Header("Wind")]
        [Min(0f)]
        [Tooltip("Mean wind speed (m/s). 0 with no gusts is still air.")]
        [SerializeField] private float windSpeed = DefaultWindSpeedMps;

        [Tooltip("Direction the mean wind blows from, clockwise from +Z (north): 90 is from +X (east).")]
        [SerializeField] private float windFromDegrees = DefaultWindFromDegrees;

        [Min(0f)]
        [Tooltip("Largest gust change of the wind speed, up or down (m/s).")]
        [SerializeField] private float windGustSpeed = DefaultWindGustSpeedMps;

        [Min(0.5f)]
        [Tooltip("Typical time between gust peaks (s).")]
        [SerializeField] private float windGustPeriod = DefaultWindGustPeriodS;

        [Range(0f, 180f)]
        [Tooltip("Largest swing of the wind direction around its mean (degrees).")]
        [SerializeField] private float windDirectionWobble = DefaultWindDirectionWobbleDeg;

        [Min(0f)]
        [Tooltip("Largest up or down air movement (m/s).")]
        [SerializeField] private float windVerticalTurbulence = DefaultWindVerticalTurbulenceMps;

        /// <summary>Total aircraft mass (kg).</summary>
        public float TotalMass { get => totalMass; internal set => totalMass = value; }

        /// <summary>Distance from drone center to each motor shaft (m).</summary>
        public float ArmLength { get => armLength; internal set => armLength = value; }

        /// <summary>Maximum static thrust per motor (N).</summary>
        public float MotorMaxThrust { get => motorMaxThrust; internal set => motorMaxThrust = value; }

        /// <summary>First-order motor lag time constant tau (s).</summary>
        public float MotorTimeConstant { get => motorTimeConstant; internal set => motorTimeConstant = value; }

        /// <summary>Linear aerodynamic damping (1/s).</summary>
        public float LinearDrag { get => linearDrag; internal set => linearDrag = value; }

        /// <summary>Angular aerodynamic damping (1/s).</summary>
        public float AngularDrag { get => angularDrag; internal set => angularDrag = value; }

        /// <summary>Ratio of reaction yaw torque to thrust (N*m/N).</summary>
        public float YawTorqueCoefficient { get => yawTorqueCoefficient; internal set => yawTorqueCoefficient = value; }

        /// <summary>Outer-loop roll attitude PID gains.</summary>
        public PidGains AttitudeRollPid { get => attitudeRollPid; internal set => attitudeRollPid = value; }

        /// <summary>Outer-loop pitch attitude PID gains.</summary>
        public PidGains AttitudePitchPid { get => attitudePitchPid; internal set => attitudePitchPid = value; }

        /// <summary>Outer-loop yaw attitude PID gains.</summary>
        public PidGains AttitudeYawPid { get => attitudeYawPid; internal set => attitudeYawPid = value; }

        /// <summary>Inner-loop roll rate PID gains.</summary>
        public PidGains RateRollPid { get => rateRollPid; internal set => rateRollPid = value; }

        /// <summary>Inner-loop pitch rate PID gains.</summary>
        public PidGains RatePitchPid { get => ratePitchPid; internal set => ratePitchPid = value; }

        /// <summary>Inner-loop yaw rate PID gains.</summary>
        public PidGains RateYawPid { get => rateYawPid; internal set => rateYawPid = value; }

        /// <summary>Maximum commanded roll rate (deg/s).</summary>
        public float MaxRollRate { get => maxRollRate; internal set => maxRollRate = value; }

        /// <summary>Maximum commanded pitch rate (deg/s).</summary>
        public float MaxPitchRate { get => maxPitchRate; internal set => maxPitchRate = value; }

        /// <summary>Maximum commanded yaw rate (deg/s).</summary>
        public float MaxYawRate { get => maxYawRate; internal set => maxYawRate = value; }

        /// <summary>Maximum commanded tilt angle in angle mode (deg).</summary>
        public float MaxTiltAngle { get => maxTiltAngle; internal set => maxTiltAngle = value; }

        /// <summary>A collision at this relative speed or faster is a crash (m/s).</summary>
        public float CrashImpactSpeed { get => crashImpactSpeed; internal set => crashImpactSpeed = value; }

        /// <summary>Tilt on the ground that counts as tipped over (deg).</summary>
        public float CrashTipAngle { get => crashTipAngle; internal set => crashTipAngle = value; }

        /// <summary>Time tipped over on the ground before a crash (s).</summary>
        public float CrashTipSeconds { get => crashTipSeconds; internal set => crashTipSeconds = value; }

        /// <summary>Height of the centre above ground that counts as airborne (m).</summary>
        public float AirborneHeight { get => airborneHeight; internal set => airborneHeight = value; }

        /// <summary>Speed below which a touching drone is settled (m/s).</summary>
        public float LandedMaxSpeed { get => landedMaxSpeed; internal set => landedMaxSpeed = value; }

        /// <summary>Time settled on the ground for a landing (s).</summary>
        public float LandedSettleSeconds { get => landedSettleSeconds; internal set => landedSettleSeconds = value; }

        public bool AllowAcroMode { get => allowAcroMode; internal set => allowAcroMode = value; }

        public bool ScaleRateGains { get => scaleRateGains; internal set => scaleRateGains = value; }
        public float GainsTunedForMass { get => gainsTunedForMass; internal set => gainsTunedForMass = value; }
        public float GainsTunedForArmLength { get => gainsTunedForArmLength; internal set => gainsTunedForArmLength = value; }
        public float GainsTunedForMotorThrust { get => gainsTunedForMotorThrust; internal set => gainsTunedForMotorThrust = value; }

        /// <summary>Factor on the roll and pitch rate loop outputs (1 for the drone the gains were tuned on).</summary>
        public float RollPitchRateGainScale => scaleRateGains
            ? DroneConfigMath.RateGainScale(totalMass, armLength, motorMaxThrust, gainsTunedForMass, gainsTunedForArmLength, gainsTunedForMotorThrust, 1)
            : 1f;

        /// <summary>Factor on the yaw rate loop output (1 for the drone the gains were tuned on).</summary>
        public float YawRateGainScale => scaleRateGains
            ? DroneConfigMath.RateGainScale(totalMass, armLength, motorMaxThrust, gainsTunedForMass, gainsTunedForArmLength, gainsTunedForMotorThrust, 2)
            : 1f;
        public bool AltHoldOnByDefault { get => altHoldOnByDefault; internal set => altHoldOnByDefault = value; }
        public float AltHoldMaxClimbRate { get => altHoldMaxClimbRate; internal set => altHoldMaxClimbRate = value; }
        public float AltHoldMaxDescentRate { get => altHoldMaxDescentRate; internal set => altHoldMaxDescentRate = value; }
        public float AltHoldAltitudeGain { get => altHoldAltitudeGain; internal set => altHoldAltitudeGain = value; }
        public PidGains AltHoldClimbPid { get => altHoldClimbPid; internal set => altHoldClimbPid = value; }
        public float AltHoldMaxAccel { get => altHoldMaxAccel; internal set => altHoldMaxAccel = value; }
        public float AltHoldStickDeadband { get => altHoldStickDeadband; internal set => altHoldStickDeadband = value; }
        public float AltHoldKeyStart { get => altHoldKeyStart; internal set => altHoldKeyStart = value; }
        public float AltHoldKeyRampSeconds { get => altHoldKeyRampSeconds; internal set => altHoldKeyRampSeconds = value; }
        public float PosHoldPositionGain { get => posHoldPositionGain; internal set => posHoldPositionGain = value; }
        public PidGains PosHoldSpeedPid { get => posHoldSpeedPid; internal set => posHoldSpeedPid = value; }
        public float PosHoldMaxSpeed { get => posHoldMaxSpeed; internal set => posHoldMaxSpeed = value; }
        public float PosHoldMaxTilt { get => posHoldMaxTilt; internal set => posHoldMaxTilt = value; }

        public float FieldHalfExtent { get => fieldHalfExtent; internal set => fieldHalfExtent = value; }
        public float FlightCeiling { get => flightCeiling; internal set => flightCeiling = value; }
        public float FenceWarningDistance { get => fenceWarningDistance; internal set => fenceWarningDistance = value; }
        public float FenceResetDistance { get => fenceResetDistance; internal set => fenceResetDistance = value; }
        public float FenceSpeedGain { get => fenceSpeedGain; internal set => fenceSpeedGain = value; }
        public float FenceBraking { get => fenceBraking; internal set => fenceBraking = value; }

        public float WindSpeed { get => windSpeed; internal set => windSpeed = value; }
        public float WindFromDegrees { get => windFromDegrees; internal set => windFromDegrees = value; }
        public float WindGustSpeed { get => windGustSpeed; internal set => windGustSpeed = value; }
        public float WindGustPeriod { get => windGustPeriod; internal set => windGustPeriod = value; }
        public float WindDirectionWobble { get => windDirectionWobble; internal set => windDirectionWobble = value; }
        public float WindVerticalTurbulence { get => windVerticalTurbulence; internal set => windVerticalTurbulence = value; }

        /// <summary>The wind settings as one value for <see cref="WindModel"/>.</summary>
        public WindSettings Wind => new WindSettings(windSpeed, windFromDegrees, windGustSpeed, windGustPeriod,
            windDirectionWobble, windVerticalTurbulence);

        /// <summary>The crash and landing limits as one value for <see cref="CrashDetector"/>.</summary>
        public CrashLimits CrashLimits => new CrashLimits(crashImpactSpeed, crashTipAngle, crashTipSeconds,
            airborneHeight, landedMaxSpeed, landedSettleSeconds);

        /// <summary>Combined maximum static thrust across all four motors (N).</summary>
        public float TotalMaxThrust => DroneConfigMath.TotalMaxThrust(motorMaxThrust);

        /// <summary>Derived hover throttle fraction m * g / (4 * T_max).</summary>
        public float HoverThrottle => DroneConfigMath.HoverThrottle(totalMass, motorMaxThrust);

        /// <summary>Derived static thrust-to-weight ratio (dimensionless).</summary>
        public float ThrustToWeight => DroneConfigMath.ThrustToWeight(totalMass, motorMaxThrust);

        /// <summary>
        /// Resets all tunables to the ZD550-class defaults.
        /// </summary>
        public void ApplyDefaults()
        {
            totalMass = DefaultTotalMassKg;
            armLength = DefaultArmLengthM;
            motorMaxThrust = DefaultMotorMaxThrustN;
            motorTimeConstant = DefaultMotorTimeConstantS;
            linearDrag = DefaultLinearDrag;
            angularDrag = DefaultAngularDrag;
            yawTorqueCoefficient = DefaultYawTorqueCoefficient;

            attitudeRollPid = DefaultAttitudeRollPid;
            attitudePitchPid = DefaultAttitudePitchPid;
            attitudeYawPid = DefaultAttitudeYawPid;
            rateRollPid = DefaultRateRollPid;
            ratePitchPid = DefaultRatePitchPid;
            rateYawPid = DefaultRateYawPid;

            scaleRateGains = DefaultScaleRateGains;
            gainsTunedForMass = DefaultTotalMassKg;
            gainsTunedForArmLength = DefaultArmLengthM;
            gainsTunedForMotorThrust = DefaultMotorMaxThrustN;

            maxRollRate = DefaultMaxRollRateDegPerSec;
            maxPitchRate = DefaultMaxPitchRateDegPerSec;
            maxYawRate = DefaultMaxYawRateDegPerSec;
            maxTiltAngle = DefaultMaxTiltAngleDeg;

            crashImpactSpeed = DefaultCrashImpactSpeedMps;
            crashTipAngle = DefaultCrashTipAngleDeg;
            crashTipSeconds = DefaultCrashTipSeconds;
            airborneHeight = DefaultAirborneHeightM;
            landedMaxSpeed = DefaultLandedMaxSpeedMps;
            landedSettleSeconds = DefaultLandedSettleSeconds;

            allowAcroMode = DefaultAllowAcroMode;
            altHoldOnByDefault = DefaultAltHoldOn;
            altHoldMaxClimbRate = DefaultAltHoldMaxClimbRateMps;
            altHoldMaxDescentRate = DefaultAltHoldMaxDescentRateMps;
            altHoldAltitudeGain = DefaultAltHoldAltitudeGain;
            altHoldClimbPid = DefaultAltHoldClimbPid;
            altHoldMaxAccel = DefaultAltHoldMaxAccelMps2;
            altHoldStickDeadband = DefaultAltHoldStickDeadband;
            altHoldKeyStart = DefaultAltHoldKeyStart;
            altHoldKeyRampSeconds = DefaultAltHoldKeyRampSeconds;
            posHoldPositionGain = DefaultPosHoldPositionGain;
            posHoldSpeedPid = DefaultPosHoldSpeedPid;
            posHoldMaxSpeed = DefaultPosHoldMaxSpeedMps;
            posHoldMaxTilt = DefaultPosHoldMaxTiltDeg;

            fieldHalfExtent = DefaultFieldHalfExtent;
            flightCeiling = DefaultFlightCeiling;
            fenceWarningDistance = DefaultFenceWarningDistance;
            fenceResetDistance = DefaultFenceResetDistance;
            fenceSpeedGain = DefaultFenceSpeedGain;
            fenceBraking = DefaultFenceBraking;

            windSpeed = DefaultWindSpeedMps;
            windFromDegrees = DefaultWindFromDegrees;
            windGustSpeed = DefaultWindGustSpeedMps;
            windGustPeriod = DefaultWindGustPeriodS;
            windDirectionWobble = DefaultWindDirectionWobbleDeg;
            windVerticalTurbulence = DefaultWindVerticalTurbulenceMps;

            ClampValues();
        }

        /// <summary>
        /// Clamps all fields to physically valid ranges.
        /// </summary>
        internal void ClampValues()
        {
            totalMass = ClampMin(totalMass, MinMassKg);
            armLength = ClampMin(armLength, MinArmLengthM);
            motorMaxThrust = ClampMin(motorMaxThrust, MinMotorMaxThrustN);
            motorTimeConstant = ClampMin(motorTimeConstant, MinMotorTimeConstantS);
            linearDrag = ClampMin(linearDrag, 0f);
            angularDrag = ClampMin(angularDrag, 0f);
            yawTorqueCoefficient = ClampMin(yawTorqueCoefficient, 0f);

            attitudeRollPid.ClampNonNegative();
            attitudePitchPid.ClampNonNegative();
            attitudeYawPid.ClampNonNegative();
            rateRollPid.ClampNonNegative();
            ratePitchPid.ClampNonNegative();
            rateYawPid.ClampNonNegative();

            gainsTunedForMass = ClampMin(gainsTunedForMass, MinMassKg);
            gainsTunedForArmLength = ClampMin(gainsTunedForArmLength, MinArmLengthM);
            gainsTunedForMotorThrust = ClampMin(gainsTunedForMotorThrust, MinMotorMaxThrustN);

            maxRollRate = ClampMin(maxRollRate, 0f);
            maxPitchRate = ClampMin(maxPitchRate, 0f);
            maxYawRate = ClampMin(maxYawRate, 0f);
            maxTiltAngle = float.IsNaN(maxTiltAngle)
                ? 0f
                : Mathf.Clamp(maxTiltAngle, 0f, MaxAllowedTiltAngleDeg);

            crashImpactSpeed = ClampMin(crashImpactSpeed, 0.1f);
            crashTipAngle = float.IsNaN(crashTipAngle) ? DefaultCrashTipAngleDeg : Mathf.Clamp(crashTipAngle, 10f, 180f);
            crashTipSeconds = ClampMin(crashTipSeconds, 0f);
            airborneHeight = ClampMin(airborneHeight, 0f);
            landedMaxSpeed = ClampMin(landedMaxSpeed, 0f);
            landedSettleSeconds = ClampMin(landedSettleSeconds, 0f);

            altHoldMaxClimbRate = ClampMin(altHoldMaxClimbRate, 0.1f);
            altHoldMaxDescentRate = ClampMin(altHoldMaxDescentRate, 0.1f);
            altHoldAltitudeGain = ClampMin(altHoldAltitudeGain, 0f);
            altHoldClimbPid.ClampNonNegative();
            altHoldMaxAccel = ClampMin(altHoldMaxAccel, 0.1f);
            altHoldStickDeadband = float.IsFinite(altHoldStickDeadband) ? Mathf.Clamp(altHoldStickDeadband, 0f, 0.9f) : DefaultAltHoldStickDeadband;
            altHoldKeyStart = float.IsFinite(altHoldKeyStart) ? Mathf.Clamp(altHoldKeyStart, 0.05f, 1f) : DefaultAltHoldKeyStart;
            altHoldKeyRampSeconds = ClampMin(altHoldKeyRampSeconds, 0f);
            posHoldPositionGain = ClampMin(posHoldPositionGain, 0f);
            posHoldSpeedPid.ClampNonNegative();
            posHoldMaxSpeed = ClampMin(posHoldMaxSpeed, 0.1f);
            posHoldMaxTilt = float.IsFinite(posHoldMaxTilt) ? Mathf.Clamp(posHoldMaxTilt, 1f, MaxAllowedTiltAngleDeg) : DefaultPosHoldMaxTiltDeg;

            fieldHalfExtent = ClampMin(fieldHalfExtent, 0.1f);
            flightCeiling = ClampMin(flightCeiling, 0.1f);
            fenceWarningDistance = ClampMin(fenceWarningDistance, 0.1f);
            fenceResetDistance = ClampMin(fenceResetDistance, 0.1f);
            fenceSpeedGain = ClampMin(fenceSpeedGain, 0.1f);
            fenceBraking = ClampMin(fenceBraking, 0.1f);

            windSpeed = ClampMin(windSpeed, 0f);
            windFromDegrees = float.IsFinite(windFromDegrees) ? Mathf.Repeat(windFromDegrees, 360f) : DefaultWindFromDegrees;
            windGustSpeed = ClampMin(windGustSpeed, 0f);
            windGustPeriod = ClampMin(windGustPeriod, 0.5f);
            windDirectionWobble = float.IsFinite(windDirectionWobble) ? Mathf.Clamp(windDirectionWobble, 0f, 180f) : 0f;
            windVerticalTurbulence = ClampMin(windVerticalTurbulence, 0f);
        }

        private void Reset()
        {
            ApplyDefaults();
        }

        private void OnValidate()
        {
            ClampValues();
        }

        private static float ClampMin(float value, float min)
        {
            return !float.IsFinite(value) || value < min ? min : value;
        }
    }
}
