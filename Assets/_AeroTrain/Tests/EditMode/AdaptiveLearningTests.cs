using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace AeroTrain.Tests
{
    public sealed class AdaptiveLearningTests
    {
        static readonly CampaignProfile Profile = new() { profileId = "operator", runId = "run" };

        [Test]
        public void EmptyAndDuplicateHistoryNeverManufacturesObservations()
        {
            var a = Run("duplicate", 1);
            var view = Analyze(a, a, Run("qa", 2, type: "qa"), Run("research", 3, path: "research"),
                Run("control", 4, path: "control"), Run("vr", 5, mode: "vr"), Run("old", 6, run: "older"));
            Assert.That(view.Reports, Is.Empty);
            Assert.That(view.Skills.All(s => s.Score == null), Is.True);
            Assert.That(view.Recommendations.First().Rule, Is.EqualTo("required-exercise"));
            Assert.That(view.Recommendations.All(r => r.Sources.Length == 0));
        }

        [Test]
        public void RecommendationsAreDeterministicAndSafetyHasPriority()
        {
            var history = new[] { Run("a", 1), Run("b", 2), Run("c", 3, critical: 1) };
            var forward = Analyze(history);
            var reverse = Analyze(history.Reverse().ToArray());
            Assert.That(forward.Recommendations.Select(Key), Is.EqualTo(reverse.Recommendations.Select(Key)));
            Assert.That(forward.Recommendations[0].Rule, Is.EqualTo("critical-safety"));
            Assert.That(forward.Recommendations.Any(r => r.Rule == "repeated-error"));
            Assert.That(forward.Skills.Single(s => s.Id == OperatorSkill.Energy).Score, Is.EqualTo(70).Within(.00001));
            Assert.That(forward.Skills.All(s => !s.Score.HasValue || s.Score.Value is >= 0 and <= 100));
            static string Key(AdaptiveLearning.Recommendation item) => item.Rule + item.Skill + string.Join(",", item.Sources);
        }

        [Test]
        public void AssessmentDistinguishesCorrectionsOrderAndCriticalSafety()
        {
            var objectives = new[] { new ScenarioObjective { trigger = ObjectiveTrigger.ExplainForecast, label = "Прогноз" } };
            var progress = new ScenarioProgress(objectives, new double[] { 1, 1, 1, 1, 1, 1 }, adaptive: true);
            progress.AttemptError(ObjectiveTrigger.ExplainForecast, sequence: true);
            progress.AttemptError(ObjectiveTrigger.ExplainForecast);
            progress.AttemptError(ObjectiveTrigger.ExplainForecast);
            progress.Credit(ObjectiveTrigger.ExplainForecast);
            var result = progress.Evaluate();
            Assert.That(result.sequenceErrors, Is.EqualTo(1));
            Assert.That(result.corrections, Is.EqualTo(1));
            Assert.That(result.instructionalScore, Is.EqualTo(76).Within(.00001));
            Assert.That(result.completed, Is.True);
            progress.Error(true);
            Assert.That(progress.Evaluate().instructionalScore, Is.Zero);
            Assert.That(progress.Evaluate().completed, Is.False);
        }

        [Test]
        public void HistoryReadsLegacyAndIgnoresMalformedStagingAndDuplicateReports()
        {
            string folder = Path.Combine(Path.GetTempPath(), "AeroTrain-adaptive-" + Guid.NewGuid().ToString("N"));
            try
            {
                Write("valid", "{\"experimentId\":\"old\",\"scenarioId\":\"intro\",\"schema_version\":2,\"phase\":\"Analysis\",\"session_type\":\"training\"}");
                Write("interrupted.tmp", File.ReadAllText(Path.Combine(folder, "Training", "valid", "report.json")));
                Write("bad", "{broken");
                var reports = ScenarioHistory.Load(folder);
                Assert.That(reports.Single().schema_version, Is.EqualTo(2));
                Write("duplicate", File.ReadAllText(Path.Combine(folder, "Training", "valid", "report.json")));
                Assert.That(ScenarioHistory.Load(folder), Is.Empty);
                Assert.That(File.Exists(Path.Combine(folder, "Training", "bad", "report.json")));
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

            void Write(string id, string json)
            {
                string target = Path.Combine(folder, "Training", id);
                Directory.CreateDirectory(target);
                File.WriteAllText(Path.Combine(target, "report.json"), json);
            }
        }

        static AdaptiveLearning.Snapshot Analyze(params SessionExport.Report[] source) =>
            AdaptiveLearning.Build(source, Profile, "desktop", "campaign", "training-ground-intro");

        static SessionExport.Report Run(string id, int date, string type = "training", string path = "campaign",
            string mode = "desktop", string run = "run", int critical = 0) => new()
        {
            experimentId = id, phase = "Analysis", schema_version = 4, input_mode = mode, session_type = type,
            training_path = path, program_version = TrainingProgram.Version, profile_id = Profile.profileId,
            campaign_run = run, scenarioId = "energy-monitoring", saved_utc_ticks = date,
            assessment_result = new ScenarioResult
            {
                objectivesTotal = 1, criticalSafety = critical,
                objectives = new[] { new ObjectiveOutcome { id = "ExplainForecast", completed = true, initialError = true, corrected = true } }
            }
        };
    }
}
