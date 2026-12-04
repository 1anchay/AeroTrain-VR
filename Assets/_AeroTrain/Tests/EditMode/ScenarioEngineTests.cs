using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AeroTrain.Tests
{
    public sealed class ScenarioEngineTests
    {
        [Test]
        public void CatalogValidatesIdsAndPreliminaryDifficulty()
        {
            var catalog = ScenarioCatalog.Load(null);
            Assert.That(catalog.Scenarios.Count, Is.EqualTo(10));
            Assert.That(ScenarioCatalog.Levels.Length, Is.EqualTo(7));
            var definition = catalog.Scenarios.Single(s => s.scenarioId == "technical-preparation");
            Assert.Throws<ArgumentException>(() => new ScenarioCatalog(new[] { definition, definition }));
            Assert.That(definition.ComplexityIndex, Is.EqualTo(.5 / 6).Within(1e-9));
            var vector = new DifficultyProfile { reaction = .3, concurrentTasks = .9 };
            Assert.That(vector.Index(new DifficultyProfile { reaction = .25, concurrentTasks = .75 }), Is.EqualTo(.75).Within(1e-9));
            Assert.Throws<ArgumentException>(() => vector.Index(new DifficultyProfile { reaction = .9 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DifficultyProfile { disturbances = 1.1 }.Index(DifficultyProfile.EqualWeights));
        }

        [Test]
        public void TrainingAssessmentExportAndReplayRetainEvidenceAndExcludeQa()
        {
            var catalog = ScenarioCatalog.Load(null);
            var definition = catalog.Scenarios.Single(s => s.scenarioId == "technical-preparation");
            var locked = catalog.Scenarios.Single(s => s.scenarioId == "civil-inspection");
            var root = Path.Combine(Path.GetTempPath(), "AeroTrain-" + Guid.NewGuid().ToString("N"));
            try
            {
                Assert.That(ScenarioHistory.IsAvailable(locked, ScenarioHistory.Load(root)), Is.False);
                var session = new TrainingSession(definition);
                session.Prepare();
                session.RequestHint();
                session.SubmitObjective(ObjectiveTrigger.BriefingAnswer, false);
                session.SubmitObjective(ObjectiveTrigger.BriefingAnswer, true);
                session.Inspect();
                session.StartOrResume();
                session.Tick(.1, new FlightInput(0, 0, 0, .5));
                session.SetLoad(LoadProfile.Low);
                session.Tick(3.12);
                session.SubmitObjective(ObjectiveTrigger.CheckTelemetry, true);
                session.Finish();
                session.Analyze();
                Assert.That(session.Result.completed, Is.True);
                Assert.That(session.Result.hints, Is.EqualTo(1));
                Assert.That(session.Result.errors, Is.EqualTo(1));
                Assert.That(session.Result.score, Is.EqualTo(80).Within(1e-9));
                var folder = SessionExport.Save(session, Path.Combine(root, "Training"), "0.4.0");
                Assert.That(File.ReadLines(Path.Combine(folder, "telemetry.csv")).First(), Does.Contain("schema_version,power_w,energy_wh"));

                var qa = new TrainingSession(definition, OperatorMode.Desktop, 80);
                qa.Prepare();
                qa.StartOrResume();
                qa.Tick(1);
                qa.Finish();
                qa.Analyze();
                SessionExport.Save(qa, Path.Combine(root, "QA"), "0.4.0");
                SessionExport.Save(qa, Path.Combine(root, "Research"), "0.4.0");

                var history = ScenarioHistory.Load(root);
                var saved = history.Single();
                Assert.That(ScenarioHistory.IsAvailable(locked, history), Is.True);
                Assert.That(saved.schema_version, Is.EqualTo(4));
                Assert.That(saved.synthetic, Is.True);
                Assert.That(saved.statistics_eligible, Is.False);
                Assert.That(saved.assessment_result.methodology, Is.EqualTo(ScenarioResult.Version));
                Assert.That(saved.assessment_result.criteria[4].achieved, Is.Zero);
                Assert.That(saved.events.Count(e => e.action == "hint_opened"), Is.EqualTo(1));
                Assert.That(saved.difficulty_index, Is.EqualTo(definition.ComplexityIndex).Within(1e-9));
                Assert.That(ScenarioReplay.Verify(saved).matches, Is.True);
                saved.final_flight.x += .1;
                Assert.That(ScenarioReplay.Verify(saved).matches, Is.False);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
