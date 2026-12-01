using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace AeroTrain
{
    public static class ScenarioHistory
    {
        public static IReadOnlyList<SessionExport.Report> Load(string root)
        {
            var items = new List<SessionExport.Report>();
            foreach (var category in new[] { "Training", "Research" })
            {
                string folder = Path.Combine(root, category);
                if (!Directory.Exists(folder)) continue;
                foreach (var directory in Directory.EnumerateDirectories(folder).Where(d => !Path.GetFileName(d).StartsWith(".", StringComparison.Ordinal) &&
                    !d.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)))
                {
                    string file = Path.Combine(directory, "report.json");
                    if (!File.Exists(file)) continue;
                    try
                    {
                        var report = JsonUtility.FromJson<SessionExport.Report>(File.ReadAllText(file));
                        if (report != null && !string.IsNullOrEmpty(report.scenarioId) && report.schema_version is >= 2 and <= 5 && report.session_type == "training" && report.phase == SessionPhase.Analysis.ToString())
                        {
                            if (report.saved_utc_ticks == 0) report.saved_utc_ticks = File.GetLastWriteTimeUtc(file).Ticks;
                            items.Add(report);
                        }
                    }
                    catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { }
                }
            }
            return AdaptiveLearning.Unique(items);
        }

        public static bool IsAvailable(ScenarioDefinition definition, IReadOnlyList<SessionExport.Report> history) =>
            string.IsNullOrEmpty(definition.prerequisite) ||
            history.Any(r => r.scenarioId == definition.prerequisite && r.assessment_result?.completed == true);
    }

    [Serializable]
    public struct IndependentMeasurement
    {
        public double seconds, voltageV, currentA, temperatureC;
    }

    public interface IIndependentMeasurements
    {
        string Provenance { get; }
        IEnumerable<IndependentMeasurement> Read();
    }
}
