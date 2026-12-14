using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AeroTrain.Tests
{
    public sealed class MissionTests
    {
        [Test]
        public void TerritoryRequiresOrderAndRecordsMissedSteps()
        {
            var config = Resources.Load<ScenarioDefinition>("Scenarios/TerritoryCheck");
            var run = new TrainingSession(config);
            run.Prepare();
            Assert.That(run.SetLayoutVariant(1), Is.True);
            run.RequestHint();
            run.Inspect();
            run.StartOrResume();
            Assert.That(run.SetLayoutVariant(0), Is.False);
            Assert.That(run.InspectMissionPoint(ObjectiveTrigger.InspectionB, true), Is.False);
            Assert.That(run.InspectMissionPoint(ObjectiveTrigger.SafeFinish, true), Is.False);
            Assert.That(run.InspectMissionPoint(ObjectiveTrigger.InspectionA, false), Is.False);
            Assert.That(run.InspectMissionPoint(ObjectiveTrigger.InspectionA, true), Is.True);
            run.Finish();
            run.Analyze();
            Assert.That(run.Result.completed, Is.False);
            Assert.That(run.Result.errors, Is.EqualTo(2));
            Assert.That(run.Result.hints, Is.EqualTo(1));
            Assert.That(run.Result.objectives.Count(o => !o.completed), Is.EqualTo(2));
            Assert.That(run.Events.Select(e => e.action), Does.Contain("objective_skipped_InspectionC"));
            Assert.That(new TrainingSession(config).LayoutVariant, Is.Zero);
        }

        [Test]
        public void WarningRequiresARealLoadChangeAndUpdatedReading()
        {
            var run = new TrainingSession(Resources.Load<ScenarioDefinition>("Scenarios/InspectionWarning"));
            run.Prepare();
            run.Inspect();
            run.StartOrResume();
            run.Tick(17);
            Assert.That(run.Warnings, Is.EqualTo(1));
            run.Acknowledge();
            Assert.That(run.Acknowledged, Is.False);
            Assert.That(run.InspectMissionPoint(ObjectiveTrigger.InspectionA, true), Is.True);
            run.Acknowledge();
            Assert.That(run.ReduceMissionLoad(), Is.True);
            run.SubmitObjective(ObjectiveTrigger.ExplainForecast, true);
            Assert.That(run.Progress.Met(ObjectiveTrigger.ExplainForecast), Is.False);
            run.Tick(.1);
            run.SubmitObjective(ObjectiveTrigger.ExplainForecast, true);
            run.Finish();
            run.Analyze();
            Assert.That(run.Result.completed, Is.True);
            Assert.That(run.Result.score, Is.EqualTo(100).Within(1e-8));
        }
    }
}
