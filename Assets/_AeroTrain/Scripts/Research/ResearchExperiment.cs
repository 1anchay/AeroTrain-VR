using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace AeroTrain
{
    [Serializable]
    public sealed class ExperimentCheckpoint
    {
        public string participant_id, condition, protocol, program_version, rubric, adaptive_policy, scenario, environment;
        public bool synthetic = true, statistics_eligible;
        public int completed_stages;
        public ExperimentOutcome[] outcomes = Array.Empty<ExperimentOutcome>();
    }

    [Serializable]
    public struct ExperimentOutcome
    {
        public string stage, attempt_id, feedback;
        public bool completed, recommendation_opened, recommended_repeat_completed, assigned_feedback_delivered;
        public double simulated_seconds;
        public int initial_errors, corrections, hints, critical;
    }

    public static class ResearchExperiment
    {
        public const string Protocol = "adaptive-demo-1";
        public static readonly string[] Stages = { "Ознакомление", "Исходная проверка", "Учебная практика",
            "Обратная связь", "Повторная практика", "Контрольная проверка" };

        public static string Assign(string pseudonym, string seed) =>
            Convert.ToInt32(ValidationDataset.Hash(Encoding.UTF8.GetBytes(seed + "|" + pseudonym)).Substring(0, 2), 16) % 2 == 0 ? "A" : "B";

        public static ExperimentCheckpoint Create(string participantId = null)
        {
            string id = participantId ?? Guid.NewGuid().ToString("N");
            return new ExperimentCheckpoint
            {
                participant_id = id, condition = Assign(id, Protocol), protocol = Protocol,
                program_version = TrainingProgram.Version, rubric = ScenarioResult.AdaptiveVersion,
                adaptive_policy = AdaptiveLearning.Version, scenario = "industrial-visibility", environment = "morning-fog"
            };
        }

        public static ExperimentCheckpoint Load(string root)
        {
            string path = Path.Combine(root, "checkpoint.json");
            if (!File.Exists(path)) return null;
            var state = JsonUtility.FromJson<ExperimentCheckpoint>(ResearchArtifacts.ReadBounded(path));
            if (state == null || !state.synthetic || state.statistics_eligible || state.protocol != Protocol ||
                !Guid.TryParseExact(state.participant_id, "N", out _) || state.condition != Assign(state.participant_id, Protocol) ||
                state.completed_stages < 0 || state.completed_stages > Stages.Length || state.outcomes?.Length != state.completed_stages ||
                state.program_version != TrainingProgram.Version || state.rubric != ScenarioResult.AdaptiveVersion ||
                state.adaptive_policy != AdaptiveLearning.Version || state.scenario != "industrial-visibility" ||
                state.environment != "morning-fog")
                throw new InvalidDataException("Состояние эксперимента несовместимо.");
            return state;
        }

        public static ExperimentCheckpoint Advance(string root, ExperimentCheckpoint state)
        {
            if (state.completed_stages >= Stages.Length) return state;
            var next = JsonUtility.FromJson<ExperimentCheckpoint>(JsonUtility.ToJson(state));
            int step = next.completed_stages;
            var outcome = new ExperimentOutcome { stage = Stages[step], completed = true };
            if (step == 3)
            {
                outcome.assigned_feedback_delivered = true;
                outcome.recommendation_opened = next.condition == "B";
                outcome.feedback = next.condition == "B" ? "Синтетический разбор · проверьте интерпретацию прогноза по предыдущей попытке." :
                    "Стандартная инструкция · повторите порядок этапов перед контрольной проверкой.";
            }
            if (step is 1 or 2 or 4 or 5)
            {
                var scenario = Resources.Load<ScenarioDefinition>("Scenarios/IndustrialVisibility");
                var session = new TrainingSession(scenario, controlMode: step is 1 or 5,
                    profile: new CampaignProfile { profileId = next.participant_id, runId = next.participant_id });
                session.Prepare(); session.Inspect(); session.StartOrResume();
                session.InspectMissionPoint(ObjectiveTrigger.InspectionA, true);
                session.Tick(17); session.Acknowledge(); session.ReduceMissionLoad(); session.Tick(.12);
                if (step is 1 or 2) session.SubmitObjective(ObjectiveTrigger.ExplainForecast, false);
                session.SubmitObjective(ObjectiveTrigger.ExplainForecast, true);
                session.Finish(); session.Analyze();
                outcome.attempt_id = session.Id;
                outcome.simulated_seconds = session.Reading.seconds;
                outcome.recommended_repeat_completed = step == 4 && next.condition == "B" && outcome.attempt_id != null;
                outcome.completed = session.Result.completed;
                outcome.initial_errors = session.Result.initialErrors;
                outcome.corrections = session.Result.corrections;
                outcome.hints = session.Result.hints;
                outcome.critical = session.Result.criticalSafety;
            }
            Array.Resize(ref next.outcomes, ++next.completed_stages);
            next.outcomes[^1] = outcome;
            Save(root, next);
            return next;
        }

        public static void Save(string root, ExperimentCheckpoint state) =>
            ResearchArtifacts.Write(root, "checkpoint.json", JsonUtility.ToJson(state, true));
    }

    public static class ResearchArtifacts
    {
        public static string ReadBounded(string path) =>
            new UTF8Encoding(false, true).GetString(ReadBoundedBytes(path)).TrimStart('\uFEFF');

        public static byte[] ReadBoundedBytes(string path)
        {
            using var input = File.OpenRead(path);
            if (input.Length > ValidationDataset.LimitBytes) throw new InvalidDataException("Файл превышает 8 МиБ.");
            using var stream = new MemoryStream();
            byte[] buffer = new byte[8192];
            int count;
            while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (stream.Length + count > ValidationDataset.LimitBytes) throw new InvalidDataException("Файл превышает 8 МиБ.");
                stream.Write(buffer, 0, count);
            }
            return stream.ToArray();
        }

        public static void Create(string root, string filename, string content) => Store(root, filename, content, false);

        public static void Write(string root, string filename, string content) => Store(root, filename, content, true);

        static void Store(string root, string filename, string content, bool replace)
        {
            Directory.CreateDirectory(root);
            string staging = Path.Combine(root, Guid.NewGuid().ToString("N") + ".tmp");
            string target = Path.Combine(root, filename);
            try
            {
                File.WriteAllText(staging, content, new UTF8Encoding(false));
                if (replace && File.Exists(target)) File.Replace(staging, target, null);
                else File.Move(staging, target);
            }
            finally { if (File.Exists(staging)) File.Delete(staging); }
        }
    }
}
