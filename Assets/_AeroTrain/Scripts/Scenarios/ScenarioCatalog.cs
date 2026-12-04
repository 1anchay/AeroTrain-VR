using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AeroTrain
{
    public sealed class ScenarioCatalog
    {
        public static readonly string[] Levels =
        {
            "Вводное обучение", "Сенсомоторная подготовка", "Точность выполнения",
            "Прикладные гражданские задания", "Изменение условий", "Отклонения и безопасность", "Комплексная проверка"
        };

        public static ScenarioCatalog Load(ScenarioDefinition intro) =>
            new(Resources.LoadAll<ScenarioDefinition>("Scenarios")
                .Concat(new[] { intro, Resources.Load<ScenarioDefinition>("FlightPractice") }).Where(s => s != null));

        public ScenarioCatalog(IEnumerable<ScenarioDefinition> definitions)
        {
            var byId = new Dictionary<string, ScenarioDefinition>(StringComparer.Ordinal);
            foreach (var definition in definitions)
            {
                if (definition == null || string.IsNullOrWhiteSpace(definition.scenarioId) ||
                    !byId.TryAdd(definition.scenarioId, definition))
                    throw new ArgumentException("Every scenario requires a unique ID.");
                if (definition.level < 0 || definition.level >= Levels.Length)
                    throw new ArgumentException($"Invalid level for {definition.scenarioId}.");
                _ = definition.ComplexityIndex;
                if (definition.HasObjectives)
                {
                    var triggers = new HashSet<ObjectiveTrigger>();
                    foreach (var goal in definition.objectives)
                        if (!Enum.IsDefined(typeof(ObjectiveTrigger), goal.trigger) ||
                            !Enum.IsDefined(typeof(AssessmentCriterion), goal.criterion) ||
                            string.IsNullOrWhiteSpace(goal.label) || !triggers.Add(goal.trigger))
                            throw new ArgumentException($"Invalid or duplicate objective for {definition.scenarioId}.");
                    _ = new ScenarioProgress(definition.objectives, definition.assessmentWeights);
                }
            }
            foreach (var item in byId.Values)
                if (!string.IsNullOrEmpty(item.prerequisite) &&
                    (!byId.TryGetValue(item.prerequisite, out var earlier) || earlier.level >= item.level))
                    throw new ArgumentException($"Invalid prerequisite for {item.scenarioId}.");
            Scenarios = byId.Values.OrderBy(x => x.level).ThenBy(x => x.scenarioId, StringComparer.Ordinal).ToArray();
        }

        public IReadOnlyList<ScenarioDefinition> Scenarios { get; }
    }
}
