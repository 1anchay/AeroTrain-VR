using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        EnvironmentProfile briefingWeather;
        AdaptiveLearning.Recommendation briefingRecommendation;
        static AdaptiveLearning.Recommendation pendingRecommendation;
        static string pendingAdaptation;
        IReadOnlyList<SessionExport.Report> cachedAdaptiveHistory;
        AdaptiveLearning.Snapshot dashboardSnapshot;
        string dashboardSnapshotKey;
        int dashboardTab, recommendationIndex, attemptGroup, historyPage;
        bool dashboardControl;
        int selectedSkill;

        static void BenchmarkAdaptive()
        {
            var profile = new CampaignProfile { profileId = "synthetic-qa", runId = "benchmark" };
            var reports = Enumerable.Range(1, 1000).Select(i => new SessionExport.Report
            {
                experimentId = i.ToString(), scenarioId = "industrial-visibility", session_type = "training", phase = "Analysis",
                profile_id = profile.profileId, campaign_run = profile.runId, input_mode = "desktop", training_path = "campaign",
                program_version = TrainingProgram.Version, saved_utc_ticks = i, schema_version = 5,
                assessment_result = new ScenarioResult
                {
                    objectivesTotal = 1,
                    objectives = new[] { new ObjectiveOutcome { id = "CheckTelemetry", completed = true, initialError = i % 3 == 0 } }
                }
            }).ToArray();
            AdaptiveLearning.Build(reports, profile, "desktop", "campaign", null);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) AdaptiveLearning.Build(reports, profile, "desktop", "campaign", null);
            Debug.Log($"QA ADAPTIVE BENCH syntheticReports={reports.Length} meanMs={timer.Elapsed.TotalMilliseconds / 10:F3}");
            Application.Quit();
        }

        void OpenDashboard()
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Панель обучаемого", 65, 36, 1305, 65, 48, Color.white, true);
            string[] tabs = { "Обзор", "Карта навыков", "Рекомендации", "Сравнение попыток" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int tab = i;
                Action(tabs[i], 65 + i * 321, 112, 304, () => { dashboardTab = tab; OpenDashboard(); }, i == dashboardTab);
            }
            Action("В меню", 65, 804, 245, () => ShowMenu(false));
            Action(dashboardControl ? "Контрольные попытки" : "Попытки программы", 327, 804, 340,
                () => { dashboardControl = !dashboardControl; recommendationIndex = attemptGroup = historyPage = 0; OpenDashboard(); });
            Action("К программе", 688, 804, 300, () => ShowProgram(TrainingPath.Campaign));
            Action("К контролю", 1007, 804, 300, () => ShowProgram(TrainingPath.Control));
            try
            {
                campaignProfile = CampaignProfile.Load(CampaignRoot);
                var timer = System.Diagnostics.Stopwatch.StartNew();
                if (cachedAdaptiveHistory == null)
                {
                    cachedAdaptiveHistory = ScenarioHistory.Load(CampaignRoot);
                    dashboardSnapshot = null;
                }
                var progress = new CampaignProgress(campaignProfile, cachedAdaptiveHistory);
                string mode = InputModeManager.Active == OperatorMode.Vr ? "vr" : "desktop";
                string snapshotKey = $"{campaignProfile.profileId}/{campaignProfile.runId}/{mode}/{dashboardControl}";
                if (dashboardSnapshot == null || dashboardSnapshotKey != snapshotKey)
                {
                    dashboardSnapshotKey = snapshotKey;
                    dashboardSnapshot = AdaptiveLearning.Build(cachedAdaptiveHistory, campaignProfile, mode,
                        dashboardControl ? "control" : "campaign", dashboardControl ? null : progress.NextExercise);
                }
                var snapshot = dashboardSnapshot;
                if (InputModeManager.QaRequested) Debug.Log($"QA ADAPTIVE reports={snapshot.Reports.Length} ms={timer.Elapsed.TotalMilliseconds:F3}");
                Label($"{(mode == "vr" ? "OpenXR" : "Desktop")}  ·  {AdaptiveLearning.Version}  ·  Предварительная учебная оценка",
                    65, 171, 1305, 36, 19, Accent);
                switch (dashboardTab)
                {
                    case 1: DrawSkills(snapshot, progress); break;
                    case 2: DrawRecommendations(snapshot, progress); break;
                    case 3: DrawComparisons(snapshot); break;
                    default: DrawDashboardOverview(snapshot, progress); break;
                }
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or ArgumentException)
            {
                Label("Локальный профиль недоступен. Проверьте каталог сохранений.", 65, 244, 1260, 70, 27, WarningColor);
            }
        }

        void DrawDashboardOverview(AdaptiveLearning.Snapshot snapshot, CampaignProgress progress)
        {
            Plate(65, 226, 1298, 119, Surface);
            Label($"Этапы программы {progress.CompletedCount}/7  ·  Попытки выбранного режима {snapshot.Reports.Length}",
                87, 242, 1220, 46, 28, Color.white, true);
            for (int i = 0; i < 7; i++) Plate(87 + i * 176, 304, 156, 7, progress.Completed(i) ? Accent : Ink);
            Label("История занятий", 65, 368, 1200, 51, 30, Color.white, true);
            if (snapshot.Reports.Length == 0)
                Label("Попыток пока нет. После первого занятия здесь появятся наблюдения инструктора.", 65, 440, 1300, 76, 25, Muted);
            int pages = Math.Max(1, (snapshot.Reports.Length + 4) / 5);
            historyPage %= pages;
            int y = 425;
            foreach (var report in snapshot.Reports.Skip(historyPage * 5).Take(5))
            {
                var saved = report;
                Action($"{report.scenarioTitle ?? report.scenarioId}  ·  {TrainingProgram.Score(report):F0}/100", 65, y, 920,
                    () => DrawInstructor(saved, OpenDashboard));
                Label(AttemptDate(report.saved_utc_ticks), 1005, y, 330, 49, 18, Muted);
                y += 59;
            }
            if (pages > 1)
                Action($"Следующие записи  ·  {historyPage + 1}/{pages}", 1001, 736, 362,
                    () => { historyPage = (historyPage + 1) % pages; OpenDashboard(); });
        }

        void DrawSkills(AdaptiveLearning.Snapshot snapshot, CampaignProgress progress)
        {
            var green = new Color(.40f, .85f, .66f);
            for (int i = 0; i < snapshot.Skills.Length; i++)
            {
                int index = i;
                var skill = snapshot.Skills[i];
                int y = 224 + i * 54;
                Action(SkillName(skill.Id), 65, y, 392, () => { selectedSkill = index; OpenDashboard(); }, i == selectedSkill)
                    .GetComponentInChildren<UnityEngine.UI.Text>().fontSize = 17;
                Plate(475, y + 20, 220, 8, Surface);
                if (skill.Score is double value) Plate(475, y + 20, (int)Math.Round(value * 2.2), 8,
                    value >= AdaptiveLearning.DemonstratedThreshold ? green : value < AdaptiveLearning.PracticeThreshold ? WarningColor : Accent);
                Label(skill.Score?.ToString("F0") ?? "—", 710, y, 68, 46, 22, Color.white);
            }
            var detail = snapshot.Skills[selectedSkill];
            Plate(790, 224, 573, 538, Surface);
            Label(SkillName(detail.Id), 815, 241, 510, 64, 28, Color.white, true);
            Label(detail.State + $"\nНаблюдений {detail.Items.Length}", 815, 313, 510, 70, 21, Accent);
            var evidence = EvidenceReliability.Evaluate(detail, snapshot.Reports, summaryOnly: true);
            Label($"{evidence.state} · занятий {evidence.lessons}", 815, 568, 510, 53, 17, Muted);
            var newest = detail.Items.FirstOrDefault();
            if (newest != null)
            {
                var latest = snapshot.Reports.First(r => r.experimentId == newest.ReportId);
                var older = snapshot.Reports.LastOrDefault(r => r.experimentId != newest.ReportId && AdaptiveLearning.Comparable(latest, r) &&
                    detail.Items.Any(item => item.ReportId == r.experimentId));
                string trend = older == null ? "Динамика · нужна сопоставимая попытка" :
                    $"Динамика · {100 * (detail.Items.Where(e => e.ReportId == latest.experimentId).Average(e => e.Value) - detail.Items.Where(e => e.ReportId == older.experimentId).Average(e => e.Value)):+0;-0;0} п.п.";
                Label(AttemptDate(latest.saved_utc_ticks) + "\n" + trend, 815, 388, 510, 74, 20, Color.white);
                string[] issues = detail.Items.Where(e => e.Value < 1).Select(e => e.Fact).Distinct().Take(2).ToArray();
                Label(issues.Length > 0 ? string.Join("\n", issues) : newest.Fact, 815, 468, 510, 104, 20, Muted);
            }
            var recommended = snapshot.Recommendations.FirstOrDefault(r => r.Skill == detail.Id);
            if (recommended != null) DrawRecommendationLaunch(recommended, progress, 815, 698, 518, "Закрепить навык");
            Action("Достаточность доказательств", 815, 630, 518, () =>
            {
                evidenceDetail = EvidenceReliability.Evaluate(detail, snapshot.Reports);
                ShowControlCenter(2);
            });
        }

        void DrawRecommendations(AdaptiveLearning.Snapshot snapshot, CampaignProgress progress)
        {
            var items = snapshot.Recommendations;
            if (items.Length == 0)
            {
                Label("Рекомендации появятся после наблюдаемого действия или при выборе обязательного занятия.", 65, 255, 1300, 91, 26, Muted);
                return;
            }
            recommendationIndex %= items.Length;
            var item = items[recommendationIndex];
            var exercise = Definition(item.Exercise);
            Plate(65, 226, 1298, 526, Surface);
            Label($"Приоритет {item.Priority}  ·  {SkillName(item.Skill)}", 92, 250, 1160, 50, 26,
                item.Priority == 1 ? new Color(1f, .44f, .44f) : Accent);
            Label(exercise?.title ?? item.Exercise, 92, 318, 1200, 74, 32, Color.white, true);
            Label(item.Explanation, 92, 399, 1210, 80, 24, Color.white);
            Label(item.Facts.Length == 0 ? "Наблюдений по правилу пока нет." : string.Join("\n", item.Facts.Take(3)),
                92, 489, 1220, 111, 21, Muted);
            Label($"{item.Rule}  ·  {item.Version}  ·  Источников {item.Sources.Length}", 92, 609, 1200, 36, 18, Muted);
            DrawRecommendationLaunch(item, progress, 92, 675, 420, "Открыть упражнение");
            if (item.Sources.Length > 0)
                Action("Разбор ошибок", 529, 675, 337, () => DrawInstructor(snapshot.Reports.First(r => r.experimentId == item.Sources[0]), OpenDashboard));
            Action($"Следующая  ·  {recommendationIndex + 1}/{items.Length}", 883, 675, 420,
                () => { recommendationIndex = (recommendationIndex + 1) % items.Length; OpenDashboard(); });
        }

        void DrawRecommendationLaunch(AdaptiveLearning.Recommendation item, CampaignProgress progress, int x, int y, int width, string label)
        {
            var exercise = Definition(item.Exercise);
            if (exercise == null) return;
            var path = dashboardControl ? TrainingPath.Control : TrainingPath.Campaign;
            bool available = progress.IsOpen(exercise.level) && (!dashboardControl || TrainingProgram.IsControlExercise(exercise));
            Action(available ? label : $"Откроется на уровне {exercise.level}", x, y, width, available ? () =>
            {
                BeginBriefing(exercise, path);
                briefingRecommendation = item;
            } : null, available);
        }

        void DrawComparisons(AdaptiveLearning.Snapshot snapshot)
        {
            var groups = snapshot.Reports.Where(a => snapshot.Reports.Any(b => b.experimentId != a.experimentId && AdaptiveLearning.Comparable(a, b)))
                .GroupBy(a => a.scenarioId).Select(g => g.First()).ToArray();
            if (groups.Length == 0)
            {
                Label("Нужны две попытки одного упражнения в сопоставимых условиях.", 65, 254, 1290, 90, 27, Muted);
                return;
            }
            attemptGroup %= groups.Length;
            var latest = groups[attemptGroup];
            var runs = snapshot.Reports.Where(r => AdaptiveLearning.Comparable(latest, r)).Reverse().ToArray();
            var first = runs[0];
            Label(latest.scenarioTitle ?? latest.scenarioId, 65, 220, 1300, 66, 31, Color.white, true);
            Plate(65, 299, 1298, 136, Surface);
            for (int i = 0; i < runs.Length; i++)
            {
                int x = 89 + (int)(1220d * i / runs.Length);
                int h = (int)Math.Round(Math.Clamp(TrainingProgram.Score(runs[i]), 0, 100));
                Plate(x, 417 - h, Math.Max(2, Math.Min(58, 1100 / runs.Length)), h, Accent);
            }
            Label($"Первая {TrainingProgram.Score(first):F0}  →  Последняя {TrainingProgram.Score(latest):F0} / 100  ·  Попыток {runs.Length}",
                65, 454, 1298, 42, 23, Accent);
            Label($"Модельное время {first.finalReading.seconds:F1} → {latest.finalReading.seconds:F1} с",
                65, 710, 900, 37, 18, Muted);
            if (latest.assessment_result is { objectivesTotal: > 0, criteria: not null } && first.assessment_result is { objectivesTotal: > 0, criteria: not null })
            {
                Label($"Ошибки {first.assessment_result.errors} → {latest.assessment_result.errors}    ·    Подсказки {first.assessment_result.hints} → {latest.assessment_result.hints}" +
                    (string.IsNullOrEmpty(latest.recommendation_rule) ? "" : $"    ·    Повторение {latest.recommendation_rule}"),
                    65, 506, 1298, 39, 20, Color.white);
                for (int i = 0; i < Math.Min(6, Math.Min(first.assessment_result.criteria.Length, latest.assessment_result.criteria.Length)); i++)
                {
                    var a = first.assessment_result.criteria[i];
                    var b = latest.assessment_result.criteria[i];
                    Label(CriterionLabels[i] + (a.possible == 0 || b.possible == 0 ? " · н/д" : $" · {a.normalized:P0} → {b.normalized:P0}"),
                        65 + i % 2 * 625, 549 + i / 2 * 39, 600, 36, 18, Muted);
                }
                var supported = runs.LastOrDefault(r => AdaptiveLearning.Comparable(latest, r, true));
                if (supported != null)
                    Label($"С подсказками и самостоятельно · {TrainingProgram.Score(supported):F0} / {TrainingProgram.Score(latest):F0} · порядок по истории",
                        65, 674, 935, 42, 18, Muted);
            }
            Action("Следующее упражнение", 1010, 730, 353, () => { attemptGroup = (attemptGroup + 1) % groups.Length; OpenDashboard(); });
        }

        void ShowInstructor()
        {
            var report = ScenarioHistory.Load(CampaignRoot).FirstOrDefault(r => r.experimentId == session.Id);
            DrawInstructor(report, ShowStation);
        }

        void DrawInstructor(SessionExport.Report report, Action back)
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Инструктор AeroTrain", 65, 43, 1300, 78, 51, Color.white, true);
            Action("Назад", 65, 801, 326, back);
            if (report == null) { Label("Сохраните отчёт, чтобы открыть разбор.", 65, 244, 1300, 65, 24, Muted); return; }
            Label(report.scenarioTitle ?? report.scenarioId, 65, 135, 1298, 67, 29, Accent);
            var facts = AdaptiveLearning.Observe(report);
            var events = report.events ?? Array.Empty<SessionEvent>();
            int wrongAnswers = events.Count(e => e.action?.StartsWith("answer_wrong_", StringComparison.Ordinal) == true);
            int invisible = events.Count(e => e.action == "mission_point_not_visible");
            int outOfOrder = events.Count(e => e.action == "mission_out_of_order");
            var previous = (cachedAdaptiveHistory ??= ScenarioHistory.Load(CampaignRoot)).LastOrDefault(r =>
                r.experimentId != report.experimentId && r.saved_utc_ticks < report.saved_utc_ticks && AdaptiveLearning.Comparable(report, r));
            Plate(65, 227, 1298, 524, Surface);
            Label(TrainingProgram.Passed(report) ? "Зачёт подтверждён" : "Посмотрите незавершённые цели и журнал.",
                93, 248, 1200, 52, 27, Color.white, true);
            string issues = string.Join("\n", facts.Where(f => f.Value < 1).Select(f => f.Fact).Distinct().Take(5));
            var reasons = new List<string>();
            if (wrongAnswers > 0) reasons.Add($"Неверных ответов {wrongAnswers}");
            if (invisible > 0) reasons.Add($"Точка вне видимости {invisible}");
            if (outOfOrder > 0) reasons.Add($"Нарушений порядка {outOfOrder}");
            if (reasons.Count > 0) issues = string.Join(" · ", reasons) + "\n" + issues;
            Label(issues.Length == 0 ? "В доступных данных ошибок по навыкам нет." : issues, 93, 313, 1215, 161, 21, WarningColor);
            Label(string.Join("\n", facts.Where(f => f.Value == 1).Select(f => f.Fact).Distinct().Take(3)),
                93, 477, 1215, 106, 20, Muted);
            if (report.assessment_result?.methodology == ScenarioResult.AdaptiveVersion)
            {
                var result = report.assessment_result;
                Label($"Первая попытка {result.firstPassQuality:P0}  ·  Исправления {result.corrections}  ·  Порядок {result.sequenceErrors}  ·  Оценка {result.instructionalScore:F0}/100",
                    93, 586, 1215, 43, 20, Accent);
            }
            if (previous != null)
                Label($"Изменение сопоставимого результата {TrainingProgram.Score(report) - TrainingProgram.Score(previous):+0;-0;0} п.п.",
                    93, 635, 1200, 37, 19, Muted);
            Label(facts.Any(e => e.Value < 1) ? "Следующий шаг · повторите это упражнение и сравните наблюдаемые цели." :
                "Следующий шаг · продолжите программу или закрепите навык повторением.", 93, 686, 1200, 42, 20, Color.white);
        }

        ScenarioDefinition Definition(string id) => ScenarioCatalog.Load(scenario).Scenarios.FirstOrDefault(s => s.scenarioId == id);
        static string AttemptDate(long ticks) => ticks is > 0 and <= 3155378975999999999 ? new DateTime(ticks, DateTimeKind.Utc).ToLocalTime().ToString("g") : "Дата неизвестна";
        static string SkillName(OperatorSkill skill) => new[] { "Понимание задания", "Техническая подготовка", "Управление в симуляторе",
            "Пространственное ориентирование", "Регистрация объектов", "Интерпретация телеметрии", "Энергетическая модель",
            "Технические предупреждения", "Самостоятельность", "Безопасность" }[(int)skill];
    }
}
