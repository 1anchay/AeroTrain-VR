using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AeroTrain.Tests
{
    public sealed class CampaignTests
    {
        [Test]
        public void AllProgramExercisesResolveAndUseTheirAuthoredStages()
        {
            var intro = UnityEditor.AssetDatabase.LoadAssetAtPath<ScenarioDefinition>("Assets/_AeroTrain/Settings/Introduction.asset");
            var catalog = ScenarioCatalog.Load(intro);
            var ids = TrainingProgram.Stages.SelectMany(stage => stage.Required).ToArray();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(11));
            Assert.That(TrainingProgram.Stages.Length, Is.EqualTo(7));
            foreach (string id in ids)
            {
                var exercise = catalog.Scenarios.Single(s => s.scenarioId == id);
                Assert.That(exercise.level, Is.EqualTo(TrainingProgram.StageOf(id)));
                Assert.That(TrainingLocation.Find(exercise.locationId), Is.Not.Null);
                Assert.That(EnvironmentProfile.Find(exercise.environmentId), Is.Not.Null);
            }
        }

        [Test]
        public void RecoveryRestartAndEvidenceKeepAttemptsIndependent()
        {
            var root = Path.Combine(Path.GetTempPath(), "AeroTrain-campaign-" + Guid.NewGuid().ToString("N"));
            try
            {
                var profile = CampaignProfile.Load(root);
                var intro = UnityEditor.AssetDatabase.LoadAssetAtPath<ScenarioDefinition>("Assets/_AeroTrain/Settings/Introduction.asset");
                SaveIntro(TrainingPath.Practice, false);
                SaveIntro(TrainingPath.Campaign, true);
                SaveIntro(TrainingPath.Control, false);
                var special = Resources.Load<ScenarioDefinition>("Scenarios/IndustrialVisibility");
                var control = new TrainingSession(special, path: TrainingPath.Control, profile: profile);
                control.Prepare();
                control.Inspect();
                control.StartOrResume();
                control.InspectMissionPoint(ObjectiveTrigger.InspectionA, true);
                control.Tick(17);
                control.Acknowledge();
                control.ReduceMissionLoad();
                control.Tick(.1);
                control.SubmitObjective(ObjectiveTrigger.ExplainForecast, true);
                control.Finish();
                control.Analyze();
                Assert.That(control.Result.completed, Is.True);
                SessionExport.Save(control, Path.Combine(root, "Training"), "test");

                var initial = Restore();
                Assert.That(initial.Attempts(special.scenarioId, TrainingPath.Control).Count, Is.EqualTo(1));
                Assert.That(initial.Attempts(special.scenarioId), Is.Empty);
                Assert.That(initial.IsOpen(1), Is.False);
                Assert.That(initial.AttemptCount, Is.Zero);

                SaveIntro(TrainingPath.Campaign, false, complete: false);
                Assert.That(Restore().IsOpen(1), Is.False);
                SaveIntro(TrainingPath.Campaign, false);
                var resumed = Restore();
                Assert.That(resumed.IsOpen(1), Is.True);
                Assert.That(resumed.IsOpen(2), Is.False);
                Assert.That(resumed.AttemptCount, Is.EqualTo(2));
                Assert.That(resumed.NextExercise, Is.EqualTo("technical-preparation"));
                Assert.That(resumed.Attempts(intro.scenarioId).Max(TrainingProgram.Score), Is.EqualTo(100));
                Assert.That(resumed.LastActivity, Is.GreaterThan(0));
                var run = profile.runId;
                profile.Restart(root);
                Assert.That(profile.runId, Is.Not.EqualTo(run));
                Assert.That(CampaignProfile.Load(root).profileId, Is.EqualTo(profile.profileId));
                Assert.That(Restore().IsOpen(1), Is.False);
                Assert.That(ScenarioHistory.Load(root).Count, Is.EqualTo(5));
                Assert.That(Restore().Attempts(special.scenarioId, TrainingPath.Control).Count, Is.EqualTo(1));

                CampaignProgress Restore() => new(CampaignProfile.Load(root), ScenarioHistory.Load(root));
                void SaveIntro(TrainingPath path, bool qa, bool complete = true)
                {
                    var session = new TrainingSession(intro, path: path, profile: profile, qaRun: qa);
                    session.Prepare();
                    if (complete) session.Inspect();
                    session.StartOrResume();
                    session.Tick(20);
                    session.Acknowledge();
                    session.Finish();
                    session.Analyze();
                    SessionExport.Save(session, Path.Combine(root, qa ? "QA" : "Research"), "test");
                }
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
