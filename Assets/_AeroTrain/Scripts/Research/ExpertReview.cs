using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AeroTrain
{
    [Serializable]
    public sealed class ExpertAssessment
    {
        public string attempt, source_sha256, expert, instruction = "expert-ordinal-1", rationale, created_utc, previous;
        public int skill, rating, uncertainty;
        public bool cannot_rate, replay_opened, possible_unblinding;
    }

    public sealed class ExpertAttempt
    {
        internal SessionExport.Report Source { get; }
        public string Digest { get; }
        public string Alias => Digest.Substring(0, 12);
        public SessionEvent[] Timeline { get; }
        internal ExpertAttempt(SessionExport.Report source, string digest)
        {
            Source = source; Digest = digest;
            Timeline = source.events.Where(e => double.IsFinite(e.seconds) && e.seconds >= 0 &&
                e.action != null && Regex.IsMatch(e.action, @"\A[a-zA-Z0-9_]{1,100}\z")).ToArray();
        }
    }

    public static class ExpertReview
    {
        public static ExpertAttempt Load(string path)
        {
            byte[] bytes = ResearchArtifacts.ReadBoundedBytes(path);
            string text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
            var report = JsonUtility.FromJson<SessionExport.Report>(text);
            if (report == null || report.schema_version is < 2 or > 5 || report.phase != "Analysis" ||
                report.session_type != "training" || !Guid.TryParseExact(report.experimentId, "N", out _) ||
                report.events == null || report.events.Length == 0)
                throw new InvalidDataException("Нужен завершённый совместимый учебный отчёт.");
            return new ExpertAttempt(report, ValidationDataset.Hash(bytes));
        }

        public static string Export(string root, ExpertAttempt item, ExpertAssessment assessment)
        {
            if (item == null || !Regex.IsMatch(assessment.expert ?? "", @"\A[a-zA-Z0-9_-]{3,32}\z") ||
                string.IsNullOrWhiteSpace(assessment.rationale) || assessment.rationale.Length > 1500 ||
                assessment.skill < 0 || assessment.skill >= Enum.GetValues(typeof(OperatorSkill)).Length ||
                assessment.rating is < 0 or > 3 || assessment.uncertainty is < 0 or > 2)
                throw new ArgumentException("Укажите код эксперта, шкалу и обоснование.");
            string id = Guid.NewGuid().ToString("N");
            assessment.attempt = item.Alias;
            assessment.source_sha256 = item.Digest;
            assessment.created_utc = DateTime.UtcNow.ToString("O");
            ResearchArtifacts.Create(root, id + ".json", JsonUtility.ToJson(assessment, true));
            return id;
        }
    }
}
