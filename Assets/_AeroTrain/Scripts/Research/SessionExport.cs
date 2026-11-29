using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace AeroTrain
{
    public static class SessionExport
    {
        [Serializable]
        sealed class Report
        {
            public string experimentId, scenarioId, applicationVersion, modelVersion, environment, phase;
            public bool synthetic = true;
            public float initialChargePercent, ambientCelsius, lowChargeThresholdPercent, minimumObservationSeconds;
            public int score, maxScore = 3;
            public BatteryReading finalReading;
            public BatteryReading[] samples;
            public SessionEvent[] events;
        }

        public static string Save(TrainingSession session, string root, string applicationVersion)
        {
            if (session.Phase != SessionPhase.Analysis) throw new InvalidOperationException("Session analysis has not begun.");
            var scenario = session.Scenario;
            var report = new Report
            {
                experimentId = session.Id, scenarioId = scenario.scenarioId, applicationVersion = applicationVersion,
                modelVersion = DemoBattery.Version, environment = scenario.environment, phase = session.Phase.ToString(),
                initialChargePercent = scenario.initialCharge, ambientCelsius = scenario.ambientCelsius,
                lowChargeThresholdPercent = scenario.lowChargeThreshold,
                minimumObservationSeconds = scenario.minimumObservationSeconds,
                score = session.Score, finalReading = session.Reading,
                samples = session.Samples.ToArray(), events = session.Events.ToArray()
            };

            Directory.CreateDirectory(root);
            string destination = Path.Combine(root, session.Id);
            if (Directory.Exists(destination)) return destination;
            string staging = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            Directory.CreateDirectory(staging);
            try
            {
                File.WriteAllText(Path.Combine(staging, "report.json"), JsonUtility.ToJson(report, true));
                var csv = new StringBuilder("experiment_id,seconds,charge_percent,volts,amps,celsius\n");
                foreach (var s in report.samples)
                    csv.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:R},{2:R},{3:R},{4:R},{5:R}\n",
                        report.experimentId, s.seconds, s.chargePercent, s.volts, s.amps, s.celsius);
                File.WriteAllText(Path.Combine(staging, "telemetry.csv"), csv.ToString());
                try { Directory.Move(staging, destination); }
                catch (IOException) when (Directory.Exists(destination)) { }
                return destination;
            }
            finally
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
            }
        }
    }
}
