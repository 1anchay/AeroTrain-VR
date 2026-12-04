using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        static ScenarioDefinition pendingScenario;
        ScenarioDefinition briefingScenario;
        TrainingAircraftView aircraft;
        readonly IEnduranceEstimate estimate = new ConstantLoadEstimate();
        FlightInput pulse;
        float pulseUntil;
        TelemetryPlot chargePlot, powerPlot;
        Text profileLabel;

        public const string PracticeTitle = "Практическое знакомство с имитационной моделью и энергетическим состоянием БПЛА";

        void SetupFlightView()
        {
            if (session.HasFlight)
                aircraft = new TrainingAircraftView(onboard.transform.parent.parent);
        }

        FlightInput ReadFlightInput()
        {
            if (!session.HasFlight || !atStation || modal || !focused || session.Phase != SessionPhase.Running) return default;
            var keys = desktopInput?.Flight ?? default;
            if (scenario.IsMission) keys = new FlightInput(0, 0, 0, keys.Yaw);
            if (Time.unscaledTime >= pulseUntil) return keys;
            return new FlightInput(keys.Throttle != 0 ? keys.Throttle : pulse.Throttle,
                keys.Roll != 0 ? keys.Roll : pulse.Roll, keys.Pitch != 0 ? keys.Pitch : pulse.Pitch,
                keys.Yaw != 0 ? keys.Yaw : pulse.Yaw);
        }

        void Pulse(double up, double right, double forward, double turn)
        {
            if (session.Phase != SessionPhase.Running) return;
            pulse = new FlightInput(up, right, forward, turn);
            pulseUntil = Time.unscaledTime + .45f;
        }

        void ShowFlightStation()
        {
            NewPage();
            desktop?.Capture(false);
            bool ready = session.Phase == SessionPhase.Preparation;
            bool running = session.Phase == SessionPhase.Running;
            bool paused = session.Phase == SessionPhase.Paused;
            bool report = session.Phase == SessionPhase.Analysis;
            Plate(32, 28, 456, 194, Ink);
            Label(report ? "ОТЧЁТ ПРАКТИКИ" : "ПРАКТИКА  /  AEROTRAIN VR", 54, 42, 410, 38, 23, Accent, true);
            Label(scenario.title, 54, 78, 410, 80, 22, Color.white);
            if (session.Progress != null)
            {
                Action("Контрольный список", 54, 163, 270, ShowObjectiveChecklist);
                Action("Журнал", 329, 163, 135, ShowJournal);
            }
            else Action("Журнал событий", 54, 163, 410, ShowJournal);
            Plate(1002, 28, 406, 680, Ink);
            Label("Энергетическое состояние", 1025, 45, 361, 47, 27, Color.white, true);
            Label(session.BatteryVersion + "  ·  синтетическая модель", 1025, 93, 360, 37, 17, Accent);
            telemetry = Label("", 1025, 145, 360, 228, 19, Color.white);
            telemetry.alignment = TextAnchor.UpperLeft;
            status = Label("", 1025, 373, 360, 47, 19, Accent);
            chargePlot = CreatePlot("Заряд, %   ·   0—100", 1025, 427, 360, 90, false);
            powerPlot = CreatePlot("Мощность, Вт   ·   0—125", 1025, 566, 360, 80, true);
            Label("Горизонталь — модельное время, с", 1025, 674, 360, 24, 16, Muted);

            if (report)
            {
                var r = session.Reading;
                Plate(32, 236, 456, 419, Ink);
                Label($"Оценка  {session.Score}/{session.MaxScore}\nПричина  {CompletionLabel(session.CompletionReason)}\n" +
                    $"Длительность  {r.seconds:F1} с\nЗаряд  {session.InitialCharge:F1} → {r.chargePercent:F1} %\n" +
                    $"Потреблено  {r.energyWh:F3} Вт·ч\nПредупреждений  {session.Warnings}\nКонтакты с границей  {session.BoundaryContacts}\n" +
                    $"Действий и событий  {session.Events.Count}", 54, 249, 410, 246, 22, Color.white);
                Label(exportStatus, 54, 508, 410, 47, 18, Muted);
                if (session.ProfileId != null) Action("Разбор инструктора", 54, 634, 410, ShowInstructor);
                Action("Повторить сохранение", 54, 575, 410, () => { Save(); ShowStation(); });
            }
            else if (running || paused)
            {
                Plate(32, 235, 456, 286, Ink);
                profileLabel = Label("", 54, 240, 410, 33, 19, Accent);
                Action("Сменить нагрузку", 54, 279, 410, running ? CycleFlightProfile : null);
                Action("Вверх", 54, 344, 101, running ? () => Pulse(1, 0, 0, 0) : null);
                Action("Вперёд", 158, 344, 101, running ? () => Pulse(0, 0, 1, 0) : null);
                Action("Вниз", 262, 344, 101, running ? () => Pulse(-1, 0, 0, 0) : null);
                Action("Назад", 366, 344, 101, running ? () => Pulse(0, 0, -1, 0) : null);
                Action("Влево", 54, 408, 101, running ? () => Pulse(0, -1, 0, 0) : null);
                Action("Вправо", 158, 408, 101, running ? () => Pulse(0, 1, 0, 0) : null);
                Action("Курс ↶", 262, 408, 101, running ? () => Pulse(0, 0, 0, -1) : null);
                Action("Курс ↷", 366, 408, 101, running ? () => Pulse(0, 0, 0, 1) : null);
                Action("Подсказки", 54, 465, 199, session.Progress != null ? ShowObjectiveHint : ShowFlightHelp);
                acknowledge = Action("Подтвердить низкий заряд", 257, 465, 210, session.Acknowledge);
                acknowledge.GetComponentInChildren<Text>().fontSize = 15;
            }
            else
            {
                Action("Подсказки", 54, 235, 410, session.Progress != null ? ShowObjectiveHint : ShowFlightHelp);
            }

            if (viewingCamera && !report)
            {
                Plate(32, 533, 456, 186, Ink);
                Label("БОРТОВАЯ КАМЕРА", 54, 537, 415, 25, 17, Accent);
                var video = Rect(page, "Видеопоток", 120, 565, 260, 146).gameObject.AddComponent<RawImage>();
                video.texture = feed;
                video.raycastTarget = false;
                DrawOnboardCue(120, 565, 260, 146);
            }

            Plate(32, 735, 1376, 128, Ink);
            guidedInstruction = Label(report ? scenario.assessment : session.Progress != null ? scenario.objective : "Меняйте нагрузку и наблюдайте за зарядом. Подтвердите предупреждение при низком заряде.",
                55, 742, 1325, 42, 20, Color.white);
            if (!session.GuidedFlight || report) guidedInstruction = null;
            if (session.Phase == SessionPhase.Briefing)
                Action("К подготовке", 55, 795, 244, () => { session.Prepare(); ShowStation(); }, true);
            if (ready)
            {
                Action(session.Inspected ? "Осмотр выполнен" : "Осмотреть БПЛА", 55, 795, 244, Inspect);
                Action("Начать практику", 315, 795, 244, () =>
                {
                    SetInspectionView(false);
                    session.StartOrResume();
                    diagnostics?.BeginFlightMeasurement();
                    ShowStation();
                }, true);
            }
            if (running || paused)
            {
                Action(running ? "Пауза" : "Продолжить", 55, 795, 244, () =>
                {
                    pulseUntil = 0;
                    if (running) session.Pause(); else session.StartOrResume();
                    ShowStation();
                });
                Action("Завершить", 315, 795, 244, Complete, true);
            }
            if (ready || running || paused)
                Action(viewingCamera ? "Скрыть камеру" : "Бортовая камера", 575, 795, 244, ToggleFeed);
            if (ready && desktop != null) Action("Осмотреть полигон", 844, 795, 268, LeaveStation);
            if (paused && session.GuidedFlight) Action("Сбросить практику", 844, 795, 268, ConfirmFlightReset);
            if (report) Action("Новая сессия", 55, 795, 244, keepReport ? null : ResetSession, true);
            Action(session.Path == TrainingPath.Practice ? "В меню" : "К программе", 1140, 795, 244, running || paused || keepReport ? null : ReturnToMenu);
            DrawTargetCue();
            RefreshReadings();
        }

        Text guidedInstruction;

        static string GuidedInstruction(int step) => step switch
        {
            0 => "1/7 · Осмотрите аппарат и запустите симуляцию.",
            1 => "2/7 · Поднимите аппарат. R или экранная кнопка «Вверх».",
            2 => "3/7 · Выполните короткое смещение. WASD или экранные кнопки.",
            3 => "4/7 · Откройте бортовую камеру в воздухе. Клавиша C или экранная кнопка.",
            4 => "5/7 · Вернитесь на старт и посадите аппарат. F или «Вниз».",
            5 => "6/7 · Смените нагрузку и сравните мощность, ток и прогноз.",
            6 => "7/7 · Следите за зарядом и подтвердите предупреждение после сигнала.",
            _ => "Все этапы подтверждены. Завершите занятие на площадке."
        };

        void ConfirmFlightReset()
        {
            Overlay("Сбросить практику?", "Текущая попытка начнётся заново. Завершённые занятия сохранятся.");
            Action("Сбросить", 465, 540, 510, () => { session.Finish("reset"); ResetSession(); });
            Action("Продолжить просмотр", 465, 610, 510, CloseOverlay, true);
        }

        void CycleFlightProfile()
        {
            session.SetLoad((LoadProfile)(((int)session.SelectedLoad + 1) % 5));
            RefreshReadings();
        }

        void ShowFlightHelp()
        {
            pulseUntil = 0;
            if (session.Phase == SessionPhase.Running) session.Pause();
            Overlay("Команды симуляции",
                "ПК: WASD — смещение, R/F — вверх/вниз, Q/E — поворот.\n" +
                "Экранные кнопки дают краткую команду мышью или лучом VR.\n" +
                "C — вид бортовой камеры. Esc — пауза.\n" +
                "Смените профиль и сравните мощность и расход.\n\nПрогноз предполагает сохранение текущей мощности.");
            Action("Вернуться", 465, 620, 510, CloseOverlay, true);
        }

        TelemetryPlot CreatePlot(string title, int x, int y, int width, int height, bool power)
        {
            Label(title, x, y, width, 25, 17, Muted);
            var plot = Rect(page, title, x, y + 30, width, height).gameObject.AddComponent<TelemetryPlot>();
            plot.raycastTarget = false;
            return plot;
        }

        string FlightReadout(BatteryReading r)
        {
            double? seconds = estimate.EstimateSeconds(r);
            string forecast = seconds.HasValue ? $"{seconds.Value:F0} с при текущей нагрузке" : "недостаточно данных";
            return $"Заряд  {r.chargePercent:F1} %\nНапряжение  {r.volts:F2} В · Ток  {r.amps:F2} А\n" +
                $"Мощность  {r.watts:F1} Вт\nПотреблено  {r.energyWh:F3} Вт·ч\nТемпература  {r.celsius:F1} °C\n" +
                $"Время  {r.seconds:F1} с · Высота  {session.Flight.y:F2} м\nПрогноз  {forecast}";
        }

        static string CompletionLabel(string reason) => reason switch
        {
            "battery_depleted" => "заряд исчерпан", "time_limit" => "лимит времени", _ => "завершено оператором"
        };

        static string ProfileLabel(LoadProfile load) => load switch
        {
            LoadProfile.Idle => "покой", LoadProfile.Low => "низкая", LoadProfile.Medium => "средняя",
            LoadProfile.High => "повышенная", _ => "переменная"
        };
    }
}
