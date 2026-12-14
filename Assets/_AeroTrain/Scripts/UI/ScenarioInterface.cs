using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        static readonly string[] CriterionLabels =
        {
            "Понимание задания", "Контрольный список", "Телеметрия",
            "Предупреждения", "Самостоятельность", "Безопасность"
        };

        ScenarioCatalog catalog;
        IReadOnlyList<SessionExport.Report> history;
        int selectedLevel, historyIndex;
        ScenarioDefinition selection;
        TrainingLocation catalogLocation;
        bool researchHistory;
        int leftConfig, rightConfig = 1;

        void OpenScenarioCatalog() => OpenScenarioCatalog(null);

        void OpenScenarioCatalog(TrainingLocation location)
        {
            catalogLocation = location;
            selection = null;
            catalog = ScenarioCatalog.Load(scenario);
            history = ScenarioHistory.Load(Application.persistentDataPath);
            ShowCatalog();
        }

        void ShowCatalog()
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Свободная практика", 65, 50, 1310, 82, 56, Color.white, true);
            var scenarios = catalog.Scenarios.Where(d => catalogLocation == null || d.locationId == catalogLocation.locationId).ToArray();
            for (int i = 0; i < ScenarioCatalog.Levels.Length; i++)
            {
                int level = i;
                var definitions = scenarios.Where(d => d.level == level).ToArray();
                int complete = definitions.Count(d => history.Any(r => r.scenarioId == d.scenarioId && Passed(r)));
                string progress = definitions.Length == 0 ? "В разработке" : $"{complete}/{definitions.Length}";
                Action($"Уровень {level}  ·  {progress}", 65, 159 + i * 75, 350, () =>
                {
                    selectedLevel = level;
                    selection = null;
                    ShowCatalog();
                }, level == selectedLevel);
            }

            Plate(445, 155, 930, 605, Surface);
            Label(ScenarioCatalog.Levels[selectedLevel], 475, 172, 872, 60, 32, Accent, true);
            var choices = scenarios.Where(d => d.level == selectedLevel).ToArray();
            if (choices.Length == 0)
                Label("В разработке", 475, 260, 872, 60, 27, Muted);
            for (int i = 0; i < choices.Length; i++)
            {
                var item = choices[i];
                Action(item.title, 475, 248 + 59 * i, 870, () => { selection = item; ShowCatalog(); }, item == selection);
            }
            if (selection != null)
            {
                var latest = history.FirstOrDefault(r => r.scenarioId == selection.scenarioId);
                LocationImage(LocationFor(selection), 944, 375, 401, 206);
                Label(selection.description, 475, 373, 450, 82, 21, Color.white);
                Label(selection.objective, 475, 456, 450, 67, 20, Accent);
                Label($"Предварительный индекс  {selection.ComplexityIndex:F3}   ·   Конфигурация {selection.configurationVersion}",
                    475, 525, 450, 34, 17, Muted);
                Label(latest == null ? "Предыдущий результат  ·  нет занятий" : "Предыдущий результат  ·  " + HistoryResult(latest),
                    475, 583, 870, 37, 19, Color.white);
                bool available = selection.scenarioId != TrainingProgram.Exam && ScenarioHistory.IsAvailable(selection, history);
                string access = selection.scenarioId == TrainingProgram.Exam ? "Доступ через программу подготовки" :
                    available ? "Доступно" : "Требуется выполнить: " +
                    catalog.Scenarios.First(d => d.scenarioId == selection.prerequisite).title;
                Label(access + (selection.HasObjectives ? "   ·   Подсказки учитываются в отчёте" : ""),
                    475, 620, 870, 34, 20, Muted);
                Action("Открыть брифинг", 475, 669, 380, available ? () => { BeginBriefing(selection, TrainingPath.Practice); } : null, available);
            }
            Action("В меню", 65, 795, 350, () => ShowMenu(false));
            Action("Учебные локации", 445, 795, 350, ShowLocations);
        }

        static bool Passed(SessionExport.Report report) => report.schema_version >= 4
            ? report.assessment_result?.completed == true
            : report.score == report.maxScore;

        void ShowObjectiveChecklist()
        {
            NewPage();
            modal = true;
            pulseUntil = 0;
            Plate(280, 100, 880, 670, Ink);
            Label("Контрольный список", 310, 120, 820, 63, 40, Color.white, true);
            string steps = string.Join("\n", scenario.objectives.Select(o =>
                (session.Progress.Met(o.trigger) ? "✓   " : "○   ") + o.label));
            Label(steps, 310, 203, 820, 151, 25, Color.white).alignment = TextAnchor.UpperLeft;
            bool ready = session.Phase == SessionPhase.Preparation;
            bool active = session.Phase is SessionPhase.Running or SessionPhase.Paused;
            bool Pending(ObjectiveTrigger trigger) => session.Progress.Matches(trigger) && !session.Progress.Met(trigger) &&
                (!scenario.IsMission || session.CurrentObjective == trigger);
            if (ready && Pending(ObjectiveTrigger.BriefingAnswer))
                ObjectiveQuestion(ObjectiveTrigger.BriefingAnswer, scenario.briefingQuestion, scenario.correctAnswer, scenario.incorrectAnswer);
            else if (active && Pending(ObjectiveTrigger.CheckTelemetry))
                ObjectiveQuestion(ObjectiveTrigger.CheckTelemetry, "Какой показатель отражает долю оставшегося заряда?",
                    "Заряд, %", "Температура, °C");
            else if (active && Pending(ObjectiveTrigger.ObserveTarget))
            {
                if (viewingCamera)
                {
                    var video = Rect(page, "Видеопоток", 310, 363, 288, 162).gameObject.AddComponent<RawImage>();
                    video.texture = feed;
                    video.raycastTarget = false;
                    DrawOnboardCue(310, 363, 288, 162);
                }
                Label("Проверьте, виден ли указанный автомобиль в бортовом кадре.", 622, 362, 500, 110, 23, Accent);
                Action("Подтвердить кадр", 622, 479, 502, () => SubmitChecklistAnswer(ObjectiveTrigger.ObserveTarget, TargetInFrame()));
            }
            else if (active && Pending(ObjectiveTrigger.SubmitChecklist))
                ObjectiveQuestion(ObjectiveTrigger.SubmitChecklist, scenario.checklistQuestion, scenario.checklistCorrect, scenario.checklistIncorrect);
            else if (active && Pending(ObjectiveTrigger.ExplainForecast))
                ObjectiveQuestion(ObjectiveTrigger.ExplainForecast, "При каком условии применима показанная оценка времени?",
                    "При постоянной мощности", "При любой нагрузке");
            else if (active && Pending(ObjectiveTrigger.AcknowledgeWarning))
                Label("Подтвердите предупреждение о низком заряде на панели станции, когда оно появится.", 310, 375, 820, 100, 23, Accent);
            Label(checklistStatus ?? "", 310, 572, 820, 49, 20, Muted);
            Action("К панели станции", 310, 668, 820, () => { checklistStatus = null; CloseOverlay(); }, true);
        }

        string checklistStatus;

        void ObjectiveQuestion(ObjectiveTrigger trigger, string question, string correct, string incorrect)
        {
            Label(question, 310, 372, 820, 70, 25, Accent);
            bool correctFirst = trigger is ObjectiveTrigger.BriefingAnswer or ObjectiveTrigger.ExplainForecast;
            Action(correctFirst ? correct : incorrect, 310, 467, 403, () => SubmitChecklistAnswer(trigger, correctFirst));
            Action(correctFirst ? incorrect : correct, 725, 467, 405, () => SubmitChecklistAnswer(trigger, !correctFirst));
        }

        void SubmitChecklistAnswer(ObjectiveTrigger trigger, bool value)
        {
            session.SubmitObjective(trigger, value);
            if (session.Progress.Met(trigger)) worldAudio?.Confirm();
            checklistStatus = session.Progress.Met(trigger) ? "Пункт засчитан." : trigger switch
            {
                ObjectiveTrigger.ObserveTarget => "Проверьте изображение с бортовой камеры.",
                ObjectiveTrigger.CheckTelemetry when session.Reading.seconds < scenario.minimumObservationSeconds =>
                    $"Соберите показания за {scenario.minimumObservationSeconds:F0} с.",
                ObjectiveTrigger.ExplainForecast when session.Phase != SessionPhase.Running => "Продолжите симуляцию для получения прогноза.",
                _ => "Проверьте показания или условия задания и повторите."
            };
            ShowObjectiveChecklist();
        }

        bool TargetInFrame()
        {
            if (!viewingCamera || string.IsNullOrEmpty(scenario.targetObject)) return false;
            var renderer = targetRenderer;
            if (renderer == null) return false;
            var position = onboard.WorldToViewportPoint(renderer.bounds.center);
            return position.z > onboard.nearClipPlane && position.x is > 0 and < 1 && position.y is > 0 and < 1;
        }

        void ShowObjectiveHint()
        {
            session.RequestHint();
            NewPage();
            modal = true;
            pulseUntil = 0;
            Plate(280, 185, 880, 415, Ink);
            Label("Подсказка", 310, 205, 820, 64, 38, Color.white, true);
            Label(scenario.hint, 310, 300, 820, 132, 27, Color.white);
            Action("Вернуться", 310, 501, 820, CloseOverlay, true);
        }

        void ShowObjectiveReport()
        {
            NewPage();
            desktop?.Capture(false);
            Plate(0, 0, 1440, 900, Ink);
            Label(scenario.title, 64, 39, 1312, 76, scenario.IsMission ? 40 : 49, Color.white, true);
            var result = session.Result;
            var reading = session.Reading;
            string state = result.completed ? "Выполнено" : "Требуется повторить";
            Label($"Уровень {scenario.level}   ·   Индекс {session.DifficultyIndex:F3}   ·   {state}   ·   {result.score:F0}/100",
                65, 119, 1310, 49, 25, Accent, true);
            Plate(63, 186, 736, 531, Surface);
            if (scenario.IsMission)
            {
                Label("Цели задания", 84, 199, 692, 47, 30, Color.white, true);
                int rowHeight = Math.Min(67, 456 / result.objectives.Length);
                for (int i = 0; i < result.objectives.Length; i++)
                {
                    var goal = result.objectives[i];
                    Label((goal.corrected ? "Исправлено   ·   " : goal.completed ? "Выполнено   ·   " : "Пропущено   ·   ") + goal.label,
                        85, 248 + rowHeight * i, 690, rowHeight, rowHeight < 55 ? 17 : 20, goal.completed ? Color.white : WarningColor);
                }
            }
            else Label("Критерии оценки", 84, 199, 692, 47, 30, Color.white, true);
            for (int i = 0; !scenario.IsMission && i < result.criteria.Length; i++)
            {
                var row = result.criteria[i];
                string value = row.possible == 0 ? "Н/Д" : $"{row.achieved}/{row.possible}   ·   {row.normalized:P0}";
                int y = 253 + 67 * i;
                Label(CriterionLabels[i] + "   " + value, 85, y, 690, 31, 21, Color.white, true);
                Label(CriterionExplanation(i, row.possible), 85, y + 28, 690, 32, 16, Muted);
            }
            Plate(816, 186, 561, 531, Surface);
            Label($"{reading.seconds:F1} с   ·   Заряд {session.InitialCharge:F1} → {reading.chargePercent:F1} %",
                837, 202, 520, 45, 25, Color.white);
            Label($"Подсказки {result.hints}   ·   Ошибки {result.errors}   ·   Сигналы {session.Warnings}",
                837, 253, 520, 34, 19, Accent);
            if (result.methodology != ScenarioResult.Version)
                Label($"Первые ошибки {result.initialErrors}   ·   Исправлено {result.corrections}",
                    837, 281, 520, 30, 17, Muted);
            CreatePlot("Заряд, %   ·   0—100", 837, 313, 519, 103, false).SetSeries(session.Samples, null, false, 100);
            CreatePlot("Мощность, Вт   ·   0—125", 837, 481, 519, 103, true).SetSeries(session.Samples, null, true, 125);
            Label("Горизонталь — модельное время, с", 837, 632, 519, 29, 17, Muted);
            if (scenario.IsMission)
                Label($"Самостоятельность {result.criteria[(int)AssessmentCriterion.Independence].normalized:P0}", 837, 645, 519, 26, 17, Accent);
            Label((scenario.IsMission ? MissionAdvice(result) : ReportAdvice(result)) + "   ·   " + CompletionLabel(session.CompletionReason), 65, 725, 1310, 42, 19, Muted);
            Label(exportStatus ?? "", 65, 768, 1310, 28, 16, Muted);
            Action("Журнал действий", 65, 810, 287, () => ShowScenarioJournal(session.Events, ShowObjectiveReport));
            if (session.ProfileId != null) Action("Разбор инструктора", 816, 662, 545, ShowInstructor);
            Action("Повторить сохранение", 366, 810, 317, () => { Save(); ShowStation(); });
            Action("Новая сессия", 697, 810, 326, keepReport ? null : ResetSession);
            Action(session.Path == TrainingPath.Practice ? "В меню" : "К программе", 1037, 810, 340, keepReport ? null : ReturnToMenu, true);
        }

        static string CriterionExplanation(int index, int possible) => possible == 0 ? "Критерий не применяется в этом упражнении." : index switch
        {
            0 => "Засчитывается правильный ответ на вопрос брифинга.",
            1 => "Засчитываются подтверждённые шаги списка.",
            2 => "Засчитывается верное объяснение показания или прогноза.",
            3 => "Засчитывается подтверждение после появления сигнала.",
            4 => "Балл начисляется при выполнении без подсказок.",
            _ => "Проверяются условия завершения и нарушения границы."
        };

        static string ReportAdvice(ScenarioResult result) =>
            result.criticalSafety > 0 ? "Перед повтором проверьте границы, посадку и предупреждения." :
            result.errors > 0 ? "Разберите отмеченные в журнале попытки и их условия." :
            !result.completed ? "При повторе проверьте незакрытые пункты списка." :
            result.hints > 0 ? "Попробуйте повторить упражнение без подсказок." : "Проверьте ход выполнения в журнале.";

        void OpenHistory() => StartHistory(false);
        void OpenResearchHistory() => StartHistory(true);

        void StartHistory(bool research)
        {
            history = ScenarioHistory.Load(Application.persistentDataPath);
            historyIndex = 0;
            researchHistory = research;
            replayStatus = null;
            ShowHistory();
        }

        string replayStatus;

        void ShowHistory()
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label(researchHistory ? "Повторные занятия и журналы" : "Результаты подготовки", 65, 40, 1310, 84, 51, Color.white, true);
            Label("Локальные учебные сессии   ·   Синтетическая телеметрия", 65, 126, 1310, 47, 24, Accent);
            Action("Назад", 65, 810, 285, researchHistory ? ShowResearch : () => ShowMenu(false));
            if (history.Count == 0)
            {
                Label("Завершите занятие, чтобы увидеть его отчёт.", 65, 260, 1100, 84, 32, Color.white);
                return;
            }
            var item = history[historyIndex];
            var previous = researchHistory ? history.Skip(historyIndex + 1).FirstOrDefault(r => r.scenarioId == item.scenarioId) : null;
            Plate(65, 191, 623, 568, Surface);
            Label(item.scenarioTitle ?? item.scenarioId, 86, 210, 580, 95, 29, Color.white, true);
            Label(HistoryResult(item), 86, 305, 580, 47, 22, Accent);
            string detail = item.schema_version >= 4 ? ConfigurationSummary(item) : "Ранее сохранённая конфигурация";
            if (!string.IsNullOrEmpty(item.environment_version))
                detail += $"\nСреда {item.environment_id} · {item.environment_version}" +
                    (item.control_mode ? " · контроль" : "");
            Label(detail, 86, 365, 580, 128, 20, Muted);
            Label($"Длительность {item.finalReading.seconds:F1} с · Заряд {item.initialChargePercent:F1} → {item.finalReading.chargePercent:F1} %\nСобытий {item.events?.Length ?? 0} · Режим {item.input_mode}\n" +
                (previous == null ? "" : "Предыдущее занятие · " + HistoryResult(previous) + $" · событий {previous.events?.Length ?? 0}"),
                86, 517, 580, 129, 19, Color.white);
            if (item.assessment_result is { methodology: ScenarioResult.DetailedVersion } outcomes)
                Label($"Цели {outcomes.objectivesMet}/{outcomes.objectivesTotal} · Первые ошибки {outcomes.initialErrors} · Исправлено {outcomes.corrections}",
                    86, 618, 580, 39, 18, Accent);
            Action("Журнал действий", 86, 674, 275, () => ShowHistoryJournal(item));
            if (previous != null) Action("Предыдущий журнал", 376, 674, 291, () => ShowHistoryJournal(previous));

            Plate(710, 191, 665, 568, Surface);
            Label(previous == null ? "Энергетические ряды занятия" : "Выбранное (голубой) и предыдущее (янтарный)",
                731, 207, 622, 56, 22, Color.white);
            float duration = (float)Math.Max(item.finalReading.seconds, previous?.finalReading.seconds ?? 0);
            CreatePlot("Заряд, %   ·   0—100", 731, 280, 622, 121, false).SetSeries(item.samples ?? Array.Empty<BatteryReading>(), previous?.samples, false, 100, duration);
            CreatePlot("Мощность, Вт   ·   0—125", 731, 465, 622, 121, true).SetSeries(item.samples ?? Array.Empty<BatteryReading>(), previous?.samples, true, 125, duration);
            if (researchHistory)
            {
                Action("Воспроизвести команды", 731, 641, 330, item.commands is { Length: > 0 } ? () => CheckReplay(item) : null);
                Label(replayStatus ?? "", 731, 699, 622, 44, 17, Muted);
            }
            Label($"Занятие {historyIndex + 1} из {history.Count}", 380, 811, 310, 51, 22, Muted);
            Action("Новее", 740, 810, 280, historyIndex > 0 ? () => MoveHistory(-1) : null);
            Action("Старее", 1037, 810, 338, historyIndex + 1 < history.Count ? () => MoveHistory(1) : null);
        }

        void MoveHistory(int change)
        {
            historyIndex += change;
            replayStatus = null;
            ShowHistory();
        }

        void ShowHistoryJournal(SessionExport.Report item) => ShowScenarioJournal(item.events, ShowHistory);

        void ShowScenarioJournal(IReadOnlyList<SessionEvent> entries, Action back, int first = 0)
        {
            entries ??= Array.Empty<SessionEvent>();
            string lines = string.Join("\n", entries.Skip(first).Take(10).Select(e => $"{e.seconds,6:F1} с     {EventLabel(e.action)}"));
            Overlay("Журнал событий", lines, 18);
            Action("Ранее", 465, 579, 155, first > 0 ? () => ShowScenarioJournal(entries, back, first - 10) : null);
            Label($"{Math.Min(first + 1, entries.Count)}–{Math.Min(first + 10, entries.Count)} из {entries.Count}", 645, 579, 170, 50, 17, Muted);
            Action("Далее", 820, 579, 155, first + 10 < entries.Count ? () => ShowScenarioJournal(entries, back, first + 10) : null);
            Action("Вернуться", 465, 650, 510, back, true);
        }

        void CheckReplay(SessionExport.Report report)
        {
            try
            {
                var replay = ScenarioReplay.Verify(report);
                replayStatus = replay.matches ? "Воспроизведение совпало с отчётом." :
                    $"Расхождение: положение {replay.positionError:G3} м, энергия {replay.energyError:G3} Вт·ч.";
            }
            catch (ArgumentException) { replayStatus = "Журнал не поддерживается или содержит неполные данные."; }
            ShowHistory();
        }

        static string ConfigurationSummary(SessionExport.Report item)
        {
            var d = item.difficulty_vector;
            return $"Конфигурация {item.configuration_version}   ·   Уровень {item.difficulty_level}   ·   Индекс {item.difficulty_index:F3}\n" +
                $"Реакция {d.reaction:F2}   ·   Задачи {d.concurrentTasks:F2}   ·   Непредсказуемость {d.unpredictability:F2}\n" +
                $"Возмущения {d.disturbances:F2}   ·   Последствия {d.errorConsequences:F2}   ·   Поддержка {d.supportDemand:F2}";
        }

        void ShowResearchConfigurations()
        {
            catalog = ScenarioCatalog.Load(scenario);
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Сравнение конфигураций", 65, 47, 1310, 80, 54, Color.white, true);
            Label("Вектор, веса и предварительный индекс сложности", 65, 130, 1310, 49, 24, Accent);
            ConfigCard(leftConfig, 65, () => { leftConfig = (leftConfig + 1) % catalog.Scenarios.Count; ShowResearchConfigurations(); });
            ConfigCard(rightConfig, 732, () => { rightConfig = (rightConfig + 1) % catalog.Scenarios.Count; ShowResearchConfigurations(); });
            Action("В лабораторию", 65, 810, 330, ShowResearch);
        }

        void ConfigCard(int index, int x, Action next)
        {
            var item = catalog.Scenarios[index];
            var v = item.difficultyVector;
            var w = item.difficultyWeights;
            Plate(x, 200, 643, 555, Surface);
            Label(item.title, x + 25, 221, 593, 99, 30, Color.white, true);
            Label($"Уровень {item.level}  ·  Версия {item.configurationVersion}  ·  Индекс {item.ComplexityIndex:F3}",
                x + 25, 322, 593, 52, 21, Accent);
            string values = $"Реакция                            {v.reaction:F2}   ×   {w.reaction:F3}\n"
                + $"Одновременные задачи     {v.concurrentTasks:F2}   ×   {w.concurrentTasks:F3}\n"
                + $"Непредсказуемость           {v.unpredictability:F2}   ×   {w.unpredictability:F3}\n"
                + $"Возмущения                     {v.disturbances:F2}   ×   {w.disturbances:F3}\n"
                + $"Последствия ошибок         {v.errorConsequences:F2}   ×   {w.errorConsequences:F3}\n"
                + $"Поддержка                       {v.supportDemand:F2}   ×   {w.supportDemand:F3}";
            Label(values, x + 25, 387, 593, 225, 22, Color.white);
            Action("Следующая конфигурация", x + 25, 670, 593, next);
        }
        static string HistoryResult(SessionExport.Report item) => item.schema_version >= 4 && item.assessment_result is { } result ?
            $"{(result.completed ? "Выполнено" : "Не выполнено")} · {result.score:F0}/100 · Подсказки {result.hints}" :
            $"{item.score}/{item.maxScore}";
    }
}
