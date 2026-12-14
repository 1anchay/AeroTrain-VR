using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace AeroTrain.Tests
{
    public sealed class ResearchValidationTests
    {
        [Test]
        public void KnownResidualsAndTimeMatching()
        {
            var a = new[] { (0d, 2d), (1d, 4d), (2d, 3d) };
            var b = new[] { (0d, 1d), (1d, 6d), (2d, 3d), (3d, 8d) };
            var r = ResearchValidation.Compare("known", "oracle", a, b, "V", 0, 2, "test", "synthetic", "unit");
            Assert.That(r.mae, Is.EqualTo(1).Within(1e-12));
            Assert.That(r.rmse, Is.EqualTo(Math.Sqrt(5d / 3)).Within(1e-12));
            Assert.That(r.bias, Is.EqualTo(-1d / 3).Within(1e-12));
            Assert.That(r.max_absolute_error, Is.EqualTo(2));
            Assert.That(r.matched, Is.EqualTo(3));
            Assert.That(r.excluded, Is.EqualTo(1));
            Assert.That(r.status, Is.EqualTo("PASS"));
            Assert.That(ResearchValidation.Compare("empty", "test", a, Array.Empty<(double, double)>(), "V", 0, null,
                "test", "synthetic", "unit").status, Is.EqualTo(ResearchValidation.Insufficient));
            Assert.That(ResearchValidation.Compare("unordered", "test", a.Reverse(), b, "V", 0, null,
                "test", "synthetic", "unit").status, Is.EqualTo(ResearchValidation.Incompatible));
        }

        [Test]
        public void ImportChecksHashUnitsDuplicatesMissingAndDisjointSplits()
        {
            string csv = ValidationDataset.CsvHeader + "\na,0,3,1,25\nb,1,3,1,25\n";
            var a = Import(csv, ".csv", "calibration");
            var b = Import(csv.Replace("a,0", "c,0").Replace("b,1", "d,1"), ".csv", "verification");
            Assert.That(a.Read().Count(), Is.EqualTo(2));
            Assert.DoesNotThrow(() => ValidationDataset.CheckSplit(a, b));
            Assert.Throws<DatasetException>(() => ValidationDataset.CheckSplit(a, Import(csv, ".csv", "verification")));
            Assert.Throws<DatasetException>(() => Import(csv, ".csv", "verification", "ms,mV,mA,degC"));
            Assert.Throws<DatasetException>(() => Import(csv.Replace("b,1", "a,1"), ".csv", "verification"));
            Assert.Throws<DatasetException>(() => Import(csv.Replace(",1,25", ",,25"), ".csv", "verification"));
            Assert.Throws<DatasetException>(() => Import("{broken", ".json", "verification"));
            Assert.Throws<DatasetException>(() => Import(csv, ".csv", "verification", synthetic: false));
            Assert.That(Import("{\"observations\":[{\"id\":\"j\",\"seconds\":0,\"voltage_v\":4,\"current_a\":2,\"temperature_c\":20}]}",
                ".json", "verification").Observations.Single().voltage_v, Is.EqualTo(4));
            Assert.That(Import(ValidationDataset.CsvHeader, ".csv", "verification").Observations, Is.Empty);
        }

        [Test]
        public void ModelChecksAreReproducibleAndEmpiricalIsPending()
        {
            var a = ResearchValidation.Run("test");
            var b = ResearchValidation.Run("test");
            Assert.That(a.Count(x => x.status == ResearchValidation.Pass), Is.EqualTo(9));
            Assert.That(a.Single(x => x.id == "independent-empirical").status, Is.EqualTo(ResearchValidation.NotRun));
            Assert.That(a.Select(x => x.actual), Is.EqualTo(b.Select(x => x.actual)));
            Assert.That(a.Select(x => x.sha256), Is.EqualTo(b.Select(x => x.sha256)));
            Assert.That(new ConstantLoadEstimate().EstimateSeconds(new BatteryReading { watts = .01, remainingWh = double.MaxValue }), Is.Null);
        }

        [Test]
        public void SensitivityHonorsBoundariesAndIndependentAttempts()
        {
            var policy = SensitivityPolicy.Baseline;
            Assert.That(SkillSensitivity.Category(64.999, false, policy), Is.EqualTo("PRACTICE"));
            Assert.That(SkillSensitivity.Category(65, false, policy), Is.EqualTo("DEVELOPING"));
            Assert.That(SkillSensitivity.Category(65.001, false, policy), Is.EqualTo("DEVELOPING"));
            Assert.That(SkillSensitivity.Category(84.999, false, policy), Is.EqualTo("DEVELOPING"));
            Assert.That(SkillSensitivity.Category(85, false, policy), Is.EqualTo("DEMONSTRATED"));
            Assert.That(SkillSensitivity.Category(85.001, false, policy), Is.EqualTo("DEMONSTRATED"));
            var data = SkillSensitivity.Demonstration();
            Assert.That(data.All(row => row.configurations == 1350));
            Assert.That(data[0].min_score, Is.EqualTo(50));
            Assert.That(data[2].independent_attempts, Is.EqualTo(1));
            Assert.That(data[3].changed, Is.Zero);
            Assert.That(data.Select(r => r.changed), Is.EqualTo(SkillSensitivity.Demonstration().Select(r => r.changed)));
        }

        [Test]
        public void SyntheticAssignmentResumesAndIsNeverEligible()
        {
            string path = Path.Combine(Path.GetTempPath(), "AeroTrain-exp-" + Guid.NewGuid().ToString("N"));
            try
            {
                var state = ResearchExperiment.Create("1f00b68389d348bfb414824ecc61669d");
                Assert.That(state.condition, Is.EqualTo(ResearchExperiment.Assign(state.participant_id, ResearchExperiment.Protocol)));
                ResearchExperiment.Save(path, state);
                for (int i = 0; i < ResearchExperiment.Stages.Length; i++)
                    state = ResearchExperiment.Advance(path, ResearchExperiment.Load(path));
                Assert.That(state.completed_stages, Is.EqualTo(ResearchExperiment.Stages.Length));
                Assert.That(state.outcomes[1].initial_errors, Is.EqualTo(1));
                Assert.That(state.outcomes[^1].completed, Is.True);
                Assert.That(state.synthetic, Is.True);
                Assert.That(state.statistics_eligible, Is.False);
                Assert.That(ScenarioHistory.Load(path), Is.Empty);
            }
            finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
        }

        static ValidationDataset Import(string content, string extension, string purpose, string units = ValidationDataset.Units, bool synthetic = true)
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            var manifest = new DatasetManifest { id = purpose, format_version = ValidationDataset.Format, source = "synthetic",
                provenance = "test", conditions = "test", permission = "test", missing_policy = "reject", units = units,
                purpose = purpose, sha256 = ValidationDataset.Hash(bytes), frequency_hz = 1, synthetic = synthetic };
            return ValidationDataset.Import(JsonUtility.ToJson(manifest), bytes, extension);
        }
    }
}
