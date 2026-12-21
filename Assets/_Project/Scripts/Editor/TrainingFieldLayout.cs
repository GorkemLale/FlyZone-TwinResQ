using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Shared greybox geometry layout for <see cref="TrainingFieldSceneBuilder"/> and
    /// <see cref="GameplaySceneBuilder"/> so spawn, gates and the default MockDrone
    /// waypoint loop always match.
    /// </summary>
    internal static class TrainingFieldLayout
    {
        internal readonly struct GatePose
        {
            public readonly string Name;
            public readonly Vector3 BasePosition;
            public readonly float YawDegrees;

            public GatePose(string name, Vector3 basePosition, float yawDegrees)
            {
                Name = name;
                BasePosition = basePosition;
                YawDegrees = yawDegrees;
            }
        }

        public const float GroundWidth = 120f;
        public const float GroundLength = 120f;
        public const float GroundThickness = 1f;

        public const float LandingPadSize = 2.0f;
        public const float LandingPadHeight = 0.04f;

        public const float GateOpeningWidth = 2.0f;
        public const float GateOpeningHeight = 3.0f;
        public const float GateBeamThickness = 0.2f;

        /// <summary>Frame-centre height at spawn: the skids rest just above the pad.</summary>
        public const float DroneSpawnHeight = LandingPadHeight + DroneModelSpec.SkidBottomBelowCenterM + 0.005f;
        public const float DefaultMockDroneSpeedMps = 4.0f;

        public const float LoopSpan = 24f;
        public const float LoopHalfSpan = LoopSpan * 0.5f;
        public const float CruiseAltitude = GateOpeningHeight * 0.5f;

        public static readonly Vector3 GroundSize = new Vector3(GroundWidth, GroundThickness, GroundLength);
        public static readonly Vector3 GroundCenterPosition = new Vector3(0f, -GroundThickness * 0.5f, 0f);

        public static readonly Vector3 LandingPadPosition = Vector3.zero;
        public static readonly Vector3 LandingPadCenterPosition = new Vector3(0f, LandingPadHeight * 0.5f, 0f);
        public static readonly Vector3 LandingPadScale = new Vector3(LandingPadSize, LandingPadHeight, LandingPadSize);

        public static readonly Vector3 DroneSpawnPosition = new Vector3(0f, DroneSpawnHeight, 0f);

        public static readonly Vector3 InitialCameraPosition = new Vector3(0f, 3.5f, -6f);

        /// <summary>Foot of the windsock mast: ahead and to the left of the pad, clear of the HUD, so the chase camera sees it at take-off.</summary>
        public static readonly Vector3 WindsockPosition = new Vector3(-4.5f, 0f, 6.0f);

        // Four gates placed at the midpoints of a clockwise 24 m square loop starting at the origin.
        public static readonly GatePose[] Gates =
        {
            new GatePose("Gate_01", new Vector3(0f, 0f, LoopHalfSpan), 0f),
            new GatePose("Gate_02", new Vector3(LoopHalfSpan, 0f, LoopSpan), 90f),
            new GatePose("Gate_03", new Vector3(LoopSpan, 0f, LoopHalfSpan), 180f),
            new GatePose("Gate_04", new Vector3(LoopHalfSpan, 0f, 0f), 270f),
        };

        public static Vector3 GetGateOpeningCenter(GatePose gate)
        {
            return gate.BasePosition + Vector3.up * (GateOpeningHeight * 0.5f);
        }

        /// <summary>Seconds the scripted MockDrone waits at each waypoint of <see cref="BuildDefaultWaypointLoop"/>:
        /// a moment on the pad, then a hover above it for the mission's hover objective.</summary>
        public static float[] BuildDefaultWaypointPauses() => new[] { 1f, 4f };

        /// <summary>
        /// Builds a closed-loop waypoint path that takes off from the landing pad,
        /// flies straight through the centre of all four gates, and lands back on the pad.
        /// </summary>
        public static Vector3[] BuildDefaultWaypointLoop()
        {
            return new[]
            {
                DroneSpawnPosition,
                new Vector3(0f, CruiseAltitude, 0f),
                GetGateOpeningCenter(Gates[0]),
                new Vector3(0f, CruiseAltitude, LoopSpan),
                GetGateOpeningCenter(Gates[1]),
                new Vector3(LoopSpan, CruiseAltitude, LoopSpan),
                GetGateOpeningCenter(Gates[2]),
                new Vector3(LoopSpan, CruiseAltitude, 0f),
                GetGateOpeningCenter(Gates[3]),
                new Vector3(0f, CruiseAltitude, 0f),
                new Vector3(0f, LandingPadHeight, 0f),
            };
        }
    }
}
