using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        internal static string ValidationRootOverride;
        string ValidationRoot => ValidationRootOverride ?? Path.Combine(Application.persistentDataPath, "Validation");
        ValidationResult[] validationResults;
        SensitivityResult[] sensitivityResults;
        ValidationDataset calibrationDataset, verificationDataset;
        ExperimentCheckpoint experiment;
        string validationMessage;
        int validationTab, validationIndex;
        static readonly Lazy<string> stampedRevision = new(() => Resources.Load<TextAsset>("ResearchBuildRevision")?.text.Trim() ?? "unrecorded-editor");
        static string BuildRevision => stampedRevision.Value;

        void BenchmarkValidation()
        {
            const int count = 10000;
            var csv = new System.Text.StringBuilder(ValidationDataset.CsvHeader + "\n");
            for (int i = 0; i < count; i++) csv.Append("s-").Append(i).Append(',').Append(i).Append(",15,2,20\n");
            byte[] data = System.Text.Encoding.UTF8.GetBytes(csv.ToString());
            string manifest = JsonUtility.ToJson(new DatasetManifest
            {
                id = "qa-benchmark", format_version = ValidationDataset.Format, source = "synthetic",
                provenance = "qa", conditions = "constant fixture", units = ValidationDataset.Units,
                purpose = "verification", permission = "fixture", missing_policy = "reject",
                frequency_hz = 1, sha256 = ValidationDataset.Hash(data), synthetic = true
            });
            ValidationDataset imported = null;
            ValidationResult metrics = null;
            string root = Path.Combine(ValidationRoot, "QA");
            GC.Collect();
            long memory = GC.GetTotalMemory(true);
            Measure("import", () => imported = ValidationDataset.Import(manifest, data, ".csv"));
            long retained = GC.GetTotalMemory(true) - memory;
            var series = imported.Observations.Select(r => (r.seconds, r.voltage_v)).ToArray();
            Measure("metrics", () => metrics = ResearchValidation.Compare("qa", "fixture", series, series,
                "V", 0, null, BuildRevision, "synthetic", "constant"));
            Measure("sensitivity", () => SkillSensitivity.Demonstration());
            var graph = Rect(canvas.transform, "Проверка графика", 0, 0, 1440, 900);
            Measure("graph-elements", () =>
            {
                page = graph;
                DrawResiduals(metrics.residuals);
                foreach (Transform child in graph) Destroy(child.gameObject);
            });
            Measure("export", () => ResearchArtifacts.Write(root, "benchmark-validation.json", JsonUtility.ToJson(metrics)));
            Debug.Log($"QA VALIDATION fixtureRows={count} retainedManagedBytes={retained}");
            Application.Quit();

            static void Measure(string name, Action action)
            {
                action();
                var elapsed = new double[5];
                for (int i = 0; i < elapsed.Length; i++)
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    action();
                    elapsed[i] = clock.Elapsed.TotalMilliseconds;
                }
                Debug.Log($"QA VALIDATION {name} mean={elapsed.Average():F3} min={elapsed.Min():F3} max={elapsed.Max():F3} ms");
            }
        }

        void OpenValidation() { validationTab = 0; ShowValidation(); }

        void ShowValidation()
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Исследовательский центр", 62, 40, 1300, 75, 49, Color.white, true);
            Label($"Протокол {ResearchValidation.Protocol}  ·  Учебная симуляция", 65, 119, 1300, 39, 20, Accent);
            string[] tabs = { "Обзор", "Модели", "Наборы данных", "Чувствительность", "Эксперимент" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                Action(tabs[i], 65 + i * 262, 170, 249, () => { validationTab = index; validationIndex = 0; validationMessage = null; ShowValidation(); },
                    validationTab == i).GetComponentInChildren<Text>().fontSize = 17;
            }
            Plate(65, 239, 1298, 504, Surface);
            Action("К лаборатории", 65, 804, 315, ShowResearch);
            Action("В меню", 394, 804, 264, () => ShowMenu(false));
            switch (validationTab)
            {
                case 1: DrawModelValidation(); break;
                case 2: DrawDatasetValidation(); break;
                case 3: DrawSensitivity(); break;
                case 4: DrawExperiment(); break;
                case 5: DrawValidationReport(); break;
                default: DrawValidationOverview(); break;
            }
            if (!string.IsNullOrEmpty(validationMessage))
                Label(validationMessage, 69, 748, 1290, 49, 18, Accent);
        }

        void DrawValidationOverview()
        {
            Label("Верификация учебных моделей", 93, 266, 1210, 65, 34, Color.white, true);
            Label($"{TrainingFlightModel.Version}   ·   {EnergyBattery.ModelVersion}   ·   constant-load-1", 93, 342, 1210, 45, 21, Accent);
            Label("Проверяйте свойства моделей на известных входах, импортируйте собственные наборы и изучайте устойчивость оценки навыков.",
                93, 396, 1160, 99, 27, Muted);
            Label("Независимые измерения  ·  NOT RUN\nЭксперимент с участниками  ·  NOT RUN\nГарнитура и физический ввод  ·  NOT RUN / Hardware required",
                93, 506, 1170, 145, 24, WarningColor);
            Action("Сопоставить попытки", 934, 674, 366, () => { dashboardTab = 3; OpenDashboard(); });
            Action("Сводка и экспорт", 678, 804, 328, () => { validationTab = 5; ShowValidation(); }, true);
            Action("Контроль исследования", 1025, 804, 338, () => ShowControlCenter(0));
        }

        void DrawModelValidation()
        {
            Action("Запустить модельные проверки", 93, 268, 500, () =>
            {
                validationResults = ResearchValidation.Run(BuildRevision);
                validationIndex = 0;
                ShowValidation();
            }, true);
            if (validationResults == null)
            { Label("NOT RUN · нажмите «Запустить модельные проверки».", 94, 363, 1200, 70, 27, WarningColor); return; }
            var item = validationResults[validationIndex];
            Label($"{item.id}  ·  {item.status}", 93, 341, 1220, 52, 29, StatusColor(item.status), true);
            string detail = item.residuals == null ?
                $"Ожидалось {item.expected:G6} · Факт {item.actual:G6} · Отклонение {item.deviation:G6}" :
                $"MAE {item.mae:F4} · RMSE {item.rmse:F4} · Bias {item.bias:F4} · Максимум {item.max_absolute_error:F4}";
            if (item.matched > 0) Label(detail + " " + item.units, 93, 400, 1220, 46, 22, Color.white);
            Label($"{item.model} · Пар {item.matched} · Исключено {item.excluded}\n{item.parameters}\n{item.limitation}",
                93, 461, 1210, 111, 21, Muted);
            if (item.residuals?.Length > 0) DrawResiduals(item.residuals);
            Action($"Следующая проверка · {validationIndex + 1}/{validationResults.Length}", 895, 665, 420,
                () => { validationIndex = (validationIndex + 1) % validationResults.Length; ShowValidation(); });
            Action("Сводка и экспорт", 678, 804, 376, () => { validationTab = 5; ShowValidation(); });
        }

        void DrawResiduals(double[] values)
        {
            var samples = values.Take(80).ToArray();
            double extent = Math.Max(1e-10, samples.Max(Math.Abs));
            Plate(96, 619, 740, 2, Muted);
            for (int i = 0; i < samples.Length; i++)
            {
                int h = Math.Max(2, (int)(47 * Math.Abs(samples[i]) / extent));
                Plate(101 + i * (729 / samples.Length), samples[i] >= 0 ? 619 - h : 621, Math.Max(2, 620 / samples.Length), h, Accent);
            }
            Label("Отклонение по сопоставленным отсчётам", 95, 678, 770, 36, 16, Muted);
        }

        void DrawDatasetValidation()
        {
            Label("Наборы данных", 93, 266, 1210, 58, 34, Color.white, true);
            Label("Проверяются единицы, манифест, контрольная сумма, время и идентификаторы.\nСинтетический пример показывает путь импорта и расчёт метрик.",
                93, 333, 1190, 100, 25, Muted);
            Action("Импортировать синтетический пример", 93, 441, 576, () => RunValidationAction(() =>
            {
                var files = Resources.LoadAll<TextAsset>("Validation");
                verificationDataset = ValidationDataset.Import(files.Single(f => f.name == "SyntheticManifest").text,
                    files.Single(f => f.name == "SyntheticMeasurements").bytes, ".csv");
                calibrationDataset = null;
                validationMessage = "Импорт завершён. Источник явно помечен synthetic.";
            }), true);
            Action("Импортировать локальные выборки", 693, 441, 624, () => RunValidationAction(ImportLocal));
            Label(Path.Combine(ValidationRoot, "Inbox"), 93, 509, 1190, 50, 17, Muted);
            if (verificationDataset == null)
            { Label("Проверочная выборка отсутствует · NOT RUN", 93, 570, 1190, 55, 24, WarningColor); return; }
            var data = verificationDataset.Manifest;
            Label($"{data.id}  ·  {(data.data_class?.ToUpperInvariant() ?? (data.synthetic ? "SYNTHETIC" : "Источник measurements-1"))}  ·  Отсчётов {verificationDataset.Observations.Count}  ·  {data.frequency_hz:G} Гц\n" +
                $"Калибровка: {calibrationDataset?.Observations.Count.ToString() ?? "нет"}  ·  {data.units}\nSHA-256 {data.sha256}",
                93, 564, 1208, 112, 21, Color.white);
            if (data.synthetic && data.data_class != "qa") Action("Рассчитать отклонения примера", 93, 678, 576, () => RunValidationAction(CompareDemo));
            else if (data.data_class == "validation") Action("Сопоставить по утверждённому плану", 93, 678, 576, () => RunValidationAction(CompareLocal));
        }

        void ImportLocal()
        {
            string inbox = Path.Combine(ValidationRoot, "Inbox");
            var a = Read("calibration");
            var b = Read("verification");
            ValidationDataset.CheckSplit(a, b);
            calibrationDataset = a;
            verificationDataset = b;
            validationMessage = "Импортированы непересекающиеся выборки.";

            ValidationDataset Read(string name)
            {
                string csv = Path.Combine(inbox, name + ".csv");
                string json = Path.Combine(inbox, name + ".json");
                if (File.Exists(csv) == File.Exists(json)) throw new DatasetException("Для каждой выборки нужен один CSV или JSON.");
                return ValidationDataset.Load(Path.Combine(inbox, name + ".manifest.json"), File.Exists(csv) ? csv : json);
            }
        }

        void CompareLocal()
        {
            string planPath = Path.Combine(ValidationRoot, "Inbox", "verification.plan.json");
            var file = new FileInfo(planPath);
            if (!file.Exists || file.Length > 65536) throw new DatasetException("План отсутствует или превышает 64 КиБ.");
            var snapshot = TryProtocol();
            byte[] planBytes = ResearchArtifacts.ReadBoundedBytes(planPath);
            if (planBytes.Length > 65536) throw new DatasetException("План превышает 64 КиБ.");
            string planText = new System.Text.UTF8Encoding(false, true).GetString(planBytes).TrimStart('\uFEFF');
            var planDigest = ValidationDataset.Hash(planBytes);
            if (!ProtocolRegistry.AcceptsPlan(snapshot, planDigest))
                throw new DatasetException("Требуется зафиксированный утверждённый протокол и совпадающий SHA-256 плана.");
            if (calibrationDataset?.Manifest.data_class != "calibration" || verificationDataset?.Manifest.data_class != "validation")
                throw new DatasetException("Нужны калибровочная и проверочная выборки measurements-2.");
            var plan = JsonUtility.FromJson<VerificationPlan>(planText);
            var results = ResearchValidation.CompareIndependent(plan, verificationDataset, BuildRevision);
            validationResults ??= ResearchValidation.Run(BuildRevision);
            validationResults = validationResults.Where(r => !r.id.StartsWith("independent-", StringComparison.Ordinal))
                .Concat(results).ToArray();
            validationTab = 1;
            validationIndex = validationResults.Length - results.Length;
        }

        void CompareDemo()
        {
            var energy = EnergyComparison.Run(BatteryKind.Demo, BatteryKind.Energy, EnergyParameters.Default, 80, 20, LoadProfile.Medium, 10);
            var dataset = verificationDataset;
            var report = ResearchValidation.Compare("synthetic-import-voltage", energy.candidateVersion,
                energy.candidate.Select(r => (r.seconds, r.volts)), dataset.Observations.Select(r => (r.seconds, r.voltage_v)),
                "V", 0, null, BuildRevision, "synthetic", dataset.Manifest.conditions, dataset.Manifest.sha256);
            validationResults ??= ResearchValidation.Run(BuildRevision);
            validationResults = validationResults.Where(r => r.id != report.id).Append(report).ToArray();
            validationTab = 1;
            validationIndex = validationResults.Length - 1;
        }

        void DrawSensitivity()
        {
            Action("Рассчитать чувствительность", 93, 268, 502, () => { sensitivityResults = SkillSensitivity.Demonstration(); ShowValidation(); }, true);
            Label("sensitivity-1  ·  SYNTHETIC  ·  Проверка методики adaptive-1", 93, 335, 1210, 49, 23, Accent);
            if (sensitivityResults == null) return;
            Label("Профиль                          Целей / попыток       База / диапазон             Смена категории", 93, 397, 1210, 42, 20, Muted);
            int y = 449;
            foreach (var row in sensitivityResults)
            {
                Label(row.id, 93, y, 381, 48, 23, Color.white);
                Label($"{row.observations} / {row.independent_attempts}", 472, y, 210, 48, 21, Color.white);
                Label($"{row.baseline_score:F0}  /  {row.min_score:F0}–{row.max_score:F0}", 690, y, 256, 48, 21, Accent);
                Label($"{row.changed}/{row.configurations}  ·  {row.baseline_category}", 957, y, 360, 48, 19, Muted);
                y += 59;
            }
            Label("Итоги сетки показывают чувствительность синтетических примеров.", 93, 689, 1210, 37, 17, Muted);
        }

        void DrawExperiment()
        {
            Label("Экспериментальный протокол", 93, 266, 1220, 59, 34, Color.white, true);
            Label("А · стандартная инструкция     B · разбор по наблюдениям\nОдинаковая конфигурация исходной и контрольной проверок.",
                93, 330, 1220, 85, 23, Muted);
            Label("Исследование с участниками заблокировано до утверждения протокола.", 93, 426, 1200, 51, 22, WarningColor);
            if (!InputModeManager.IsQa)
            { Label("Синтетическая демонстрация доступна с аргументом --qa.", 93, 512, 1200, 62, 24, Accent); return; }
            string root = Path.Combine(ValidationRoot, "Demonstration");
            if (experiment == null)
            {
                Action("Открыть синтетическую демонстрацию", 93, 503, 586, () => RunValidationAction(() =>
                {
                    experiment = ResearchExperiment.Load(root) ?? ResearchExperiment.Create();
                    ResearchExperiment.Save(root, experiment);
                }), true);
                return;
            }
            int step = experiment.completed_stages;
            Label($"{experiment.protocol} · SYNTHETIC · Условие {experiment.condition} · Этапов {step}/{ResearchExperiment.Stages.Length}",
                93, 490, 1210, 50, 22, Accent);
            if (step > 0)
                Label(experiment.outcomes[^1].feedback ?? experiment.outcomes[^1].stage, 93, 550, 1220, 63, 21, Muted);
            if (step < ResearchExperiment.Stages.Length)
                Action(ResearchExperiment.Stages[step], 93, 642, 600,
                    () => RunValidationAction(() => experiment = ResearchExperiment.Advance(root, experiment)), true);
            else Action("Сводка и экспорт", 93, 642, 600, () => { validationTab = 5; ShowValidation(); }, true);
        }

        [Serializable]
        sealed class ResearchReport
        {
            public string schema = "research-validation-1", protocol = ResearchValidation.Protocol, git_commit;
            public bool statistics_eligible, synthetic = true;
            public ValidationResult[] models;
            public SensitivityResult[] sensitivity;
            public DatasetManifest calibration, verification;
            public ExperimentCheckpoint demonstration;
        }

        void DrawValidationReport()
        {
            Label("Научный отчёт", 93, 266, 1210, 60, 34, Color.white, true);
            var checks = validationResults ?? Array.Empty<ValidationResult>();
            Label($"PASS {checks.Count(r => r.status == ResearchValidation.Pass)}     FAIL {checks.Count(r => r.status == ResearchValidation.Fail)}     " +
                $"NOT RUN {checks.Count(r => r.status == ResearchValidation.NotRun)}\n" +
                $"Наборы: {verificationDataset?.Manifest.id ?? "нет"}  ·  Профилей чувствительности: {sensitivityResults?.Length ?? 0}",
                93, 342, 1220, 129, 25, Accent);
            Label("Эмпирическая проверка · NOT RUN\nПедагогическая эффективность · NOT RUN\nОтчёт содержит численные проверки и происхождение данных.",
                93, 479, 1210, 131, 23, Muted);
            Action("Экспортировать отчёт JSON", 93, 660, 535, () => RunValidationAction(() =>
            {
                string folder = Path.Combine(ValidationRoot, "Exports");
                string name = "validation-" + Guid.NewGuid().ToString("N") + ".json";
                var report = new ResearchReport { git_commit = BuildRevision, models = validationResults, sensitivity = sensitivityResults,
                    calibration = calibrationDataset?.Manifest, verification = verificationDataset?.Manifest, demonstration = experiment };
                ResearchArtifacts.Write(folder, name, JsonUtility.ToJson(report, true));
                validationMessage = Path.Combine(folder, name);
            }), true);
        }

        void RunValidationAction(Action action)
        {
            try { action(); }
            catch (Exception e) when (e is DatasetException or IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            { validationMessage = "Операция отклонена · " + e.Message; }
            ShowValidation();
        }

        static Color StatusColor(string status) => status == ResearchValidation.Pass ? new Color(.40f, .85f, .66f) :
            status == ResearchValidation.Fail ? new Color(1f, .42f, .42f) : WarningColor;
    }
}
