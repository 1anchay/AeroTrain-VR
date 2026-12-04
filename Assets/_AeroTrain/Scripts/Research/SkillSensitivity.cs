using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroTrain
{
    [Serializable]
    public struct SensitivityPolicy
    {
        public double corrected;
        public int observations, attempts, lower, upper;
        public bool equalAttempts;
        public static SensitivityPolicy Baseline => new()
        {
            corrected = AdaptiveLearning.CorrectedCredit, observations = AdaptiveLearning.MinimumObservations,
            attempts = 1, lower = AdaptiveLearning.PracticeThreshold, upper = AdaptiveLearning.DemonstratedThreshold
        };
    }

    [Serializable]
    public sealed class SensitivityResult
    {
        public string id, baseline_category;
        public int observations, independent_attempts, configurations, changed;
        public double baseline_score, min_score, max_score;
        public bool baseline_available;
    }

    public static class SkillSensitivity
    {
        public const string Version = "sensitivity-1";

        public static string Category(double? score, bool critical, SensitivityPolicy policy)
        {
            if (critical) return "RECHECK";
            if (!score.HasValue) return "INSUFFICIENT DATA";
            return score < policy.lower ? "PRACTICE" : score < policy.upper ? "DEVELOPING" : "DEMONSTRATED";
        }

        public static double? Evaluate(IReadOnlyList<AdaptiveLearning.Evidence> evidence, SensitivityPolicy policy)
        {
            if (!double.IsFinite(policy.corrected) || policy.corrected < 0 || policy.corrected > 1 ||
                policy.observations < 1 || policy.attempts < 1 || policy.lower < 0 || policy.upper > 100 || policy.lower > policy.upper)
                throw new ArgumentOutOfRangeException(nameof(policy));
            var groups = evidence.GroupBy(e => e.ReportId, StringComparer.Ordinal).ToArray();
            if (evidence.Count < policy.observations || groups.Length < policy.attempts) return null;
            double Value(AdaptiveLearning.Evidence item) => item.Value == AdaptiveLearning.CorrectedCredit ? policy.corrected : item.Value;
            return 100 * (policy.equalAttempts ? groups.Average(g => g.Average(Value)) : evidence.Average(Value));
        }

        public static SensitivityResult Scan(string id, IReadOnlyList<AdaptiveLearning.Evidence> evidence, bool critical, int? independentLessons = null)
        {
            var baseline = SensitivityPolicy.Baseline;
            var baselineScore = Evaluate(evidence, baseline);
            var baselineCategory = Category(baselineScore, critical, baseline);
            var summary = new SensitivityResult
            {
                id = id, baseline_category = baselineCategory, baseline_available = baselineScore.HasValue,
                baseline_score = baselineScore ?? 0, observations = evidence.Count,
                independent_attempts = evidence.Select(e => e.ReportId).Distinct(StringComparer.Ordinal).Count()
            };
            var scores = new List<double>();
            foreach (double corrected in new[] { .4, .55, .70, .8, .9 })
            foreach (int observations in new[] { 2, 4, 6, 8, 10 })
            foreach (int attempts in new[] { 1, 2, 3 })
            foreach (int lower in new[] { 55, 65, 75 })
            foreach (int upper in new[] { 75, 85, 95 })
            foreach (bool equal in new[] { false, true })
            {
                var policy = new SensitivityPolicy { corrected = corrected, observations = observations, attempts = attempts,
                    lower = lower, upper = upper, equalAttempts = equal };
                double? value = independentLessons.HasValue && independentLessons < attempts ? null : Evaluate(evidence, policy);
                summary.configurations++;
                if (Category(value, critical, policy) != baselineCategory) summary.changed++;
                if (value.HasValue) scores.Add(value.Value);
            }
            if (scores.Count > 0) { summary.min_score = scores.Min(); summary.max_score = scores.Max(); }
            return summary;
        }

        public static SensitivityResult[] Demonstration()
        {
            AdaptiveLearning.Evidence E(string id, double value) => new(OperatorSkill.Energy, "synthetic", id, 0, value, "synthetic");
            return new[]
            {
                Scan("Связанные цели", new[] { E("a", 1), E("a", 1), E("a", 1), E("b", 0) }, false),
                Scan("Исправление", new[] { E("a", .70), E("b", 1), E("c", .70), E("d", 1) }, false),
                Scan("Одно занятие", new[] { E("a", 1), E("a", 1), E("a", 1) }, false),
                Scan("Критическое нарушение", new[] { E("a", 0), E("b", 1) }, true)
            };
        }
    }
}
