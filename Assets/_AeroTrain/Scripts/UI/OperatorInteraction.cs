using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        DesktopInputProvider desktopInput;
        DesktopOperatorController desktop;
        XrConsole xr;
        Transform stationAnchor;
        bool choosingFromSettings, atStation = true, modal, fieldTelemetry;
        Text nearHint, diagnosticsText;
        DeveloperDiagnostics diagnostics;
        bool focused = true, keepReport;
        public bool AtStation => atStation;
        public DesktopOperatorController Desktop => desktop;

        void SetupOperator(EventSystem eventSystem)
        {
            if (InputModeManager.Active == OperatorMode.Vr && InputModeManager.IsDisplayRunning)
            {
                xr = canvas.gameObject.AddComponent<XrConsole>();
                xr.Bind(canvas, observer, eventSystem, onboard != null);
                return;
            }
            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            if (onboard == null || pendingPilot != null) return;
            desktopInput = new DesktopInputProvider();
            var oldRig = observer.transform.parent;
            var body = new GameObject("Оператор ПК");
            body.transform.SetParent(transform, false);
            body.transform.position = observer.transform.position - Vector3.up * 1.78f;
            observer.transform.SetParent(body.transform, true);
            if (oldRig != null && oldRig.childCount == 0) Destroy(oldRig.gameObject);
            stationAnchor = FindAnyObjectByType<OperatorStation>()?.transform;
            desktop = body.AddComponent<DesktopOperatorController>();
            desktop.Bind(observer, stationAnchor, desktopInput);
            if (InputModeManager.IsQa) diagnostics = gameObject.AddComponent<DeveloperDiagnostics>();
        }

        void TickOperator()
        {
            if (!focused || desktop == null) return;
            if (desktopInput.Escape.WasPressedThisFrame())
            {
                if (modal) CloseOverlay();
                else if (atStation)
                {
                    if (session.Phase == SessionPhase.Running) session.Pause();
                    ShowStation();
                }
                else ShowFieldPause();
                return;
            }
            if (desktopInput.Help.WasPressedThisFrame())
            {
                if (modal) CloseOverlay(); else if (scenario.IsMission && atStation) ShowMissionHint(); else if (session.HasFlight) ShowFlightHelp(); else ShowHelp();
                return;
            }
            if (desktopInput.Diagnostics.WasPressedThisFrame() && diagnostics != null)
            {
                if (modal) CloseOverlay(); else ShowDiagnostics();
                return;
            }
            if (modal) return;
            if (desktopInput.Interact.WasPressedThisFrame() && !atStation && desktop.NearStation) OpenStation();
            if (desktopInput.View.WasPressedThisFrame() && atStation && session.Phase != SessionPhase.Analysis) ToggleFeed();
            if (desktopInput.Telemetry.WasPressedThisFrame())
            {
                if (atStation) ShowTelemetryOverlay(); else { fieldTelemetry = !fieldTelemetry; ShowField(); }
            }
            if (nearHint != null)
                nearHint.text = desktop.NearStation ? "E  ·  Операторская станция" : "WASD  ·  Перемещение    F1  ·  Справка";
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (scriptedRegionEvidence) return;
            focused = hasFocus;
            desktopInput?.SetFocused(hasFocus);
            if (!hasFocus && flight != null && !flightEnded) { SetPilotPause(true); return; }
            if (hasFocus || session == null || quitting) return;
            if (session.Phase == SessionPhase.Running) session.Pause();
            if (atStation) ShowStation();
            else ShowFieldPause();
        }

        void OpenStation()
        {
            atStation = true;
            desktop?.Capture(false);
            ShowStation();
        }

        void LeaveStation()
        {
            if (desktop == null || session.Phase is SessionPhase.Running or SessionPhase.Paused || keepReport) return;
            atStation = false;
            SetInspectionView(false);
            viewingCamera = false;
            onboard.enabled = false;
            ShowField();
        }

        void ShowField()
        {
            NewPage();
            desktop.Capture(true);
            Plate(32, 28, 517, 72, Ink);
            nearHint = Label("", 55, 42, 475, 40, 21, Color.white);
            if (!fieldTelemetry) return;
            Plate(1002, 28, 406, 365, Ink);
            Label("БПЛА  /  СИНТЕТИЧЕСКАЯ ТЕЛЕМЕТРИЯ", 1026, 50, 353, 50, 20, Accent);
            telemetry = Label("", 1026, 113, 354, 182, 24, Color.white);
            status = Label("", 1026, 297, 354, 54, 19, Accent);
        }

        void ShowFieldPause()
        {
            Overlay("Пауза осмотра", "Курсор свободен. Для продолжения выберите «Вернуться».");
            Action("Вернуться", 465, 465, 510, CloseOverlay, true);
            Action("В меню", 465, 530, 510, ReturnToMenu);
        }

        void ShowHelp()
        {
            Overlay("Управление", "WASD — идти · Shift — быстрее · Мышь — обзор\nE — открыть станцию рядом со столом\nC — включить бортовое видео на станции\nTab — телеметрия · F1 — справка\nEsc — закрыть панель, освободить курсор или поставить сессию на паузу\nСтрелки и Enter — навигация по кнопкам");
            Action("Вернуться", 465, 600, 510, CloseOverlay, true);
        }

        void ShowTelemetryOverlay()
        {
            if (session.HasFlight && session.Phase == SessionPhase.Running) session.Pause();
            Overlay("Телеметрия", "Синтетические данные");
            telemetry = Label("", 465, 340, 510, 210, 25, Color.white);
            status = Label("", 465, 540, 510, 65, 20, Accent);
            Action("Вернуться", 465, 620, 510, CloseOverlay, true);
        }

        void ShowJournal()
        {
            var lines = session.Events.TakeLast(12).Select(e => $"{e.seconds,6:F1} с     {EventLabel(e.action)}");
            if (session.HasFlight && session.Phase == SessionPhase.Running) session.Pause();
            Overlay("Журнал событий", string.Join("\n", lines), 18);
            Action("Вернуться", 465, 650, 510, CloseOverlay, true);
        }

        static string EventLabel(string action) => action switch
        {
            "guided_takeoff" => "Выполнен взлёт", "guided_translation" => "Выполнено смещение",
            "guided_airborne_camera" => "Проверен бортовой кадр в воздухе", "guided_landed" => "Посадка на учебную площадку",
            "guided_flight_complete" => "Практические этапы выполнены",
            "briefing" => "Брифинг открыт", "prepared" => "Подготовка", "airframe_inspected" => "БПЛА осмотрен",
            "started" => "Запуск", "paused" => "Пауза", "resumed" => "Продолжение",
            "low_charge" => "Низкий заряд", "warning_acknowledged" => "Предупреждение подтверждено",
            "onboard_camera_viewed" => "Открыта бортовая камера", "finished" => "Завершение",
            "analysis_opened" => "Открыт отчёт", "boundary_contact" => "Контакт с границей",
            "load_idle" => "Нагрузка: покой", "load_low" => "Нагрузка: низкая",
            "load_medium" => "Нагрузка: средняя", "load_high" => "Нагрузка: повышенная",
            "load_variable" => "Нагрузка: переменная",
            "hint_opened" => "Открыта подсказка",
            "unsafe_finish_airborne" => "Завершение в воздухе",
            "unsafe_finish_warning" => "Предупреждение не обработано",
            "unsafe_finish_off_pad" => "Завершение вне площадки",
            "layout_1" => "Выбрана раскладка Б", "layout_0" => "Выбрана раскладка А",
            _ when action.StartsWith("objective_skipped_") => "Пропущено · " + ObjectiveName(action.Substring(18)),
            _ when action.StartsWith("objective_attempt_") => "Не засчитано · " + ObjectiveName(action.Substring(18)),
            _ when action.StartsWith("objective_") => "Засчитано · " + ObjectiveName(action.Substring(10)),
            _ => action
        };

        static string ObjectiveName(string trigger) => trigger switch
        {
            "AssessEnvironment" => "условия среды", "BriefingAnswer" => "вопрос брифинга", "InspectAircraft" => "осмотр БПЛА",
            "CheckTelemetry" => "проверка телеметрии", "ObserveTarget" => "проверка бортового кадра",
            "SubmitChecklist" => "контрольный список", "ExplainForecast" => "условие прогноза",
            "AcknowledgeWarning" => "подтверждение предупреждения", "SafeFinish" => "завершение на площадке",
            "InspectionA" => "точка 1", "InspectionB" => "точка 2", "InspectionC" => "точка 3",
            "ReduceLoad" => "снижение нагрузки",
            _ => trigger
        };

        void Overlay(string title, string body, int size = 23)
        {
            NewPage();
            modal = true;
            desktop?.Capture(false);
            Plate(429, 155, 582, 565, Ink);
            Label(title, 465, 184, 510, 54, 35, Color.white, true);
            Label(body, 465, 251, 510, 380, size, Muted).alignment = TextAnchor.UpperLeft;
        }

        void CloseOverlay()
        {
            if (atStation) ShowStation(); else ShowField();
        }

        void ShowDiagnostics()
        {
            Overlay("Диагностика QA", "");
            diagnosticsText = Label("", 465, 247, 510, 282, 17, Muted);
            diagnosticsText.alignment = TextAnchor.UpperLeft;
            if (session.Phase is SessionPhase.Briefing or SessionPhase.Preparation)
            {
                Action("QA · 15 %", 465, 536, 240, () => StartQa(15));
                Action("QA · 75 %", 724, 536, 251, () => StartQa(75));
            }
            Action("Вернуться", 465, 620, 510, CloseOverlay, true);
        }

        void StartQa(float charge)
        {
            session = new TrainingSession(scenario, InputModeManager.Active, charge, session.ControlMode, activeEnvironment);
            session.Prepare();
            OpenStation();
        }

        void ShowModeChooser(bool fromSettings)
        {
            choosingFromSettings = fromSettings;
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("AeroTrain VR", 142, 136, 1160, 106, 76, Color.white, true);
            Label("Выберите режим работы", 145, 269, 1100, 65, 38, Muted);
            Plate(144, 384, 1120, 240, Surface);
            Action("Компьютер", 180, 437, 490, () => ChooseMode(OperatorMode.Desktop), true);
            Action("Виртуальная реальность", 712, 437, 515, () => ChooseMode(OperatorMode.Vr));
            Label("Управление клавиатурой и мышью", 180, 508, 490, 58, 25, Muted);
            Label("Управление VR-гарнитурой и контроллерами", 712, 508, 515, 58, 25, Muted);
            if (fromSettings) Action("Назад", 145, 676, 360, ShowSettings);
        }

        void ChooseMode(OperatorMode mode)
        {
            bool wasVr = xr != null;
            InputModeManager.Select(mode);
            if (wasVr != (InputModeManager.Active == OperatorMode.Vr))
            {
                SceneManager.LoadScene(Menu);
                return;
            }
            if (choosingFromSettings) ShowSettings(); else ShowMenu(false);
        }

        void ShowSettings()
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Настройки", 121, 95, 1200, 100, 65, Color.white, true);
            Label(InputModeManager.Notice ?? $"Режим  /  {(InputModeManager.Active == OperatorMode.Vr ? "VR" : "Компьютер")}",
                125, 196, 1180, 65, 25, Accent);
            Action("Изменить режим", 125, 279, 540, () => ShowModeChooser(true), true);
            Setting("Mouse", OperatorPreferences.Sensitivity, .05f, .4f, .05f, 125, 355, "Чувствительность", "F2");
            Setting("Fov", OperatorPreferences.FieldOfView, 50, 95, 5, 125, 425, "Поле зрения, °", "F0");
            Setting("Scale", OperatorPreferences.InterfaceScale, .8f, 1.2f, .1f, 125, 495, "Масштаб интерфейса", "F1");
            Setting("Volume", OperatorPreferences.Volume, 0, 1, .1f, 125, 565, "Громкость", "P0");
            Action("Вертикальная ось  ·  " + (OperatorPreferences.InvertY ? "инверсия" : "обычная"), 730, 279, 540,
                () => { OperatorPreferences.Save("Invert", OperatorPreferences.InvertY ? 0 : 1); ApplySettings(); });
            Action("Графика  ·  " + new[] { "Низкая", "Средняя", "Высокая" }[OperatorPreferences.Graphics], 730, 355, 540,
                () => { OperatorPreferences.Save("Graphics", (OperatorPreferences.Graphics + 1) % 3); ApplySettings(); });
            Action("Поза VR  ·  " + (OperatorPreferences.Seated ? "сидя" : "стоя"), 730, 425, 540,
                () => { OperatorPreferences.Save("Seated", OperatorPreferences.Seated ? 0 : 1); xr?.Recenter(); ApplySettings(); });
            if (xr != null) Action("Центрировать VR", 730, 495, 540, xr.Recenter);
            Action(OperatorPreferences.Muted ? "Включить звук" : "Отключить звук", 730, 565, 540,
                () => { OperatorPreferences.Save("Mute", OperatorPreferences.Muted ? 0 : 1); ApplySettings(); });
            Action(OperatorPreferences.ShowTrainingTips ? "Пояснения инструктора · вкл." : "Пояснения инструктора · выкл.",
                730, 631, 540, () => { OperatorPreferences.Save("TrainingTips", OperatorPreferences.ShowTrainingTips ? 0 : 1); ApplySettings(); });
            Action("Каналы звука", 730, 700, 540, ShowSoundChannels);
            Action("Назад", 125, 718, 540, () => ShowMenu(false));
        }

        void Setting(string key, float current, float low, float high, float step, int x, int y, string label, string format)
        {
            Action("−", x, y, 60, () => Change(-step));
            Label(label + "  ·  " + current.ToString(format), x + 79, y, 410, 50, 23, Color.white);
            Action("+", x + 480, y, 60, () => Change(step));
            void Change(float delta)
            {
                OperatorPreferences.Save(key, Mathf.Clamp(current + delta, low, high));
                ApplySettings();
            }
        }

        void ApplySettings()
        {
            OperatorPreferences.Apply();
            if (xr != null) canvas.transform.localScale = Vector3.one * (.00155f * OperatorPreferences.InterfaceScale);
            else canvas.GetComponent<CanvasScaler>().referenceResolution =
                new Vector2(1440, 900) / OperatorPreferences.InterfaceScale;
            ShowSettings();
        }
    }
}
