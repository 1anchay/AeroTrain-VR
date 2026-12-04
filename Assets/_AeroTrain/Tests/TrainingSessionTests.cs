using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AeroTrain.Tests
{
    public sealed class TrainingSessionTests
    {
        ScenarioDefinition scenario;
        TrainingSession session;

        [SetUp]
        public void SetUp()
        {
            scenario = ScriptableObject.CreateInstance<ScenarioDefinition>();
            session = new TrainingSession(scenario);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(scenario);

        [Test]
        public void BriefingPreventsPrematureStart()
        {
            session.StartOrResume();
            session.Tick(60);
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Briefing));
            Assert.That(session.Reading.seconds, Is.Zero);
            Assert.That(session.Events.Count, Is.EqualTo(1));
        }

        [Test]
        public void PauseFreezesModelTimeAndRemovesLoad()
        {
            session.Prepare();
            session.StartOrResume();
            session.Tick(4);
            session.Pause();
            session.Tick(10);
            Assert.That(session.Reading.seconds, Is.EqualTo(4));
            Assert.That(session.Reading.amps, Is.Zero);
            session.StartOrResume();
            session.Tick(1);
            Assert.That(session.Reading.amps, Is.EqualTo(8));
            Assert.That(session.Reading.chargePercent, Is.EqualTo(25.75).Within(.001));
        }

        [Test]
        public void EndOfChargeFinishesOnceAndKeepsOrderedSamples()
        {
            session.Prepare();
            session.Inspect();
            session.StartOrResume();
            session.Tick(20);
            session.Acknowledge();
            session.Acknowledge();
            session.Tick(200);
            session.Analyze();
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Analysis));
            Assert.That(session.Reading.chargePercent, Is.EqualTo(0).Within(.00001));
            Assert.That(session.Score, Is.EqualTo(3));
            Assert.That(session.Events.Count(e => e.action == "low_charge"), Is.EqualTo(1));
            Assert.That(session.Events.Count(e => e.action == "warning_acknowledged"), Is.EqualTo(1));
            Assert.That(session.Samples.Select(s => s.seconds), Is.Ordered);
        }

        [Test]
        public void ExportIsStableAndIncludesProvenance()
        {
            session.Prepare();
            session.StartOrResume();
            session.Tick(2);
            session.Finish();
            session.Analyze();
            var root = Path.Combine(Path.GetTempPath(), "AeroTrainTests", session.Id);
            try
            {
                string path = SessionExport.Save(session, root, "test-build");
                Assert.That(SessionExport.Save(session, root, "test-build"), Is.EqualTo(path));
                string json = File.ReadAllText(Path.Combine(path, "report.json"));
                Assert.That(json, Does.Contain(session.Id).And.Contain(scenario.scenarioId)
                    .And.Contain("test-build").And.Contain(DemoBattery.Version).And.Contain("finished"));
                string[] csv = File.ReadAllLines(Path.Combine(path, "telemetry.csv"));
                Assert.That(csv[0], Is.EqualTo("experiment_id,seconds,charge_percent,volts,amps,celsius,input_mode,session_type,schema_version"));
                Assert.That(csv.Length, Is.EqualTo(session.Samples.Count + 1));
                Assert.That(Directory.GetDirectories(root).Length, Is.EqualTo(1));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
