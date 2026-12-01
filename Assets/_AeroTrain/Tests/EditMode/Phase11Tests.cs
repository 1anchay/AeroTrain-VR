using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace AeroTrain.Tests
{
    public sealed class Phase11Tests
    {
        [Test]
        public void FrozenReviewRejectsEditsAndUntrustedApprovalEvenWithMatchingChecksum()
        {
            string root = Path.Combine(Path.GetTempPath(), "AeroTrain-protocol-" + Guid.NewGuid().ToString("N"));
            try
            {
                var draft = ProtocolRegistry.Template();
                ProtocolRegistry.SaveDraft(root, draft);
                var frozen = ProtocolRegistry.Submit(root, draft.Key);
                Assert.That(frozen.Status, Is.EqualTo(ProtocolRegistry.Review));
                draft.primary = "changed";
                Assert.Throws<InvalidOperationException>(() => ProtocolRegistry.SaveDraft(root, draft));
                var manifest = frozen.Manifest;
                manifest.primary = "another change";
                Assert.That(frozen.Manifest.primary, Is.Not.EqualTo(manifest.primary));
                var next = ProtocolRegistry.Template("1.1");
                ProtocolRegistry.SaveDraft(root, next);
                Assert.That(ProtocolRegistry.Read(root, next.Key).Status, Is.EqualTo(ProtocolRegistry.Draft));

                string path = Path.Combine(root, draft.Key);
                File.AppendAllText(path + ".review.json", "\n");
                Assert.Throws<InvalidDataException>(() => ProtocolRegistry.Read(root, draft.Key));
                File.WriteAllText(path + ".submitted", ValidationDataset.Hash(File.ReadAllBytes(path + ".review.json")), new UTF8Encoding(false));
                File.WriteAllText(path + ".status", ProtocolRegistry.Active);
                Assert.That(ProtocolRegistry.Read(root, draft.Key).Status, Is.EqualTo(ProtocolRegistry.Review));
                Assert.That(ProtocolRegistry.Readiness(frozen, "desktop"), Is.Not.Empty);
                Assert.Throws<InvalidOperationException>(() => ProtocolRegistry.Transition(root, draft.Key, ProtocolRegistry.Active));
                Assert.That(ProtocolRegistry.Transition(root, draft.Key, ProtocolRegistry.Archived).Status,
                    Is.EqualTo(ProtocolRegistry.Archived));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Test]
        public void EvidenceSeparatesGoalsAttemptsAndLessonDaysAndPrioritizesSafety()
        {
            long day = new DateTime(2026, 1, 1).Ticks;
            var reports = new[]
            {
                new SessionExport.Report { experimentId = "a", scenarioId = "same", saved_utc_ticks = day },
                new SessionExport.Report { experimentId = "b", scenarioId = "same", saved_utc_ticks = day + 10 }
            };
            AdaptiveLearning.Evidence Observation(OperatorSkill skill, string attempt, double value) =>
                new(skill, "same", attempt, day, value, "fixture");

            var energy = new AdaptiveLearning.Skill(OperatorSkill.Energy, new[]
            {
                Observation(OperatorSkill.Energy, "a", 1),
                Observation(OperatorSkill.Energy, "a", AdaptiveLearning.CorrectedCredit),
                Observation(OperatorSkill.Energy, "b", 1)
            });
            var result = EvidenceReliability.Evaluate(energy, reports);
            Assert.That((result.goals, result.attempts, result.lessons, result.corrections), Is.EqualTo((3, 2, 1, 1)));
            Assert.That(result.state, Is.EqualTo("Ограниченные наблюдения"));
            Assert.That(result.adaptiveScore, Is.EqualTo(energy.Score));
            Assert.That(result.Stability, Is.InRange(0d, 1d));
            var safety = new AdaptiveLearning.Skill(OperatorSkill.Safety, new[] { Observation(OperatorSkill.Safety, "b", 0) });
            var critical = EvidenceReliability.Evaluate(safety, reports);
            Assert.That(critical.state, Is.EqualTo("Требуется дополнительная проверка"));
            Assert.That(critical.Stability, Is.EqualTo(1d));
        }

        [Test]
        public void SourceSessionsCannotOverlapEvenWhenRowsAndFilesDiffer()
        {
            var calibration = Import("calibration", "calibration", "a", "shared");
            var verification = Import("validation", "verification", "b", "SHARED");
            Assert.Throws<DatasetException>(() => ValidationDataset.CheckSplit(calibration, verification));
            Assert.DoesNotThrow(() => ValidationDataset.CheckSplit(calibration, Import("validation", "verification", "c", "other")));
            Assert.Throws<DatasetException>(() => Import("qa", "verification", "c", "shared", "SHARED"));

            static ValidationDataset Import(string dataClass, string purpose, string rowId, params string[] sources)
            {
                byte[] rows = Encoding.UTF8.GetBytes(ValidationDataset.CsvHeader + "\n" + rowId + ",0,3,1,20\n");
                var manifest = new DatasetManifest
                {
                    id = rowId, format_version = "measurements-2", source = "test-fixture", provenance = "unit test",
                    conditions = "unit test", units = ValidationDataset.Units, frequency_hz = 1,
                    permission = "fixture", missing_policy = "reject", purpose = purpose, data_class = dataClass,
                    sha256 = ValidationDataset.Hash(rows), equipment = "fixture", uncertainty = "fixture", source_sessions = sources
                };
                return ValidationDataset.Import(UnityEngine.JsonUtility.ToJson(manifest), rows, ".csv");
            }
        }

        [TestCase("A")]
        [TestCase("B")]
        public void SyntheticPilotStoresInterventionAndNeverEntersCampaign(string condition)
        {
            string root = Path.Combine(Path.GetTempPath(), "AeroTrain-pilot-" + Guid.NewGuid().ToString("N"));
            try
            {
                string id = Enumerable.Range(1, 64).Select(i => i.ToString("x32"))
                    .First(candidate => ResearchExperiment.Assign(candidate, ResearchExperiment.Protocol) == condition);
                var state = ResearchExperiment.Create(id);
                ResearchExperiment.Save(root, state);
                for (int i = 0; i < ResearchExperiment.Stages.Length; i++)
                    ResearchExperiment.Advance(root, ResearchExperiment.Load(root));
                state = ResearchExperiment.Load(root);
                Assert.That(state.condition, Is.EqualTo(condition));
                Assert.That(state.outcomes.Select(x => x.stage), Is.EqualTo(ResearchExperiment.Stages));
                Assert.That(state.outcomes[3].assigned_feedback_delivered, Is.True);
                Assert.That(state.outcomes[3].recommendation_opened, Is.EqualTo(condition == "B"));
                Assert.That(state.outcomes[4].recommended_repeat_completed, Is.EqualTo(condition == "B"));
                Assert.That(state.outcomes[5].completed, Is.True);
                Assert.That(state.statistics_eligible, Is.False);
                Assert.That(ScenarioHistory.Load(root), Is.Empty);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Test]
        public void RetrospectiveCalculationUsesTimeOfIssueAndExcludesCensoring()
        {
            var observed = new ForecastObservation { id = "1", source_session = "a", issued_at = 10, event_at = 70,
                remaining_wh = 1, watts = 60, terminal_event = "depletion", event_observed = true };
            var censored = observed;
            censored.id = "2";
            censored.event_observed = false;
            censored.censor_reason = "early-stop";
            var result = ForecastValidation.Evaluate(new[] { observed, censored }, "test", "synthetic", "digest");
            Assert.That(result.matched, Is.EqualTo(1));
            Assert.That(result.excluded_fraction, Is.EqualTo(.5));
            Assert.That(result.rmse, Is.EqualTo(0).Within(1e-9));
            Assert.That(ForecastValidation.Evaluate(new[] { observed, observed }, "test", "synthetic", "").status,
                Is.EqualTo(ResearchValidation.Incompatible));
        }
    }
}
