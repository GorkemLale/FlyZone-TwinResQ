using UnityEngine;

namespace FlyZone.Missions
{
    public readonly struct ScoreInputs
    {
        public readonly float ElapsedSeconds;
        public readonly float ParTimeSeconds;
        public readonly float TimeLimitSeconds;
        public readonly int GatesPassed;
        public readonly int GatesTotal;
        /// <summary>Horizontal distance from the landing-zone centre in metres, or null if the drone did not land in it.</summary>
        public readonly float? LandingDistance;
        public readonly float LandingRadius;
        /// <summary>How often the drone flew too close to a person.</summary>
        public readonly int CloseCalls;

        public ScoreInputs(float elapsedSeconds, float parTimeSeconds, float timeLimitSeconds,
            int gatesPassed, int gatesTotal, float? landingDistance, float landingRadius, int closeCalls = 0)
        {
            CloseCalls = closeCalls;
            ElapsedSeconds = elapsedSeconds;
            ParTimeSeconds = parTimeSeconds;
            TimeLimitSeconds = timeLimitSeconds;
            GatesPassed = gatesPassed;
            GatesTotal = gatesTotal;
            LandingDistance = landingDistance;
            LandingRadius = landingRadius;
        }
    }

    /// <summary>Each part of the score, from 0 (worst) to 1 (best), and the weighted total from 0 to 100.</summary>
    public readonly struct ScoreBreakdown
    {
        public readonly float Time;
        public readonly float Gates;
        public readonly float Landing;
        public readonly float Safety;
        public readonly int Total;

        public ScoreBreakdown(float time, float gates, float landing, int total, float safety = 1f)
        {
            Safety = safety;
            Time = time;
            Gates = gates;
            Landing = landing;
            Total = total;
        }
    }

    /// <summary>Pure, deterministic mission score: the same inputs always give the same score, in [0, 100].</summary>
    public static class ScoreCalculator
    {
        /// <summary>What each time too close to a person costs of the safety part.</summary>
        public const float CloseCallCost = .25f;

        public static ScoreBreakdown Calculate(ScoreInputs inputs, ScoreWeights weights)
        {
            float time = TimePart(inputs.ElapsedSeconds, inputs.ParTimeSeconds, inputs.TimeLimitSeconds);
            float gates = inputs.GatesTotal <= 0 ? 1f : Mathf.Clamp01((float)inputs.GatesPassed / inputs.GatesTotal);
            float landing = LandingPart(inputs.LandingDistance, inputs.LandingRadius);

            float safety = Mathf.Clamp01(1f - CloseCallCost * Mathf.Max(0, inputs.CloseCalls));

            float wTime = Weight(weights.Time), wGates = Weight(weights.Gates), wLanding = Weight(weights.Landing), wSafety = Weight(weights.Safety);
            float sum = wTime + wGates + wLanding + wSafety;
            int total = sum <= 0f ? 0 : Mathf.Clamp(Mathf.RoundToInt(100f * (wTime * time + wGates * gates + wLanding * landing + wSafety * safety) / sum), 0, 100);
            return new ScoreBreakdown(time, gates, landing, total, safety);
        }

        // Full marks up to par, falling linearly to zero at the time limit.
        static float TimePart(float elapsed, float par, float limit)
        {
            if (float.IsNaN(elapsed)) return 0f;
            if (elapsed <= par) return 1f;
            if (limit <= par) return 0f;
            return Mathf.Clamp01((limit - elapsed) / (limit - par));
        }

        // Full marks in the centre, falling linearly to zero at the zone's edge.
        static float LandingPart(float? distance, float radius)
        {
            if (!distance.HasValue || float.IsNaN(distance.Value) || radius <= 0f) return 0f;
            return Mathf.Clamp01(1f - distance.Value / radius);
        }

        static float Weight(float w) => float.IsNaN(w) || w < 0f ? 0f : w;
    }
}
