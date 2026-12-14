using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace AeroTrain
{
    public enum TrainingPath { Practice, Campaign, Control }

    public static class TrainingProgram
    {
        public const string Version = "campaign-1";
        public const string Exam = "operator-readiness";
        public const string FlightLesson = "training-flight-energy";

        public sealed class Stage
        {
            public readonly string Title, Objective, Recommendation;
            public readonly string[] Required;

            public Stage(string title, string objective, string recommendation, params string[] required)
            {
                Title = title;
                Objective = objective;
                Recommendation = recommendation;
                Required = required;
            }
        }

        public static readonly Stage[] Stages =
        {
            new("Вводное обучение", "Осмотреть аппарат и распознать сигнал батареи.",
                "Сравните заряд, напряжение, ток и температуру до и после запуска.", "training-ground-intro"),
            new("Базовое управление", "Подготовить аппарат, выполнить взлёт и посадку, сравнить нагрузку.",
                "Повторите взлёт и плавный возврат на стартовую площадку.", "technical-preparation", FlightLesson),
            new("Точность и ориентирование", "Найти заданные гражданские объекты в бортовом кадре.",
                "Сверяйте текущую цель с положением объекта в кадре.", "civil-inspection", "industrial-orientation"),
            new("Прикладная инспекция", "Выполнить осмотр зоны ангара и объяснить энергетический прогноз.",
                "Сравните мощность и оценку времени до и после изменения нагрузки.", "hangar-inspection", "energy-monitoring"),
            new("Изменение условий", "Повторить проверку территории при изменившихся освещении и размещении объектов.",
                "Проверьте порядок осмотра и ориентиры в другой раскладке.", "territory-check"),
            new("Технические отклонения", "Обработать сигнал питания и объяснить прогноз при ограниченной видимости.",
                "Отработайте последовательность: сигнал, снижение нагрузки, проверка прогноза.", "inspection-warning", "industrial-visibility"),
            new("Комплексная проверка", "Объединить подготовку, осмотр и интерпретацию телеметрии без автоматических подсказок.",
                "Для повторения выберите упражнение по критерию с наименьшим результатом.", Exam)
        };

        public static int StageOf(string scenarioId) => Array.FindIndex(Stages, s => s.Required.Contains(scenarioId));
        public static bool IsControlExercise(ScenarioDefinition scenario) => scenario.selectableSupport || scenario.controlSupport;

        public static string PathId(TrainingPath path) => path switch
        {
            TrainingPath.Campaign => "campaign", TrainingPath.Control => "control", _ => "practice"
        };

        public static bool Passed(SessionExport.Report report)
        {
            if (report == null || report.session_type != "training" || report.boundary_contacts > 0 ||
                report.completion_reason != "operator_finished") return false;
            if (report.schema_version >= 4 && report.assessment_result is { objectivesTotal: > 0 })
                return report.assessment_result.completed && report.assessment_result.criticalSafety == 0;
            if (report.maxScore <= 0 || report.score != report.maxScore) return false;
            return report.scenarioId != FlightLesson || report.events?.Any(e => e.action == "guided_flight_complete") == true;
        }

        public static double Score(SessionExport.Report report) => report.schema_version >= 4 && report.assessment_result is { objectivesTotal: > 0 }
            ? report.assessment_result.score : report.maxScore > 0 ? 100d * report.score / report.maxScore : 0;
    }

    [Serializable]
    public sealed class CampaignProfile
    {
        public string profileId, runId;

        public static CampaignProfile Load(string root)
        {
            string path = Path.Combine(root, "Profile", "campaign.json");
            if (File.Exists(path))
            {
                var profile = JsonUtility.FromJson<CampaignProfile>(File.ReadAllText(path));
                if (profile != null && Guid.TryParseExact(profile.profileId, "N", out _) &&
                    Guid.TryParseExact(profile.runId, "N", out _)) return profile;
                throw new IOException("Некорректный локальный профиль программы.");
            }
            var fresh = new CampaignProfile { profileId = NewId(), runId = NewId() };
            fresh.Save(root);
            return fresh;
        }

        public void Restart(string root)
        {
            var replacement = new CampaignProfile { profileId = profileId, runId = NewId() };
            replacement.Save(root);
            runId = replacement.runId;
        }

        void Save(string root)
        {
            string folder = Path.Combine(root, "Profile");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "campaign.json");
            string staging = Path.Combine(folder, NewId() + ".tmp");
            try
            {
                File.WriteAllText(staging, JsonUtility.ToJson(this, true));
                if (File.Exists(path)) File.Replace(staging, path, null);
                else File.Move(staging, path);
            }
            finally { if (File.Exists(staging)) File.Delete(staging); }
        }

        static string NewId() => Guid.NewGuid().ToString("N");
    }

    public sealed class CampaignProgress
    {
        readonly SessionExport.Report[] reports;
        readonly SessionExport.Report[] controlReports;

        public CampaignProgress(CampaignProfile profile, IEnumerable<SessionExport.Report> history)
        {
            var own = history.Where(r => r.session_type == "training" && r.profile_id == profile.profileId &&
                r.program_version == TrainingProgram.Version && r.program_level == TrainingProgram.StageOf(r.scenarioId))
                .OrderByDescending(r => r.saved_utc_ticks).ToArray();
            reports = own.Where(r => r.training_path == "campaign" && r.campaign_run == profile.runId).ToArray();
            controlReports = own.Where(r => r.training_path == "control" && r.control_mode).ToArray();
        }

        public IReadOnlyList<SessionExport.Report> Attempts(string id, TrainingPath path = TrainingPath.Campaign) =>
            (path == TrainingPath.Control ? controlReports : reports).Where(r => r.scenarioId == id).ToArray();

        public bool Passed(string id) => reports.Any(r => r.scenarioId == id && TrainingProgram.Passed(r));
        public bool Completed(int level) => TrainingProgram.Stages[level].Required.All(Passed);
        public bool IsOpen(int level) => level >= 0 && level < TrainingProgram.Stages.Length &&
            Enumerable.Range(0, level).All(Completed);
        public int CompletedCount => Enumerable.Range(0, TrainingProgram.Stages.Length).Count(Completed);
        public int CurrentStage => Enumerable.Range(0, TrainingProgram.Stages.Length)
            .Where(level => !Completed(level)).DefaultIfEmpty(TrainingProgram.Stages.Length - 1).First();
        public string NextExercise => TrainingProgram.Stages[CurrentStage].Required.FirstOrDefault(id => !Passed(id));
        public int AttemptCount => reports.Length;
        public long LastActivity => reports.FirstOrDefault()?.saved_utc_ticks ?? 0;
    }
}
