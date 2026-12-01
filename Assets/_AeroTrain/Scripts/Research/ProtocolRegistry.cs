using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AeroTrain
{
    [Serializable]
    public sealed class ProtocolManifest
    {
        public string id, version, created_utc, purpose, hypothesis, primary, secondary, inclusion, exclusion,
            missing, analysis, models, scenario, hardware, application, rubric, plan_sha256, forecast_sha256;
        public string Key => id + "-" + version;
    }

    public sealed class ProtocolSnapshot
    {
        readonly string manifestJson;
        public ProtocolManifest Manifest => JsonUtility.FromJson<ProtocolManifest>(manifestJson);
        public string Digest { get; }
        public string Status { get; }
        internal ProtocolSnapshot(ProtocolManifest manifest, string digest, string status)
        { manifestJson = JsonUtility.ToJson(manifest); Digest = digest; Status = status; }
    }

    public static class ProtocolRegistry
    {
        public const string Draft = "DRAFT", Review = "REVIEW REQUIRED", Approved = "APPROVED",
            Locked = "LOCKED", Active = "ACTIVE", Completed = "COMPLETED", Archived = "ARCHIVED";
        public const string DefaultKey = "adaptive-pilot-1.0";

        // Compiled trust root. An approved release must add independently reviewed records.
        // A local JSON field or checksum carries no authority.
        static readonly (string digest, string reference, string ethics, string hardware, string plan, string forecast)[] TrustedApprovals =
            Array.Empty<(string, string, string, string, string, string)>();

        public static ProtocolManifest Template(string version = "1.0") => new()
        {
            id = "adaptive-pilot", version = version, created_utc = DateTime.UtcNow.ToString("O"),
            purpose = "Оценить осуществимость контролируемого пилота.",
            hypothesis = "В контрольной попытке после адаптивной обратной связи повторных ошибок меньше.",
            primary = "Повторённые исходные ошибки / сопоставимые проверенные цели с исходной ошибкой",
            secondary = "Завершение, полнота журналов, время, отклонения, переносимость",
            inclusion = "Согласованный режим и начальная проверка", exclusion = "QA, synthetic, несовместимые версии",
            missing = "Нулевой знаменатель означает отсутствие исхода",
            analysis = "Единица анализа — участник, страты по конфигурации и режиму ввода",
            models = TrainingFlightModel.Version + " / " + EnergyBattery.ModelVersion + " / constant-load-1",
            scenario = "industrial-visibility / morning-fog", hardware = "Физический ввод выбранного режима",
            application = Application.version, rubric = ScenarioResult.AdaptiveVersion
        };

        public static ProtocolSnapshot Read(string root, string key)
        {
            string basePath = At(root, key);
            bool frozen = File.Exists(basePath + ".review.json");
            string content = ResearchArtifacts.ReadBounded(basePath + (frozen ? ".review.json" : ".draft.json"));
            var manifest = JsonUtility.FromJson<ProtocolManifest>(content);
            if (manifest == null || manifest.Key != key) throw new InvalidDataException("Ключ протокола не совпадает.");
            string digest = ValidationDataset.Hash(Encoding.UTF8.GetBytes(content));
            if (frozen && !string.Equals(digest, ResearchArtifacts.ReadBounded(basePath + ".submitted"), StringComparison.Ordinal))
                throw new InvalidDataException("Изменён снимок протокола.");
            string status = !frozen ? Draft : TrustedApprovals.Any(a => a.digest == digest) ? Approved : Review;
            if (status == Approved && File.Exists(basePath + ".status"))
            {
                status = ResearchArtifacts.ReadBounded(basePath + ".status");
                if (status is not (Locked or Active or Completed or Archived)) throw new InvalidDataException("Недопустимое состояние.");
            }
            else if (status == Review && File.Exists(basePath + ".archived")) status = Archived;
            return new ProtocolSnapshot(manifest, digest, status);
        }

        public static void SaveDraft(string root, ProtocolManifest manifest)
        {
            string file = At(root, manifest.Key);
            if (File.Exists(file + ".submitted") || File.Exists(file + ".review.json"))
                throw new InvalidOperationException("Зафиксированный снимок требует новой версии.");
            ResearchArtifacts.Write(root, manifest.Key + ".draft.json", JsonUtility.ToJson(manifest, true));
        }

        public static ProtocolSnapshot Submit(string root, string key)
        {
            var draft = Read(root, key);
            if (draft.Status != Draft) throw new InvalidOperationException("Отправить можно только черновик.");
            string file = At(root, key);
            string content = ResearchArtifacts.ReadBounded(file + ".draft.json");
            string digest = ValidationDataset.Hash(Encoding.UTF8.GetBytes(content));
            if (!File.Exists(file + ".submitted")) ResearchArtifacts.Create(root, key + ".submitted", digest);
            if (ResearchArtifacts.ReadBounded(file + ".submitted") != digest)
                throw new InvalidDataException("Черновик изменён после начала фиксации.");
            ResearchArtifacts.Create(root, key + ".review.json", content);
            return Read(root, key);
        }

        public static ProtocolSnapshot Transition(string root, string key, string next)
        {
            var current = Read(root, key);
            if (current.Status == Review && next == Archived)
                ResearchArtifacts.Create(root, key + ".archived", current.Digest);
            else if ((current.Status, next) is (Approved, Locked) or (Locked, Active) or (Active, Completed) or (Completed, Archived))
            {
                if (next == Active) throw new InvalidOperationException("Нужен авторизованный канал набора участников.");
                ResearchArtifacts.Write(root, key + ".status", next);
            }
            else throw new InvalidOperationException("Переход требует решения уполномоченного исследователя.");
            return Read(root, key);
        }

        public static string[] Readiness(ProtocolSnapshot snapshot, string mode)
        {
            var reasons = new System.Collections.Generic.List<string>();
            var approval = TrustedApprovals.FirstOrDefault(a => a.digest == snapshot?.Digest);
            if (snapshot == null || string.IsNullOrWhiteSpace(approval.reference)) reasons.Add("Утвердите конкретный снимок протокола.");
            if (string.IsNullOrWhiteSpace(approval.ethics)) reasons.Add("Зафиксируйте этическое решение и разрешения.");
            if (snapshot?.Manifest.application != Application.version || snapshot.Manifest.rubric != ScenarioResult.AdaptiveVersion)
                reasons.Add("Зафиксируйте версию приложения и рубрики.");
            if (string.IsNullOrWhiteSpace(approval.plan) || snapshot?.Manifest.plan_sha256 != approval.plan)
                reasons.Add("Утвердите критерии до открытия проверочной выборки.");
            if (approval.hardware != mode) reasons.Add("Выполните физическую проверку выбранного режима.");
            reasons.Add("Нужен утверждённый канал согласия и независимого назначения.");
            return reasons.ToArray();
        }

        public static bool AcceptsPlan(ProtocolSnapshot snapshot, string plan) =>
            snapshot != null && snapshot.Status is (Locked or Active) && snapshot.Manifest.plan_sha256 == plan &&
            TrustedApprovals.Any(record => record.digest == snapshot.Digest && record.plan == plan);

        public static bool AcceptsForecast(ProtocolSnapshot snapshot, string digest) =>
            snapshot != null && snapshot.Status is (Locked or Active) && snapshot.Manifest.forecast_sha256 == digest &&
            TrustedApprovals.Any(record => record.digest == snapshot.Digest && record.forecast == digest);

        static string At(string root, string key)
        {
            if (!Regex.IsMatch(key ?? "", @"\A[a-z0-9][a-z0-9.-]{0,63}\z") || key.Contains(".."))
                throw new ArgumentException("Некорректный ключ протокола.");
            return Path.Combine(root, key);
        }
    }
}
