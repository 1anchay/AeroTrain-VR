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
