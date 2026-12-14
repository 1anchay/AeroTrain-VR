using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AeroTrain
{
    [Serializable]
    public sealed class ValidationResult
    {
        public string id, protocol, model, git_commit, parameters, units, source, sha256, criterion, status, limitation;
        public double expected, actual, deviation, mae, rmse, bias, max_absolute_error;
        public int matched, excluded;
        public double[] residuals;
        public double excluded_fraction, time_coverage;
    }

    [Serializable]
    public sealed class VerificationPlan
    {
        public string id, dataset_conditions, load, model, approval_reference;
        public double initial_charge, ambient, voltage_rmse, current_rmse, temperature_rmse, time_tolerance;
        public int duration_seconds;
    }

    public static class ResearchValidation
    {
        public const string Protocol = "validation-1";
        public const string Pass = "PASS", Fail = "FAIL", NotRun = "NOT RUN", Insufficient = "INSUFFICIENT DATA", Incompatible = "INCOMPATIBLE DATA";

        public static ValidationResult[] Run(string commit)
        {
            const double tolerance = 1e-8;
            const double step = TrainingFlightModel.StepSeconds;
            var model = new TrainingFlightModel();
            var initial = model.State;
            var idle = model.Step(step, default);
            double zero = Math.Abs(initial.x) + Math.Abs(initial.y) + Math.Abs(initial.z) +
                Math.Abs(idle.x) + Math.Abs(idle.y) + Math.Abs(idle.z);
            var second = new TrainingFlightModel();
            second.Step(step, default);
            double repeat = 0;
            bool boundary = false;
            for (int i = 0; i < 500; i++)
            {
                var command = new FlightInput(1, .2, 1, .4);
                var a = model.Step(step, command);
                var b = second.Step(step, command);
                repeat = Math.Max(repeat, Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y) + Math.Abs(a.z - b.z));
                boundary |= a.boundaryContact;
            }
            bool alternateRejected = false;
            try { model.Step(step / 2, default); }
            catch (ArgumentOutOfRangeException) { alternateRejected = true; }

            var proto = EnergyParameters.Default;
            var energy = new EnergyBattery(proto, 80, 20);
            var estimate = new ConstantLoadEstimate();
            double? empty = estimate.EstimateSeconds(energy.Reading);
            energy.Advance(10, 55);
            var reading = energy.Reading;
            double forecast = estimate.EstimateSeconds(reading) ?? double.NaN;
            double initialWh = .8 * proto.capacityWh;
            double theoretical = (initialWh - 55 * 10 / 3600d) * 3600 / 55;
            var comparison = EnergyComparison.Run(BatteryKind.Demo, BatteryKind.Energy, proto, 80, 20, LoadProfile.Medium, 10);
            return new[]
            {
                Scalar("motion-origin", TrainingFlightModel.Version, "step=0.02; zero command", "m", 0, zero, tolerance, commit),
                Scalar("motion-repeat", TrainingFlightModel.Version, "500 ticks; input=(1,.2,1,.4)", "m", 0, repeat, tolerance, commit),
                Scalar("motion-bound", TrainingFlightModel.Version, "500 ticks; ascent saturation", "flag", 1, boundary && model.State.y == TrainingFlightModel.Ceiling ? 1 : 0, 0, commit),
                Scalar("motion-step-contract", TrainingFlightModel.Version, "invalid step=0.01", "flag", 1, alternateRejected ? 1 : 0, 0, commit),
                Scalar("energy-integral", energy.Version, "2.4 Wh; 80%; 20 degC; 55 W; 10 s", "Wh", 55 * 10 / 3600d, reading.energyWh, tolerance, commit),
                Scalar("energy-balance", energy.Version, "2.4 Wh; 80%; 55 W", "Wh", initialWh, reading.remainingWh + reading.energyWh, tolerance, commit),
                Scalar("electrical-identity", energy.Version, "55 W; after 10 s", "W", reading.watts, reading.volts * reading.amps, tolerance, commit),
                Scalar("forecast-constant-load", "constant-load-1", "last reading; constant 55 W", "s", theoretical, forecast, tolerance, commit),
                Scalar("forecast-empty-input", "constant-load-1", "observed power=0", "flag", 1, empty.HasValue ? 0 : 1, 0, commit),
                Compare("synthetic-model-gap", comparison.candidateVersion + " vs " + comparison.baselineVersion,
                    comparison.candidate.Select(r => (r.seconds, r.volts)), comparison.baseline.Select(r => (r.seconds, r.volts)),
                    "V", 0, null, commit, "synthetic", "80%; 20 degC; medium; 10 s"),
                Pending(commit, "independent-empirical", "Нет независимой проверочной выборки и утверждённых допусков.")
            };
        }

        public static ValidationResult[] CompareIndependent(VerificationPlan plan, ValidationDataset data, string commit)
        {
            if (plan == null || data == null || data.Manifest.synthetic || data.Manifest.purpose != "verification" ||
                data.Manifest.conditions != plan.dataset_conditions || plan.model != EnergyBattery.ModelVersion ||
                string.IsNullOrWhiteSpace(plan.id) || string.IsNullOrWhiteSpace(plan.approval_reference) ||
                plan.voltage_rmse <= 0 || plan.current_rmse <= 0 || plan.temperature_rmse <= 0 ||
                !Enum.TryParse(plan.load, true, out LoadProfile load) || !Enum.IsDefined(typeof(LoadProfile), load))
                throw new DatasetException("Для независимого расчёта нужен согласованный план и проверочная выборка.");
            var model = EnergyComparison.Run(BatteryKind.Demo, BatteryKind.Energy, EnergyParameters.Default,
                plan.initial_charge, plan.ambient, load, plan.duration_seconds).candidate;
            var measured = data.Read().ToArray();
            string parameters = UnityEngine.JsonUtility.ToJson(plan);
            return new[]
            {
                Make("independent-voltage", "V", r => r.volts, r => r.voltageV, plan.voltage_rmse),
                Make("independent-current", "A", r => r.amps, r => r.currentA, plan.current_rmse),
                Make("independent-temperature", "degC", r => r.celsius, r => r.temperatureC, plan.temperature_rmse)
            };

            ValidationResult Make(string id, string units, Func<BatteryReading,double> simulated, Func<IndependentMeasurement,double> observed, double limit) =>
                Compare(id, plan.model, model.Select(r => (r.seconds, simulated(r))), measured.Select(r => (r.seconds, observed(r))),
                    units, plan.time_tolerance, limit, commit, data.Provenance, parameters, data.Manifest.sha256);
        }

        public static ValidationResult Pending(string commit, string id, string limitation) => new()
        {
            id = id, git_commit = commit, protocol = Protocol, model = EnergyBattery.ModelVersion,
            status = NotRun, limitation = limitation
        };

        static ValidationResult Scalar(string id, string version, string input, string units, double expected, double actual, double tolerance, string commit)
        {
            string target = tolerance.ToString("R", CultureInfo.InvariantCulture);
            double error = actual - expected;
            return new ValidationResult
            {
                id = id, protocol = Protocol, model = version, git_commit = commit, parameters = input,
                units = units, source = "synthetic", sha256 = ValidationDataset.Hash(Encoding.UTF8.GetBytes(id + "\n" + input)),
                criterion = "|actual − expected| ≤ " + target, expected = expected,
                actual = double.IsFinite(actual) ? actual : 0, deviation = double.IsFinite(error) ? error : 0,
                status = double.IsFinite(error) && Math.Abs(error) <= tolerance ? Pass : Fail,
                matched = double.IsFinite(actual) ? 1 : 0,
                limitation = "Проверка заявленного свойства учебной модели."
            };
        }

        public static ValidationResult Compare(string id, string model, IEnumerable<(double time, double value)> simulated,
            IEnumerable<(double time, double value)> reference, string units, double timeTolerance, double? rmseLimit,
            string commit, string source, string parameters, string checksum = null)
        {
            var a = simulated.ToArray();
            var b = reference.ToArray();
            var result = Pending(commit, id, "Сопоставление ближайшей по времени пары в пределах допуска. Экстраполяция отсутствует.");
            result.source = source; result.model = model; result.units = units; result.parameters = parameters;
            result.criterion = rmseLimit.HasValue ? "RMSE ≤ " + rmseLimit.Value.ToString("R", CultureInfo.InvariantCulture) : "Допуск не утверждён";
            result.sha256 = checksum ?? ValidationDataset.Hash(Encoding.UTF8.GetBytes(string.Join("\n", b.Select(p =>
                p.time.ToString("R", CultureInfo.InvariantCulture) + "," + p.value.ToString("R", CultureInfo.InvariantCulture)))));
            if (!Ordered(a) || !Ordered(b) || !double.IsFinite(timeTolerance) || timeTolerance < 0 ||
                rmseLimit.HasValue && (!double.IsFinite(rmseLimit.Value) || rmseLimit.Value < 0))
            { result.status = Incompatible; return result; }

            var residuals = new List<double>();
            int i = 0;
            double firstMatched = 0, lastMatched = 0;
            foreach (var point in b)
            {
                if (a.Length == 0 || point.time < a[0].time || point.time > a[^1].time) continue;
                while (i + 1 < a.Length && Math.Abs(a[i + 1].time - point.time) < Math.Abs(a[i].time - point.time)) i++;
                if (i < a.Length && Math.Abs(a[i].time - point.time) <= timeTolerance)
                {
                    if (residuals.Count == 0) firstMatched = point.time;
                    lastMatched = point.time;
                    residuals.Add(a[i++].value - point.value);
                }
            }
            result.matched = residuals.Count;
            result.excluded = b.Length - result.matched;
            result.excluded_fraction = b.Length == 0 ? 0 : (double)result.excluded / b.Length;
            result.time_coverage = b.Length < 2 ? 0 : (lastMatched - firstMatched) / (b[^1].time - b[0].time);
            result.residuals = residuals.ToArray();
            if (residuals.Count < 2) { result.status = Insufficient; return result; }
            double scale = residuals.Max(Math.Abs);
            if (!double.IsFinite(scale)) { result.status = Incompatible; return result; }
            if (scale > 0)
            {
                result.mae = scale * residuals.Average(v => Math.Abs(v) / scale);
                result.rmse = scale * Math.Sqrt(residuals.Average(v => (v / scale) * (v / scale)));
                result.bias = scale * residuals.Average(v => v / scale);
            }
            result.max_absolute_error = scale;
            result.actual = result.rmse;
            result.expected = rmseLimit ?? 0;
            result.deviation = rmseLimit.HasValue ? result.actual - result.expected : 0;
            if (rmseLimit.HasValue) result.status = result.rmse <= rmseLimit ? Pass : Fail;
            return result;
        }

        static bool Ordered((double time, double value)[] points)
        {
            double previous = -1;
            foreach (var p in points)
            {
                if (!double.IsFinite(p.time) || p.time < 0 || p.time <= previous || !double.IsFinite(p.value)) return false;
                previous = p.time;
            }
            return true;
        }
    }
}
