using System;
using FlyZone.Core;
using UnityEngine;

namespace FlyZone.Missions
{
    public enum MissionState
    {
        /// <summary>On the ground before lift-off; the clock has not started.</summary>
        Waiting,
        Running,
        Completed,
        Failed,
    }

    public enum MissionFailReason
    {
        Crashed,
        TimedOut,
    }

    public readonly struct MissionResult
    {
        public readonly float ElapsedSeconds;
        public readonly float LandingDistance;
        public readonly ScoreBreakdown Score;

        public MissionResult(float elapsedSeconds, float landingDistance, ScoreBreakdown score)
        {
            ElapsedSeconds = elapsedSeconds;
            LandingDistance = landingDistance;
            Score = score;
        }
    }

    /// <summary>
    /// Plain C# mission logic. It reads an <see cref="IDroneTelemetry"/> each <see cref="Tick"/>, is told about
    /// gate passes, and completes the objectives strictly in order. It never references the flight model.
    /// </summary>
    public sealed class MissionRunner : IDisposable
    {
        readonly MissionDefinition definition;
        readonly IDroneTelemetry drone;

        float hoverHeld;
        float landedFor;
        bool landedEvent;
        int gatesPassed;
        int foundForObjective;

        public MissionState State { get; private set; }
        public int CurrentIndex { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public float HoverHeldSeconds => hoverHeld;
        /// <summary>People found so far in this attempt.</summary>
        public int PeopleFound { get; private set; }
        /// <summary>How often the drone flew too close to a person in this attempt.</summary>
        public int CloseCalls { get; private set; }
        public MissionResult? Result { get; private set; }
        public MissionFailReason? FailReason { get; private set; }
        /// <summary>Set when the drone settled on the ground outside the landing zone during the landing objective.</summary>
        public bool LandedOutsideZone { get; private set; }

        public MissionDefinition Definition => definition;
        public int ObjectiveCount => definition.Objectives.Length;
        public bool Finished => State == MissionState.Completed || State == MissionState.Failed;
        /// <summary>The mission is won and the drone is down: it stays there until the next attempt. In the air its motors must
        /// not stop, so a mission that does not end with a landing waits for one.</summary>
        public bool KeepsDroneDown => State == MissionState.Completed && (drone.OnGround || drone.AltitudeAgl <= definition.LandedHeight);
        public ObjectiveDefinition? Current =>
            CurrentIndex < definition.Objectives.Length ? definition.Objectives[CurrentIndex] : (ObjectiveDefinition?)null;
        public float RemainingSeconds => Mathf.Max(0f, definition.TimeLimitSeconds - ElapsedSeconds);

        public event Action<int> ObjectiveCompleted;
        public event Action<MissionResult> MissionCompleted;
        public event Action<MissionFailReason> MissionFailed;

        public MissionRunner(MissionDefinition definition, IDroneTelemetry drone)
        {
            this.definition = definition ? definition : throw new ArgumentNullException(nameof(definition));
            this.drone = drone ?? throw new ArgumentNullException(nameof(drone));
            drone.Crashed += OnCrashed;
            drone.Landed += OnLanded;
            Restart();
        }

        public void Dispose()
        {
            drone.Crashed -= OnCrashed;
            drone.Landed -= OnLanded;
        }

        /// <summary>Back to the start: waiting for lift-off, every objective open again.</summary>
        public void Restart()
        {
            State = MissionState.Waiting;
            CurrentIndex = 0;
            ElapsedSeconds = 0f;
            hoverHeld = 0f;
            landedFor = 0f;
            landedEvent = false;
            gatesPassed = 0;
            foundForObjective = 0;
            PeopleFound = 0;
            CloseCalls = 0;
            Result = null;
            FailReason = null;
            LandedOutsideZone = false;
            WrongGate = null;
        }

        public void Tick(float deltaTime)
        {
            if (Finished) return;
            float dt = Mathf.Max(0f, deltaTime);

            if (State == MissionState.Waiting)
            {
                if (drone.AltitudeAgl < definition.LiftoffHeight) return;
                State = MissionState.Running;
            }

            ElapsedSeconds += dt;
            if ((wrongGateLeft -= dt) <= 0f) WrongGate = null;
            if (ElapsedSeconds >= definition.TimeLimitSeconds)
            {
                Fail(MissionFailReason.TimedOut);
                return;
            }

            // A gate or a quick takeoff can finish more than one objective in the same step.
            while (!Finished && Current is ObjectiveDefinition objective && Evaluate(objective, dt))
                Advance();
        }

        /// <summary>The gate that was just flown through without counting: another one's turn, or the wrong way. Null after a few seconds.</summary>
        public int? WrongGate { get; private set; }
        const float WrongGateSeconds = 4f;
        float wrongGateLeft;

        /// <summary>Report a gate pass. It counts only for the current objective's gate and only forwards.</summary>
        public bool GatePassed(int gateIndex, GateDirection direction)
        {
            if (State != MissionState.Running || direction == GateDirection.None) return false;
            if (!(Current is ObjectiveDefinition objective) || objective.Kind != ObjectiveKind.PassGate) return false;
            if (objective.GateIndex != gateIndex || direction != GateDirection.Forward)
            {
                (WrongGate, wrongGateLeft) = (gateIndex, WrongGateSeconds);
                return false;
            }

            gatesPassed++;
            Advance();
            return true;
        }

        /// <summary>Report that the camera found one more person. It counts only during the search.</summary>
        public bool PersonFound()
        {
            if (State != MissionState.Running || !(Current is ObjectiveDefinition objective) || objective.Kind != ObjectiveKind.FindPeople)
                return false;
            PeopleFound++;
            if (++foundForObjective >= objective.Count) Advance();
            return true;
        }

        /// <summary>Report that the drone flew too close to a person.</summary>
        public void CameTooClose()
        {
            if (State == MissionState.Running) CloseCalls++;
        }

        bool Evaluate(ObjectiveDefinition objective, float dt)
        {
            switch (objective.Kind)
            {
                case ObjectiveKind.Takeoff:
                    return drone.AltitudeAgl >= objective.Altitude;

                case ObjectiveKind.Hover:
                    if (drone.AltitudeAgl >= objective.Altitude && drone.Velocity.magnitude <= definition.HoverMaxSpeed)
                        hoverHeld += dt;
                    else
                        hoverHeld = 0f;
                    return hoverHeld >= objective.Seconds;

                case ObjectiveKind.Land:
                    return EvaluateLanding(dt);

                default:
                    return false; // gates complete through GatePassed, the search through PersonFound
            }
        }

        bool EvaluateLanding(float dt)
        {
            landedFor = StandsStill() ? landedFor + dt : 0f;
            if (!landedEvent && landedFor < definition.LandedSettleSeconds)
            {
                LandedOutsideZone = false;
                return false;
            }

            landedEvent = false;
            // The pad is a square: a landing on its corner is a landing on the pad.
            Vector3 offset = drone.Position - definition.LandingZoneCenter;
            bool inside = Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.z)) <= definition.LandingZoneRadius;
            LandedOutsideZone = !inside;
            return inside;
        }

