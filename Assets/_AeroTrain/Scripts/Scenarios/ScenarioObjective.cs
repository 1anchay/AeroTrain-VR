using System;
using System.Linq;

namespace AeroTrain
{
    public enum ObjectiveTrigger { BriefingAnswer, InspectAircraft, CheckTelemetry, ObserveTarget, SubmitChecklist, ExplainForecast, AcknowledgeWarning, SafeFinish, InspectionA, InspectionB, InspectionC, ReduceLoad }
    public enum AssessmentCriterion { Understanding, Checklist, Telemetry, Warnings, Independence, Safety }

    [Serializable]
    public struct ScenarioObjective
    {
        public ObjectiveTrigger trigger;
        public AssessmentCriterion criterion;
        public string label;
    }

    [Serializable]
    public struct CriterionResult
    {
        public string id, explanation;
        public int achieved, possible;
        public double normalized, weight;
    }

    [Serializable]
    public sealed class ScenarioResult
    {
        public const string Version = "scenario-rubric-1";
        public string methodology = Version;
        public bool completed;
        public int objectivesMet, objectivesTotal, hints, errors, criticalSafety;
        public double score;
        public CriterionResult[] criteria;
        public ObjectiveOutcome[] objectives;
    }

    public sealed class ScenarioProgress
    {
        readonly ScenarioObjective[] objectives;
        readonly double[] weights;
        int evidence;
        public int Hints { get; private set; }
        public int Errors { get; private set; }
        public int CriticalSafety { get; private set; }

        public ScenarioProgress(ScenarioObjective[] objectives, double[] weights)
        {
            this.objectives = objectives.ToArray();
            if (weights == null || weights.Length != 6) throw new ArgumentException("Six assessment weights are required.", nameof(weights));
            this.weights = weights.ToArray();
            if (this.weights.Any(w => !double.IsFinite(w) || w < 0) || !double.IsFinite(this.weights.Sum()) || this.weights.Sum() <= 0)
                throw new ArgumentException("Assessment weights must be finite and non-negative.");
            if (this.weights[(int)AssessmentCriterion.Independence] == 0 &&
                !this.objectives.Any(o => this.weights[(int)o.criterion] > 0))
                throw new ArgumentException("At least one applicable criterion requires a positive weight.", nameof(weights));
        }

        public bool Matches(ObjectiveTrigger value) => objectives.Any(o => o.trigger == value);
        public bool Met(ObjectiveTrigger value) => (evidence & (1 << (int)value)) != 0;
        public bool Credit(ObjectiveTrigger value)
        {
            if (Met(value) || !Matches(value)) return false;
            evidence |= 1 << (int)value;
            return true;
        }

        public void Hint() => Hints++;
        public void Error(bool critical = false)
        {
            Errors++;
            if (critical) CriticalSafety++;
        }

        public ScenarioResult Evaluate()
        {
            var result = new ScenarioResult
            {
                objectivesMet = objectives.Count(o => Met(o.trigger)), objectivesTotal = objectives.Length,
                hints = Hints, errors = Errors, criticalSafety = CriticalSafety, criteria = new CriterionResult[6], objectives = objectives.Select(o => new ObjectiveOutcome { id = o.trigger.ToString(), label = o.label, completed = Met(o.trigger) }).ToArray()
            };
            double weightSum = 0;
            for (int i = 0; i < 6; i++)
            {
                var criterion = (AssessmentCriterion)i;
                var group = objectives.Where(o => o.criterion == criterion).ToArray();
                int possible = group.Length, achieved = group.Count(o => Met(o.trigger));
                string explanation = possible == 0 ? "В этом задании критерий не оценивается." :
                    string.Join("; ", group.Select(o => $"{o.label} — {(Met(o.trigger) ? "выполнено" : "нет подтверждения")}"));
                if (criterion == AssessmentCriterion.Independence)
                {
                    possible = 1;
                    achieved = Hints == 0 ? 1 : 0;
                    explanation = $"Подсказок: {Hints}. Балл за самостоятельность при нуле.";
                }
                if (criterion == AssessmentCriterion.Safety && possible > 0 && CriticalSafety > 0)
                {
                    achieved = 0;
                    explanation += $" Критических нарушений: {CriticalSafety}.";
                }
                double normalized = possible > 0 ? (double)achieved / possible : 0;
                result.criteria[i] = new CriterionResult
                {
                    id = criterion.ToString(), achieved = achieved, possible = possible, normalized = normalized,
                    weight = possible > 0 ? weights[i] : 0, explanation = explanation
                };
                weightSum += result.criteria[i].weight;
            }
            for (int i = 0; i < result.criteria.Length; i++)
            {
                if (weightSum > 0) result.criteria[i].weight /= weightSum;
                result.score += result.criteria[i].normalized * result.criteria[i].weight;
            }
            result.score *= 100;
            result.completed = result.objectivesMet == result.objectivesTotal && CriticalSafety == 0;
            return result;
        }
    }
}
