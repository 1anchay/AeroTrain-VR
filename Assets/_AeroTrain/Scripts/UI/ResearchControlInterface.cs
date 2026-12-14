using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        string protocolKey = ProtocolRegistry.DefaultKey, controlStatus;
        ExpertAttempt expertAttempt;
        ExpertAssessment expertForm = new();
        int expertPage;
        EvidenceSummary evidenceDetail;
        ValidationResult forecastResult;
        SensitivityResult[] researchSensitivity;
        string ProtocolRoot => Path.Combine(ValidationRoot, "Protocols");

        ProtocolSnapshot TryProtocol()
        {
            try { return ProtocolRegistry.Read(ProtocolRoot, protocolKey); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        void ShowControlCenter(int section)
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Контроль исследования", 65, 45, 1300, 72, 49, Color.white, true);
            string[] sections = { "Готовность", "Протоколы", "Доказательства навыков", "Эксперт",
                "Пилот A/B", "Целостность данных", "Аппаратный статус", "Сводка доказательств" };
            for (int i = 0; i < sections.Length; i++)
            {
                int index = i;
                Action(sections[i], 65 + i % 4 * 326, 131 + i / 4 * 56, 309, () =>
                { controlStatus = null; ShowControlCenter(index); }, section == i).GetComponentInChildren<Text>().fontSize = 18;
            }
            Plate(65, 258, 1298, 520, Surface);
            Action("К исследовательскому центру", 65, 807, 449, OpenValidation);
            Action("К панели обучаемого", 533, 807, 398, OpenDashboard);
            if (!string.IsNullOrEmpty(controlStatus)) Label(controlStatus, 95, 724, 1230, 44, 17, Accent);
            try
            {
                switch (section)
                {
                    case 1: DrawProtocols(); break;
                    case 2: DrawEvidence(); break;
                    case 3: DrawExpert(); break;
                    case 4: DrawPilot(); break;
                    case 5: DrawIntegrity(); break;
                    case 6: DrawHardware(); break;
                    case 7: DrawEvidenceReport(); break;
                    default: DrawReadiness(); break;
                }
            }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
            { Label(e.Message, 94, 400, 1200, 70, 23, WarningColor); }
        }

        void SectionTitle(string title, string detail)
        {
            Label(title, 94, 278, 1225, 58, 32, Color.white, true);
            Label(detail, 94, 348, 1210, 76, 22, Muted);
        }

        void DrawReadiness()
        {
            string mode = InputModeManager.Active == OperatorMode.Vr ? "vr" : "desktop";
            SectionTitle("Реальный эксперимент · BLOCKED", "Исследовательский режим участников закрыт в этой сборке.");
            Label(string.Join("\n", ProtocolRegistry.Readiness(TryProtocol(), mode)), 94, 436, 1200, 188, 23, WarningColor);
            Action("К реестру", 94, 656, 422, () => ShowControlCenter(1), true);
            Action("Запустить участников", 537, 656, 423, null);
        }

        void DrawProtocols()
        {
            var item = TryProtocol();
            SectionTitle("Реестр протоколов", "Каждый отправленный снимок получает собственный SHA-256. Решение об утверждении вносит ответственный исследователь.");
            if (item == null)
                Action("Создать черновик", 94, 534, 456,
                    () => ControlAction(1, () => ProtocolRegistry.SaveDraft(ProtocolRoot, ProtocolRegistry.Template())), true);
            else
            {
                Label($"{item.Manifest.Key}  ·  {item.Status}\n{item.Manifest.primary}\nSHA-256 {item.Digest}",
                    94, 431, 1210, 133, 21, Accent);
                if (item.Status == ProtocolRegistry.Draft)
                    Action("Зафиксировать для рассмотрения", 94, 598, 463,
                        () => ControlAction(1, () => ProtocolRegistry.Submit(ProtocolRoot, protocolKey)), true);
                if (item.Status == ProtocolRegistry.Review)
                    Action("Архивировать", 573, 598, 309,
                        () => ControlAction(1, () => ProtocolRegistry.Transition(ProtocolRoot, protocolKey, ProtocolRegistry.Archived)));
                Action("Новая версия черновика", 902, 598, 415, () => ControlAction(1, () =>
                {
                    int version = 1;
                    ProtocolManifest draft;
                    do { draft = ProtocolRegistry.Template("1." + version++); }
                    while (File.Exists(Path.Combine(ProtocolRoot, draft.Key + ".draft.json")));
                    ProtocolRegistry.SaveDraft(ProtocolRoot, draft);
                    protocolKey = draft.Key;
                }));
            }
            var keys = Directory.Exists(ProtocolRoot) ? Directory.GetFiles(ProtocolRoot, "*.draft.json").OrderBy(f => f, StringComparer.Ordinal).ToArray() : Array.Empty<string>();
            if (keys.Length > 1)
                Action("Следующая версия", 94, 663, 463, () =>
                {
                    int i = Array.FindIndex(keys, f => Path.GetFileName(f) == protocolKey + ".draft.json");
                    protocolKey = Path.GetFileName(keys[(i + 1) % keys.Length]).Replace(".draft.json", "");
                    ShowControlCenter(1);
                });
        }

        void DrawEvidence()
        {
            SectionTitle("Достаточность доказательств", "Экспериментальная оценка действует параллельно с adaptive-1. День занятия служит прокси и не считается независимой экспертной проверкой.");
            if (evidenceDetail == null)
            {
                Action("К карте навыков", 94, 618, 495, () => { dashboardTab = 1; OpenDashboard(); }, true);
                researchSensitivity ??= SkillSensitivity.Demonstration();
                Label(string.Join("\n", researchSensitivity.Select(r => $"{r.id}  ·  устойчивость {(1d - (double)r.changed/r.configurations):P0}")),
                    94, 451, 1150, 142, 21, Accent);
                return;
            }
            var e = evidenceDetail;
            Label($"{e.state}  ·  adaptive-1 {e.adaptiveScore?.ToString("F0") ?? "—"}\n" +
                $"Целей {e.goals} · Попыток {e.attempts} · Дней занятий {e.lessons} · Сценариев {e.scenarios} · Сопоставимых попыток {e.comparable}\n" +
                $"Исправлений {e.corrections} · Критическое нарушение {(e.critical ? "да" : "нет")} · Источников без даты {e.missing}\n" +
                $"Диапазон {e.sensitivity.min_score:F0}–{e.sensitivity.max_score:F0} · Сохранение категории {e.Stability:P1}",
                94, 433, 1200, 133, 21, Accent);
            Label(e.sources.Length == 0 ? "Нужна сопоставимая попытка." : "Первые источники: " + string.Join(", ", e.sources.Take(2)),
                94, 579, 1200, 55, 19, Muted);
            Action("К карте навыков", 94, 650, 438, () => { dashboardTab = 1; OpenDashboard(); });
        }

        void DrawExpert()
        {
            SectionTitle("Рабочее место эксперта", "Поместите копии отчётов в Validation/ExpertInbox. Интерфейс показывает псевдоним и хронологию действий.");
            if (expertAttempt == null)
            {
                Action("Открыть очередь", 94, 546, 420, () => ControlAction(3, () => LoadExpert(0)), true);
                return;
            }
            var e = expertAttempt;
            Label($"{e.Alias}  ·  Событий {e.Timeline.Length}", 94, 423, 560, 42, 20, Accent);
            Label(string.Join("\n", e.Timeline.Skip(expertPage * 4).Take(4).Select(t => $"{t.seconds:F1} с  {EventLabel(t.action)}")),
                94, 465, 568, 110, 17, Muted);
            Action("Следующие события", 94, 582, 265, () =>
            { expertPage = (expertPage + 1) % Math.Max(1, (e.Timeline.Length + 3) / 4); ShowControlCenter(3); });
            Action("Воспроизвести", 367, 582, 255, () => ControlAction(3, () =>
            {
                var result = ScenarioReplay.Verify(e.Source);
                expertForm.replay_opened = expertForm.possible_unblinding = true;
                controlStatus = result.matches ? "Команды воспроизведены. Отмечена возможность раскрытия условия." : "Команды расходятся с отчётом.";
            }));
            Action("Следующая попытка", 94, 646, 528, () => ControlAction(3, () => LoadExpert(1)));
            ReviewInput("Код эксперта", expertForm.expert, 672, 420, v => expertForm.expert = v);
            ReviewInput("Обоснование", expertForm.rationale, 672, 477, v => expertForm.rationale = v);
            Action(SkillName((OperatorSkill)expertForm.skill), 672, 534, 621,
                () => { expertForm.skill = (expertForm.skill + 1) % 10; ShowControlCenter(3); });
            Action(expertForm.cannot_rate ? "Не оценивается" : $"Оценка {expertForm.rating}/3", 672, 590, 260, () =>
            {
                if (expertForm.cannot_rate) { expertForm.cannot_rate = false; expertForm.rating = 0; }
                else if (expertForm.rating == 3) expertForm.cannot_rate = true;
                else expertForm.rating++;
                ShowControlCenter(3);
            });
            Action($"Неопределённость {expertForm.uncertainty}/2", 945, 590, 348,
                () => { expertForm.uncertainty = (expertForm.uncertainty + 1) % 3; ShowControlCenter(3); });
            Action("Сохранить разметку", 672, 646, 621, () => ControlAction(3, () =>
            {
                string previous = ExpertReview.Export(Path.Combine(ValidationRoot, "ExpertReviews"), e, expertForm);
                expertForm.previous = previous;
                controlStatus = "Записана новая неизменяемая версия · " + previous;
            }), true);
        }

        void ReviewInput(string hint, string value, int x, int y, Action<string> save)
        {
            var rect = Rect(page, hint, x, y, 621, 46);
            rect.gameObject.AddComponent<Image>().color = Ink;
            var field = rect.gameObject.AddComponent<InputField>();
            var text = Label("", x + 11, y, 600, 46, 18, Color.white);
            text.transform.SetParent(rect, true);
            var placeholder = Label(hint, x + 11, y, 600, 46, 18, Muted);
            placeholder.transform.SetParent(rect, true);
            field.textComponent = text; field.placeholder = placeholder; field.text = value ?? "";
            field.characterLimit = hint == "Код эксперта" ? 32 : 1500;
            field.onValueChanged.AddListener(v => save(v));
        }

        int expertIndex = -1;
        void LoadExpert(int shift)
        {
            string path = Path.Combine(ValidationRoot, "ExpertInbox");
            var items = Directory.Exists(path) ? Directory.GetFiles(path, "*.json").OrderBy(f => f, StringComparer.Ordinal).ToArray() : Array.Empty<string>();
            if (items.Length == 0) throw new IOException("Очередь пуста. Используйте отдельные копии учебных отчётов.");
            if (items.Length > 100) throw new InvalidDataException("Для одного прохода используйте до 100 попыток.");
            var queue = items.Select(ExpertReview.Load).ToArray();
            if (queue.GroupBy(a => a.Source.experimentId, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() != 1))
                throw new InvalidDataException("Дубли UUID попыток в очереди.");
            int nextIndex = (expertIndex < 0 ? 0 : expertIndex + shift) % queue.Length;
            expertAttempt = queue[nextIndex];
            expertIndex = nextIndex;
            expertForm = new ExpertAssessment { expert = expertForm.expert };
            expertPage = 0;
        }

        void DrawPilot()
        {
            SectionTitle("Пилот A/B · BLOCKED", "Участники ожидают согласования протокола, подтверждения аппаратного режима и независимого распределения.");
            Label("Синтетический маршрут даёт проверить восстановление между этапами, регистрацию вмешательства и экспорт.", 94, 447, 1190, 91, 23, Accent);
            Action("К синтетической демонстрации", 94, 628, 524, () => { validationTab = 4; ShowValidation(); }, true);
        }

        [Serializable] sealed class ForecastRows { public ForecastObservation[] observations; }

        void DrawIntegrity()
        {
            SectionTitle("Целостность данных", "SHA-256, уникальные ID и проверка пересечения исходных сессий. Действует ограничение размера исходного файла.");
            Action("Открыть импорт наборов", 94, 438, 555, () => { validationTab = 2; ShowValidation(); }, true);
            Action("Проверить исторические прогнозы", 671, 438, 649, () => ControlAction(5, () =>
            {
                string file = Path.Combine(ValidationRoot, "Inbox", "forecast.json");
                byte[] bytes = ResearchArtifacts.ReadBoundedBytes(file);
                string content = new System.Text.UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
                var rows = JsonUtility.FromJson<ForecastRows>(content)?.observations ?? throw new InvalidDataException("Нужен массив observations.");
                var digest = ValidationDataset.Hash(bytes);
                if (!ProtocolRegistry.AcceptsForecast(TryProtocol(), digest))
                    throw new InvalidDataException("Файл прогноза требует отдельно утверждённого происхождения. Эмпирический статус остаётся NOT RUN.");
                forecastResult = ForecastValidation.Evaluate(rows, BuildRevision, "declared-independent", digest);
            }));
            if (forecastResult != null)
                Label($"{forecastResult.status} · Пар {forecastResult.matched} · Исключено {forecastResult.excluded}", 94, 568, 1190, 53, 21, Accent);
            else Label("Исторический прогноз · NOT RUN", 94, 568, 1190, 53, 21, WarningColor);
        }

        void DrawHardware()
        {
            SectionTitle("Аппаратная проверка · NOT RUN", "Нужна физическая проверка клавиатуры, мыши и обоих контроллеров OpenXR.");
            Label($"Текущий режим {InputModeManager.Active} · XR-дисплей {InputModeManager.IsDisplayRunning}\n" +
                "На станции откройте QA → «Диагностика ввода».\nПротокол и форма дискомфорта находятся в документации.",
                94, 443, 1200, 145, 23, WarningColor);
        }

        [Serializable] sealed class EvidencePacket
        {
            public string schema = "research-evidence-1", revision, protocol_digest, protocol_status;
            public string[] blocked;
            public ValidationResult[] numerical;
            public SensitivityResult[] sensitivity;
            public bool statistics_eligible;
        }

        void DrawEvidenceReport()
        {
            SectionTitle("Сводка доказательств", "Экспорт отдельно фиксирует инженерные проверки и блокировки реального исследования.");
            Label("Аппаратная проверка · NOT RUN\nНезависимая валидизация · NOT RUN\nУчастники и эксперты · NOT RUN", 94, 433, 1170, 148, 24, WarningColor);
            Action("Экспортировать доказательства", 94, 635, 545, () => ControlAction(7, () =>
            {
                var protocol = TryProtocol();
                var packet = new EvidencePacket { revision = BuildRevision, protocol_digest = protocol?.Digest,
                    protocol_status = protocol?.Status ?? "NOT RUN",
                    blocked = ProtocolRegistry.Readiness(protocol, InputModeManager.Active == OperatorMode.Vr ? "vr" : "desktop"),
                    numerical = validationResults ?? ResearchValidation.Run(BuildRevision), sensitivity = SkillSensitivity.Demonstration() };
                string id = Guid.NewGuid().ToString("N");
                ResearchArtifacts.Create(Path.Combine(ValidationRoot, "Exports"), "evidence-" + id + ".json", JsonUtility.ToJson(packet, true));
                controlStatus = "Экспорт сохранён локально · " + id;
            }), true);
        }

        void ControlAction(int section, Action action)
        {
            controlStatus = null;
            try { action(); }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or InvalidOperationException or UnauthorizedAccessException or DatasetException)
            { controlStatus = "Отклонено · " + e.Message; }
            ShowControlCenter(section);
        }
    }
}
