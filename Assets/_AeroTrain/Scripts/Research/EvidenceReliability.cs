using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroTrain
{
    [Serializable]
    public sealed class EvidencePolicy
    {
        public const string Version = "evidence-1";
        public int minimumGoals = 2, minimumLessons = 3;
        public double minimumStable = .75;
    }

    [Serializable]
    public sealed class EvidenceSummary
    {
        public int goals, attempts, lessons, comparable, scenarios, corrections, missing;
        public bool critical;
        public double? adaptiveScore;
        public string state;
        public string[] sources;
        public SensitivityResult sensitivity;
        public double Stability => 1d - (double)sensitivity.changed / sensitivity.configurations;
    }

    public static class EvidenceReliability
    {
        public static EvidenceSummary Evaluate(AdaptiveLearning.Skill skill, IEnumerable<SessionExport.Report> reports,
            EvidencePolicy policy = null, bool summaryOnly = false)
        {
            policy ??= new EvidencePolicy();
            if (policy.minimumGoals < 1 || policy.minimumLessons < 1 || !double.IsFinite(policy.minimumStable) ||
                policy.minimumStable < 0 || policy.minimumStable > 1) throw new ArgumentOutOfRangeException(nameof(policy));
            var ids = skill.Items.Select(e => e.ReportId).Distinct(StringComparer.Ordinal).ToArray();
            var sources = new HashSet<string>(ids, StringComparer.Ordinal);
            var known = reports.Where(r => sources.Contains(r.experimentId)).GroupBy(r => r.experimentId, StringComparer.Ordinal)
                .Where(g => g.Count() == 1).Select(g => g.First()).OrderByDescending(r => r.saved_utc_ticks).ToArray();
            // Local calendar days are not independent reviews. Use UTC day buckets as a conservative lesson proxy.
            int lessons = known.Where(r => r.saved_utc_ticks > 0 && r.saved_utc_ticks <= DateTime.MaxValue.Ticks)
                .Select(r => r.saved_utc_ticks / TimeSpan.TicksPerDay).Distinct().Count();
            var latest = known.FirstOrDefault();
            int comparable = latest == null ? 0 : known.Count(r => AdaptiveLearning.Comparable(latest, r));
            bool critical = skill.Id == OperatorSkill.Safety && skill.Items.FirstOrDefault()?.Value == 0;
            bool scan = !summaryOnly || (!critical && skill.Items.Length >= policy.minimumGoals && lessons >= policy.minimumLessons);
            var sensitivity = scan ? SkillSensitivity.Scan(skill.Id.ToString(), skill.Items, critical, lessons) : null;
            var summary = new EvidenceSummary
            {
                goals = skill.Items.Length, attempts = ids.Length, lessons = lessons, comparable = comparable,
                scenarios = known.Select(r => r.scenarioId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).Count(),
                corrections = skill.Items.Count(e => e.Value == AdaptiveLearning.CorrectedCredit),
                critical = critical, adaptiveScore = skill.Score, sources = ids, sensitivity = sensitivity,
                missing = ids.Length - known.Count(r => r.saved_utc_ticks > 0 && r.saved_utc_ticks <= DateTime.MaxValue.Ticks)
            };
            summary.state = critical ? "Требуется дополнительная проверка" :
                summary.goals < policy.minimumGoals ? "Недостаточно наблюдений" :
                lessons < policy.minimumLessons ? "Ограниченные наблюдения" :
                summary.Stability < policy.minimumStable || summary.missing > 0 ? "Требуется дополнительная проверка" :
                "Достаточность по экспериментальному правилу";
            return summary;
        }
    }
}
