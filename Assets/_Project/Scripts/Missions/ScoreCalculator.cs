using System.Linq;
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

        /// <summary>
        /// The points of each part (time, gates, landing, safety) and the most it can give, in whole points that add up to
        /// the total and to 100: the learner sees where points were lost. A part without weight has 0 of 0.
        /// </summary>
        public static (int points, int most)[] Points(ScoreBreakdown score, ScoreWeights weights)
        {
            var share = new[] { Weight(weights.Time), Weight(weights.Gates), Weight(weights.Landing), Weight(weights.Safety) };
            var part = new[] { score.Time, score.Gates, score.Landing, score.Safety };
            float sum = share.Sum();
            if (sum <= 0f) return new (int, int)[share.Length];
            var most = Whole(share.Select(s => 100f * s / sum).ToArray(), 100, null);
            var points = Whole(share.Select((s, i) => 100f * s * part[i] / sum).ToArray(), score.Total, most);
            return points.Zip(most, (p, m) => (p, m)).ToArray();
        }

        // Rounds so that the sum is exact: the parts that lose the most by rounding down get the points left over.
        static int[] Whole(float[] exact, int total, int[] most)
        {
            const float slip = 1e-3f; // 29.99999 is 30
            var whole = exact.Select(e => Mathf.FloorToInt(e + slip)).ToArray();
            var order = Enumerable.Range(0, exact.Length).OrderByDescending(i => exact[i] - whole[i]).ToArray();
            int left = total - whole.Sum();
            foreach (int i in order)
                if (left > 0 && (most == null || whole[i] < most[i])) (whole[i], left) = (whole[i] + 1, left - 1);
            return whole;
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
