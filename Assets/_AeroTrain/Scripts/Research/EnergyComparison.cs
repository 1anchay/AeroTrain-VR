using System;
using System.Collections.Generic;

namespace AeroTrain
{
    [Serializable]
    public sealed class EnergyComparison
    {
        public string experimentId, applicationVersion, input_mode;
        public string scenarioId = "energy-model-comparison";
        public string session_type = "research", data_source = "synthetic_load", completion_reason = "time_limit";
        public bool synthetic = true, statistics_eligible = true;
        public int schema_version = 3;
        public string baselineVersion, candidateVersion, profile;
        public double initialChargePercent, ambientCelsius;
        public int durationSeconds;
        public EnergyParameters energyParameters;
        public BatteryReading[] baseline, candidate;

        public static EnergyComparison Run(BatteryKind baselineKind, BatteryKind candidateKind, EnergyParameters parameters,
            double charge, double ambient, LoadProfile profile, int duration)
        {
            EnergyParameters.Check(duration, 1, 3600, nameof(duration));
            parameters.Validate();
            var first = SyntheticLoad.Create(baselineKind, parameters, charge, ambient);
            var second = SyntheticLoad.Create(candidateKind, parameters, charge, ambient);
            var a = new List<BatteryReading>(duration + 1) { first.Reading };
            var b = new List<BatteryReading>(duration + 1) { second.Reading };
            const double step = TrainingFlightModel.StepSeconds;
            for (int tick = 0; tick < duration * 50; tick++)
            {
                double watts = SyntheticLoad.Power(profile, tick * step);
                first.Advance(step, watts);
                second.Advance(step, watts);
                if ((tick + 1) % 50 != 0) continue;
                var left = first.Reading;
                var right = second.Reading;
                left.seconds = right.seconds = (tick + 1) / 50;
                a.Add(left);
                b.Add(right);
            }
            return new EnergyComparison
            {
                experimentId = Guid.NewGuid().ToString("N"),
                baselineVersion = first.Version, candidateVersion = second.Version,
                initialChargePercent = charge, ambientCelsius = ambient, durationSeconds = duration,
                energyParameters = parameters, profile = profile.ToString().ToLowerInvariant(),
                baseline = a.ToArray(), candidate = b.ToArray()
            };
        }
    }
}