        // Low and slow alone is a low hover: the drone has to touch the ground and stand on its legs.
        bool StandsStill() =>
            drone.OnGround &&
            drone.AltitudeAgl <= definition.LandedHeight &&
            drone.Velocity.magnitude <= definition.LandedMaxSpeed &&
            Vector3.Angle(drone.Attitude * Vector3.up, Vector3.up) <= definition.LandedMaxTilt;

        float HorizontalDistance()
        {
            Vector3 offset = drone.Position - definition.LandingZoneCenter;
            offset.y = 0f;
            return offset.magnitude;
        }

        void Advance()
        {
            int done = CurrentIndex++;
            WrongGate = null;
            hoverHeld = 0f;
            landedFor = 0f;
            foundForObjective = 0;
            ObjectiveCompleted?.Invoke(done);
            if (CurrentIndex < definition.Objectives.Length) return;

            float distance = HorizontalDistance();
            bool hasLanding = Array.Exists(definition.Objectives, o => o.Kind == ObjectiveKind.Land);
            var inputs = new ScoreInputs(ElapsedSeconds, definition.ParTimeSeconds, definition.TimeLimitSeconds,
                gatesPassed, definition.GateCount, hasLanding ? distance : (float?)null, definition.LandingZoneRadius, CloseCalls);
            ScoreBreakdown score = ScoreCalculator.Calculate(inputs, definition.Weights);
            State = MissionState.Completed;
            Result = new MissionResult(ElapsedSeconds, distance, score);
            MissionCompleted?.Invoke(Result.Value);
        }

        void Fail(MissionFailReason reason)
        {
            State = MissionState.Failed;
            FailReason = reason;
            MissionFailed?.Invoke(reason);
        }

        void OnCrashed()
        {
            if (!Finished) Fail(MissionFailReason.Crashed);
        }

        // The drone's own touchdown event counts as settled; the zone check still applies.
        void OnLanded()
        {
            if (State != MissionState.Running) return;
            if (Current is ObjectiveDefinition objective && objective.Kind == ObjectiveKind.Land)
            {
                landedEvent = true;
                if (EvaluateLanding(0f)) Advance();
            }
        }
    }
}
