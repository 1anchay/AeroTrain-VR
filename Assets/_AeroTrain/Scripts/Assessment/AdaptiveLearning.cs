using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroTrain
{
    public enum OperatorSkill { Briefing, Preparation, Flight, Orientation, Registration, Telemetry, Energy, Warnings, Independence, Safety }

    public static class AdaptiveLearning
    {
        public const string Version = "adaptive-1";
        public const int MinimumObservations = 2, PracticeThreshold = 65, DemonstratedThreshold = 85;
        public const double CorrectedCredit = .70;

        public sealed class Evidence
        {
            public OperatorSkill Skill { get; }
            public string Scenario { get; }
            public string ReportId { get; }
            public long Date { get; }
            public double Value { get; }
            public string Fact { get; }

            public Evidence(OperatorSkill skill, string scenario, string reportId, long date, double value, string fact)
            {
                Skill = skill;
                Scenario = scenario;
                ReportId = reportId;
                Date = date;
                Value = value;
                Fact = fact;
            }
        }
        public sealed class Recommendation
        {
            public string Rule { get; }
            public OperatorSkill Skill { get; }
            public int Priority { get; }
            public string Exercise { get; }
            public string Explanation { get; }
            public string[] Facts { get; }
            public string[] Sources { get; }

            public Recommendation(string rule, OperatorSkill skill, int priority, string exercise, string explanation, string[] facts, string[] sources)
            {
                Rule = rule;
                Skill = skill;
                Priority = priority;
                Exercise = exercise;
                Explanation = explanation;
                Facts = facts;
                Sources = sources;
            }
            public string Version => AdaptiveLearning.Version;
        }

        public sealed class Skill
        {
            public OperatorSkill Id { get; }
            public Evidence[] Items { get; }

            public Skill(OperatorSkill id, Evidence[] items)
            {
                Id = id;
                Items = items;
            }
            public double? Score => Items.Length < MinimumObservations ? null : 100 * Items.Average(e => e.Value);
            public string State => Id == OperatorSkill.Safety && Items.FirstOrDefault()?.Value == 0 ? "Требуется повторная проверка" :
                Score == null ? "Недостаточно данных" : Score < PracticeThreshold ? "Требуется практика" :
                Score < DemonstratedThreshold ? "Навык развивается" : "Продемонстрирован в тренажёре";
        }

        public sealed class Snapshot
        {
            public SessionExport.Report[] Reports { get; }
            public Skill[] Skills { get; }
            public Recommendation[] Recommendations { get; }

            public Snapshot(SessionExport.Report[] reports, Skill[] skills, Recommendation[] recommendations)
            {
                Reports = reports;
                Skills = skills;
                Recommendations = recommendations;
            }
        }

        public static SessionExport.Report[] Unique(IEnumerable<SessionExport.Report> source) =>
            source.Where(r => r != null && !string.IsNullOrWhiteSpace(r.experimentId))
                .GroupBy(r => r.experimentId, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() == 1).Select(g => g.Single())
                .OrderByDescending(r => r.saved_utc_ticks).ThenBy(r => r.experimentId, StringComparer.Ordinal).ToArray();

        public static Snapshot Build(IEnumerable<SessionExport.Report> history, CampaignProfile profile, string mode, string path, string next)
        {
            var reports = Unique(history).Where(r => r.session_type == "training" && r.phase == "Analysis" &&
                r.input_mode == mode && r.training_path == path && r.profile_id == profile.profileId &&
                r.program_version == TrainingProgram.Version &&
                (path != "campaign" || r.campaign_run == profile.runId)).ToArray();
            var observations = reports.SelectMany(Observe).ToArray();
            var skills = Enum.GetValues(typeof(OperatorSkill)).Cast<OperatorSkill>()
                .Select(s => new Skill(s, observations.Where(e => e.Skill == s).ToArray())).ToArray();
            var recommendations = new List<Recommendation>();
            foreach (var skill in skills)
            {
                var negative = skill.Items.Where(e => e.Value < 1).ToArray();
                var latest = skill.Items.FirstOrDefault();
                if (skill.Id == OperatorSkill.Safety && latest?.Value == 0)
                    Add("critical-safety", 1, skill.Id, latest.Scenario, "Разберите критическое нарушение и повторите безопасное завершение.", new[] { latest });
                var repeated = negative.GroupBy(e => e.Scenario, StringComparer.Ordinal)
                    .FirstOrDefault(g => g.Select(e => e.ReportId).Distinct().Count() >= 2 && g.Key == latest?.Scenario && latest.Value < 1);
                if (repeated != null && skill.Id != OperatorSkill.Safety && skill.Id != OperatorSkill.Independence)
                    Add("repeated-error", 3, skill.Id, repeated.Key, "Похожие затруднения наблюдались в нескольких попытках. Повторите упражнение.", repeated);
                else if (skill.Id == OperatorSkill.Independence && latest?.Value == 0)
                    Add("hint-dependence", 4, skill.Id, latest.Scenario, "Повторите упражнение самостоятельно и сравните число подсказок.", new[] { latest });
                else if (skill.Score == null && next != null)
                    Add("collect-evidence", 5, skill.Id, SuggestedExercise(skill.Id), "Для этого навыка пока недостаточно наблюдений.", skill.Items);
                else if (skill.Score >= DemonstratedThreshold && latest?.Value == 1)
                    Add("consolidate", 6, skill.Id, latest.Scenario, "Последнее наблюдение успешно. Повторите для закрепления.", new[] { latest });
            }
            if (next != null && path == "campaign")
            {
                var last = reports.FirstOrDefault(r => r.scenarioId == next);
                var evidence = last == null ? Array.Empty<Evidence>() : Observe(last);
                Add("required-exercise", 2, OperatorSkill.Briefing, next, last == null ?
                    "Следующее обязательное занятие программы." : "Обязательное занятие ещё ожидает зачёта.", evidence,
                    last?.experimentId);
            }
            return new Snapshot(reports, skills, recommendations.OrderBy(r => r.Priority)
                .ThenBy(r => r.Rule, StringComparer.Ordinal).ThenBy(r => r.Skill).ToArray());

            void Add(string rule, int priority, OperatorSkill skill, string exercise, string reason, IEnumerable<Evidence> items, string reportId = null)
            {
                var found = items.ToArray();
                recommendations.Add(new Recommendation(rule, skill, priority, exercise, reason,
                    found.Select(e => e.Fact).Distinct().ToArray(),
                    found.Select(e => e.ReportId).Append(reportId).Where(id => id != null).Distinct().ToArray()));
            }
        }

        static string SuggestedExercise(OperatorSkill skill) => skill switch
        {
            OperatorSkill.Briefing or OperatorSkill.Preparation or OperatorSkill.Telemetry => "technical-preparation",
            OperatorSkill.Flight or OperatorSkill.Safety => TrainingProgram.FlightLesson,
            OperatorSkill.Orientation or OperatorSkill.Registration => "industrial-orientation",
            OperatorSkill.Energy or OperatorSkill.Warnings => "industrial-visibility",
            _ => "civil-inspection"
        };

        public static Evidence[] Observe(SessionExport.Report report)
        {
            var items = new List<Evidence>();
            var result = report.schema_version >= 4 ? report.assessment_result : null;
            var actions = (report.events ?? Array.Empty<SessionEvent>()).Select(e => e.action).ToArray();
            if (result?.objectives != null)
                foreach (var goal in result.objectives)
                {
                    if (!Enum.TryParse(goal.id, out ObjectiveTrigger trigger)) continue;
                    bool failed = goal.initialError || (result.methodology != ScenarioResult.AdaptiveVersion &&
                        actions.Contains("objective_attempt_" + goal.id));
                    var skill = trigger switch
                    {
                        ObjectiveTrigger.InspectAircraft => OperatorSkill.Preparation,
                        ObjectiveTrigger.AssessEnvironment => OperatorSkill.Orientation,
                        ObjectiveTrigger.ObserveTarget or ObjectiveTrigger.InspectionA or ObjectiveTrigger.InspectionB or ObjectiveTrigger.InspectionC => OperatorSkill.Registration,
                        ObjectiveTrigger.CheckTelemetry => OperatorSkill.Telemetry,
                        ObjectiveTrigger.ExplainForecast or ObjectiveTrigger.ReduceLoad => OperatorSkill.Energy,
                        ObjectiveTrigger.AcknowledgeWarning => OperatorSkill.Warnings,
                        ObjectiveTrigger.SafeFinish => OperatorSkill.Safety,
                        _ => OperatorSkill.Briefing
                    };
                    if (skill == OperatorSkill.Safety && (result.criticalSafety > 0 || !goal.completed)) continue;
                    string fact = !goal.completed ? "Цель пропущена · " : failed ? "Исправленная ошибка · " : "Цель выполнена · ";
                    Add(skill, goal.completed ? failed ? CorrectedCredit : 1 : 0, fact + goal.label);
                }
            if (result is { objectivesTotal: > 0 })
                Add(OperatorSkill.Independence, result.hints == 0 ? 1 : 0, $"Запросов подсказок · {result.hints}");
            if (result?.criticalSafety > 0 || report.boundary_contacts > 0)
                Add(OperatorSkill.Safety, 0, $"Критических нарушений · {Math.Max(result?.criticalSafety ?? 0, report.boundary_contacts)}");
            if (result?.methodology == ScenarioResult.AdaptiveVersion && actions.Contains("mission_out_of_order"))
                Add(OperatorSkill.Orientation, 0, "Зарегистрирована точка вне установленной последовательности");
            if (report.scenarioId == "training-ground-intro" && actions.Contains("started"))
            {
                Add(OperatorSkill.Preparation, actions.Contains("airframe_inspected") ? 1 : 0,
                    actions.Contains("airframe_inspected") ? "Осмотр аппарата подтверждён" : "Осмотр аппарата пропущен");
                if (actions.Contains("low_charge"))
                    Add(OperatorSkill.Warnings, actions.Contains("warning_acknowledged") ? 1 : 0,
                        actions.Contains("warning_acknowledged") ? "Сигнал подтверждён" : "Сигнал остался без подтверждения");
            }
            if (report.scenarioId == TrainingProgram.FlightLesson && report.training_path == "campaign" && actions.Contains("started"))
                foreach (var (eventId, name) in new[] { ("guided_takeoff", "взлёт"), ("guided_translation", "смещение"),
                    ("guided_airborne_camera", "камера в воздухе"), ("guided_landed", "посадка") })
                    Add(OperatorSkill.Flight, actions.Contains(eventId) ? 1 : 0, (actions.Contains(eventId) ? "Подтверждено · " : "Пропущено · ") + name);
            return items.ToArray();

            void Add(OperatorSkill skill, double value, string fact) =>
                items.Add(new Evidence(skill, report.scenarioId, report.experimentId, report.saved_utc_ticks, value, fact));
        }

        public static bool Comparable(SessionExport.Report a, SessionExport.Report b, bool compareHints = false) =>
            a != null && b != null && a.scenarioId == b.scenarioId && !string.IsNullOrEmpty(a.configuration_version) &&
            a.configuration_version == b.configuration_version && a.input_mode == b.input_mode &&
            a.modelVersion == b.modelVersion && a.motion_model == b.motion_model && !string.IsNullOrEmpty(a.environment_version) &&
            a.environment_id == b.environment_id && a.environment_version == b.environment_version &&
            a.layout_variant == b.layout_variant && a.training_path == b.training_path && a.control_mode == b.control_mode &&
            a.initialChargePercent == b.initialChargePercent && a.ambientCelsius == b.ambientCelsius &&
            a.assessment_result?.methodology == b.assessment_result?.methodology &&
            (!compareHints || a.assessment_result != null && b.assessment_result != null &&
                (a.assessment_result.hints == 0) != (b.assessment_result.hints == 0));
    }
}
