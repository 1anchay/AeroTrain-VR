using System;
using System.IO;
using System.Linq;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("AeroTrain.Tests")]

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        internal static string CampaignRootOverride;
        static string CampaignRoot => CampaignRootOverride ?? Application.persistentDataPath;
        static TrainingPath pendingPath, returnProgram;
        static CampaignProfile pendingProfile;
        TrainingPath briefingPath;
        CampaignProfile campaignProfile;
        int programStage = -1;
        string programSelection;

        void BeginBriefing(ScenarioDefinition definition, TrainingPath path)
        {
            briefingScenario = definition;
            briefingWeather = null;
            briefingRecommendation = null;
            briefingPath = path;
            briefingControl = path == TrainingPath.Control;
            ShowMenu(true);
        }

        void ShowProgram(TrainingPath path)
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            bool checking = path == TrainingPath.Control;
            Label(checking ? "Контрольное обучение" : "Программа подготовки", 65, 43, 1300, 74, 48, Color.white, true);
            Action("В меню", 65, 802, 250, () => { programStage = -1; ShowMenu(false); });
            try
            {
                campaignProfile = CampaignProfile.Load(CampaignRoot);
                DrawProgram(path, new CampaignProgress(campaignProfile, ScenarioHistory.Load(CampaignRoot)));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning(e.Message);
                Label("Локальный профиль недоступен. Проверьте каталог сохранений и повторите вход.", 65, 215, 1250, 82, 26, WarningColor);
            }
        }

        void DrawProgram(TrainingPath path, CampaignProgress progress)
        {
            bool checking = path == TrainingPath.Control;
            if (programStage < 0) programStage = checking ? 4 : progress.CurrentStage;
            var catalog = ScenarioCatalog.Load(scenario);
            int active = programStage;
            var stage = TrainingProgram.Stages[active];
            var entries = stage.Required.Select(id => catalog.Scenarios.Single(s => s.scenarioId == id))
                .Where(s => !checking || TrainingProgram.IsControlExercise(s)).ToArray();
            var chosen = entries.FirstOrDefault(s => s.scenarioId == programSelection) ??
                entries.FirstOrDefault(s => !progress.Passed(s.scenarioId)) ?? entries.FirstOrDefault();
            programSelection = chosen?.scenarioId;
            Label(checking ? "Результаты контрольных попыток сохраняются отдельно" :
                $"Завершено этапов {progress.CompletedCount}/{TrainingProgram.Stages.Length}  ·  Попыток {progress.AttemptCount}",
                65, 119, 830, 34, 22, Muted);
            if (progress.LastActivity > 0)
                Label($"Активность {new DateTime(progress.LastActivity, DateTimeKind.Utc).ToLocalTime():d}", 675, 119, 223, 34, 19, Muted);
            for (int i = 0; i < TrainingProgram.Stages.Length; i++)
            {
                int level = i;
                Plate(65 + i * 189, 166, 173, 5, progress.Completed(i) ? Accent : Surface);
                string state = progress.Completed(i) ? "Пройден" : progress.IsOpen(i) ? "Открыт" : "Закрыт";
                Action($"{i}  ·  {TrainingProgram.Stages[i].Title}\n{state}", 65, 207 + 76 * i, 363,
                    () => { programStage = level; programSelection = null; ShowProgram(path); }, i == active)
                    .GetComponentInChildren<UnityEngine.UI.Text>().fontSize = 16;
            }

            Plate(453, 203, 922, 555, Surface);
            Label(stage.Title, 475, 214, 870, 54, 34, Color.white, true);
            Label(stage.Objective, 475, 271, 866, 59, 21, Muted);
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                var attempts = progress.Attempts(entry.scenarioId, path);
                string state = attempts.Any(TrainingProgram.Passed) ? "Пройдено" :
                    !progress.IsOpen(active) ? "Закрыто" : attempts.Count > 0 ? "Повторить" : "К выполнению";
                Action($"{state}  ·  {entry.title}", 475, 339 + i * 58, 870,
                    () => { programSelection = entry.scenarioId; ShowProgram(path); }, entry == chosen)
                    .GetComponentInChildren<UnityEngine.UI.Text>().fontSize = 17;
            }

            if (chosen != null)
            {
                var attempts = progress.Attempts(chosen.scenarioId, path);
                LocationImage(LocationFor(chosen), 987, 471, 358, 180);
                Label(LocationFor(chosen)?.title ?? "Учебная локация", 987, 654, 358, 55, 17, Muted);
                Label($"Предварительный индекс {chosen.ComplexityIndex:F3}  ·  Попыток {attempts.Count}", 475, 471, 495, 40, 19, Accent);
                Label(attempts.Count == 0 ? "Результатов пока нет" :
                    $"Последний {TrainingProgram.Score(attempts[0]):F0}/100  ·  Лучший {attempts.Max(TrainingProgram.Score):F0}/100",
                    475, 516, 495, 40, 19, Color.white);
                Label("Условие зачёта: " + (chosen.HasObjectives ? "все обязательные цели и безопасное завершение." :
                    chosen.scenarioId == TrainingProgram.FlightLesson ? "все этапы практики и безопасное завершение." :
                    "осмотр, наблюдение и подтверждение предупреждения."), 475, 560, 495, 84, 19, Muted);
            }
            else Label("На этом уровне предусмотрены учебные занятия программы.", 475, 385, 862, 78, 23, Muted);

            string status = !progress.IsOpen(active) ? $"Сначала завершите уровень {progress.CurrentStage} «{TrainingProgram.Stages[progress.CurrentStage].Title}»." :
                stage.Recommendation;
            Label(status, 475, 698, 870, 47, 18, progress.IsOpen(active) ? Muted : WarningColor);
            if (!checking)
            {
                Action("Рекомендуемые занятия", 910, 116, 465, () => { dashboardTab = 2; OpenDashboard(); });
                Action("Начать заново", 325, 802, 224, ConfirmCampaignRestart);
                string next = progress.NextExercise;
                if (next != null)
                    Action("Продолжить обучение", 567, 802, 314,
                        () => BeginBriefing(catalog.Scenarios.Single(s => s.scenarioId == next), path), true);
                else Action("Итоговый профиль", 567, 802, 314, () => ShowCampaignSummary(0), true);
            }
            if (chosen != null)
            {
                bool hasAttempts = progress.Attempts(chosen.scenarioId, path).Count > 0;
                Action(hasAttempts ? "Повторить занятие" : "Открыть занятие", 913, 802, 462,
                    progress.IsOpen(active) ? () => BeginBriefing(chosen, path) : null, checking);
            }
        }

        void ConfirmCampaignRestart()
        {
            Overlay("Начать программу заново?", "Текущая программа начнётся с уровня 0. История завершённых занятий и контрольные результаты сохранятся.");
            Action("Начать заново", 465, 525, 510, () =>
            {
                try { campaignProfile.Restart(CampaignRoot); programStage = -1; programSelection = null; ShowProgram(TrainingPath.Campaign); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Debug.LogWarning(e.Message);
                    Overlay("Сброс недоступен", "Проверьте доступ к каталогу локального профиля.");
                    Action("К программе", 465, 610, 510, () => ShowProgram(TrainingPath.Campaign));
                }
            });
            Action("Отмена", 465, 610, 510, () => ShowProgram(TrainingPath.Campaign), true);
        }

        void ShowCampaignSummary(int detailLevel)
        {
            var progress = new CampaignProgress(campaignProfile, ScenarioHistory.Load(CampaignRoot));
            if (!progress.Completed(6)) { ShowProgram(TrainingPath.Campaign); return; }
            var examAttempts = progress.Attempts(TrainingProgram.Exam);
            var exam = examAttempts.First(TrainingProgram.Passed).assessment_result;
            var catalog = ScenarioCatalog.Load(scenario);
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Итоговый профиль подготовки", 65, 44, 1310, 76, 49, Color.white, true);
            Label($"Этапов завершено {progress.CompletedCount}/7  ·  Всего попыток {progress.AttemptCount}  ·  Учебный результат в AeroTrain VR",
                65, 127, 1310, 45, 24, Accent);
            Plate(65, 196, 660, 557, Surface);
            Plate(749, 196, 626, 557, Surface);
            Label("Результаты комплексной проверки", 772, 208, 575, 49, 26, Color.white, true);
            for (int i = 0; i < exam.criteria.Length; i++)
            {
                var item = exam.criteria[i];
                Label($"{CriterionLabels[i]}   ·   {item.achieved}/{item.possible}   ·   {item.normalized:P0}",
                    773, 270 + i * 44, 570, 38, 20, Color.white);
            }
            Label($"Первые ошибки {exam.initialErrors}  ·  Исправления {exam.corrections}  ·  Подсказки {exam.hints}",
                773, 547, 570, 44, 19, Accent);
            int weakest = Array.IndexOf(exam.criteria, exam.criteria.OrderBy(c => c.normalized).First());
            int revisit = weakest switch { 1 => 3, 2 or 3 => 5, 5 => 1, _ => 2 };
            Label("Рекомендация · " + TrainingProgram.Stages[exam.score >= 99.99 ? 4 : revisit].Recommendation,
                773, 600, 570, 110, 20, Muted);
            for (int i = 0; i < TrainingProgram.Stages.Length; i++)
            {
                int stage = i;
                Action(i.ToString(), 85 + 88 * i, 222, 76, () => ShowCampaignSummary(stage), i == detailLevel);
            }
            Label(TrainingProgram.Stages[detailLevel].Title, 85, 300, 610, 53, 29, Accent, true);
            int y = 368;
            foreach (var id in TrainingProgram.Stages[detailLevel].Required)
            {
                var definition = catalog.Scenarios.Single(s => s.scenarioId == id);
                var results = progress.Attempts(id);
                Label(definition.title, 85, y, 610, 70, 22, Color.white, true);
                Label($"Попыток {results.Count}  ·  Последний {TrainingProgram.Score(results[0]):F0}/100  ·  Лучший {results.Max(TrainingProgram.Score):F0}/100",
                    85, y + 75, 610, 45, 19, Muted);
                y += 149;
            }
            Action("К программе", 65, 802, 385, () => ShowProgram(TrainingPath.Campaign));
        }
    }
}
