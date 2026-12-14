using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroTrain
{
    [Serializable]
    public struct ForecastObservation
    {
        public string id, source_session, terminal_event, censor_reason;
        public double issued_at, remaining_wh, watts, event_at, uncertainty_seconds;
        public bool event_observed;
    }

    public static class ForecastValidation
    {
        public static ValidationResult Evaluate(IEnumerable<ForecastObservation> input, string commit, string source, string digest)
        {
            var points = input.ToArray();
            var result = ResearchValidation.Pending(commit, "independent-forecast", "Сопоставляются только зарегистрированные окончания разряда.");
            result.model = "constant-load-1"; result.units = "s"; result.source = source; result.sha256 = digest;
            if (points.Length == 0) return result;
            var forecasts = new List<(double, double)>();
            var observations = new List<(double, double)>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var point in points)
            {
                if (string.IsNullOrWhiteSpace(point.id) || !ids.Add(point.id) || string.IsNullOrWhiteSpace(point.source_session) ||
                    !double.IsFinite(point.issued_at) || point.issued_at < 0 || !double.IsFinite(point.uncertainty_seconds) ||
                    point.uncertainty_seconds < 0 || (!point.event_observed && string.IsNullOrWhiteSpace(point.censor_reason)) ||
                    (point.event_observed && (point.terminal_event != "depletion" || !double.IsFinite(point.event_at) || point.event_at < point.issued_at)))
                { result.status = ResearchValidation.Incompatible; return result; }

                // The historical prediction receives only the recorded snapshot.
                var predicted = new ConstantLoadEstimate().EstimateSeconds(new BatteryReading { remainingWh = point.remaining_wh, watts = point.watts });
                if (!predicted.HasValue || !point.event_observed) continue;
                forecasts.Add((forecasts.Count, predicted.Value));
                observations.Add((observations.Count, point.event_at - point.issued_at));
            }
            result = ResearchValidation.Compare(result.id, result.model, forecasts, observations, "s", 0, null,
                commit, source, "Historical snapshot; end event=depletion; censored records excluded", digest);
            result.excluded = points.Length - result.matched;
            result.excluded_fraction = (double)result.excluded / points.Length;
            return result;
        }
    }
}
