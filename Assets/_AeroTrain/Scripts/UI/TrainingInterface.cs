using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface : MonoBehaviour
    {
        public ScenarioDefinition scenario;
        public Font font;
        public Camera observer, onboard, inspection;
        public static bool LaunchBriefing { get; private set; }
        static readonly Color Ink = new(0.035f, 0.064f, 0.103f, 0.97f);
        static readonly Color Surface = new(0.075f, 0.128f, 0.191f, 1);
        static readonly Color Accent = new(0.32f, 0.80f, 0.94f, 1);
        static readonly Color Muted = new(0.65f, 0.73f, 0.82f, 1);
        const string Menu = "MainMenu";
        RectTransform page;
        Text telemetry, status;
        Button acknowledge;
        TrainingSession session;
        RenderTexture feed;
        bool viewingCamera;
        string exportStatus;
        Canvas canvas;
        OperatorStation workstation;
        float nextTelemetry;
        static double requestedAt;
        public TrainingSession Session => session;

        internal static bool BenchmarkPractice =>
            Environment.GetCommandLineArgs().Any(a => a is "--benchmark-practice" or "--benchmark-mission" or "--benchmark-environment") &&
            Environment.GetCommandLineArgs().Contains("--qa") &&
            Environment.GetCommandLineArgs().Contains("--desktop");

        void Start()
        {
            var startup = InputModeManager.QaRequested ? System.Diagnostics.Stopwatch.StartNew() : null;
            bool restore = InputModeManager.Restore();
            double inputMs = startup?.Elapsed.TotalMilliseconds ?? 0;
            OperatorPreferences.Apply();
            workstation = FindAnyObjectByType<OperatorStation>();
            if (onboard != null) PrepareFlightWorld();
            CreateCanvas();
            if (startup != null)
                Debug.Log($"QA STARTUP scene={gameObject.scene.name} input_ms={inputMs:F3} canvas_total_ms={startup.Elapsed.TotalMilliseconds:F3}");
            if (onboard != null && pendingPilot != null) { StartPiloting(); return; }
            if (onboard == null)
            {
                if (InputModeManager.QaRequested && Environment.GetCommandLineArgs().Contains("--world-menu-shot"))
                { ShowPilotSetup(); StartCoroutine(CaptureWorldMenu()); return; }
                if (InputModeManager.QaRequested && Environment.GetCommandLineArgs().Contains("--pilot-smoke"))
                { LaunchPilot(new PilotLaunch { Site = ReadQaSite(), Start = ReadQaNumber("--world-start="), Weather = Mathf.Clamp(ReadQaNumber("--world-weather="), 0, 7), Quality = ReadQaQuality(), Exploration = Environment.GetCommandLineArgs().Contains("--region-tour") }); return; }
                if (InputModeManager.QaRequested && Environment.GetCommandLineArgs().Contains("--benchmark-validation"))
                {
                    BenchmarkValidation();
                    return;
                }
                if (InputModeManager.QaRequested && Environment.GetCommandLineArgs().Contains("--benchmark-adaptive"))
                {
                    BenchmarkAdaptive();
                    return;
                }
                if (BenchmarkPractice)
                {
                    briefingScenario = Environment.GetCommandLineArgs().Contains("--benchmark-environment")
                        ? Resources.Load<ScenarioDefinition>("Scenarios/IndustrialVisibility")
                        : Environment.GetCommandLineArgs().Contains("--benchmark-mission")
                        ? Resources.Load<ScenarioDefinition>("Scenarios/HangarInspection")
                        : Resources.Load<ScenarioDefinition>("FlightPractice");
                    if (briefingScenario != null) { OpenGround(); return; }
                }
                if (restore && returnProgram != TrainingPath.Practice)
                {
                    var destination = returnProgram;
                    returnProgram = TrainingPath.Practice;
                    ShowProgram(destination);
                }
                else if (restore) ShowMenu(false);
                else ShowModeChooser(false);
                return;
            }

            feed = new RenderTexture(480, 270, 16);
            onboard.targetTexture = feed;
            onboard.enabled = false;
            scenario = pendingScenario ?? scenario;
            pendingScenario = null;
            double beforeLocation = startup?.Elapsed.TotalMilliseconds ?? 0;
            ApplyLocation();
            double beforeSession = startup?.Elapsed.TotalMilliseconds ?? 0;
            session = new TrainingSession(scenario, InputModeManager.Active, controlMode: pendingControl, environment: activeEnvironment,
                path: pendingPath, profile: pendingProfile, qaRun: InputModeManager.QaRequested,
                recommendationRule: pendingRecommendation?.Rule, recommendationSources: pendingRecommendation?.Sources,
                adaptationReason: pendingAdaptation);
            pendingRecommendation = null;
            pendingAdaptation = null;
            pendingPath = TrainingPath.Practice;
            pendingProfile = null;
            pendingControl = false;
            SetupFlightView();
            SetupWorldFeedback();
            BindMission();
            if (LaunchBriefing) session.Prepare();
            LaunchBriefing = false;
            double beforeStation = startup?.Elapsed.TotalMilliseconds ?? 0;
            ShowStation();
            if (startup != null)
                Debug.Log($"QA STARTUP location_ms={beforeSession - beforeLocation:F3} session_setup_ms={beforeStation - beforeSession:F3} station_ms={startup.Elapsed.TotalMilliseconds - beforeStation:F3}");
            if (diagnostics != null)
                diagnostics.LoadMilliseconds = requestedAt > 0 ? (Time.realtimeSinceStartupAsDouble - requestedAt) * 1000 : 0;
            requestedAt = 0;
            if (BenchmarkPractice && session.HasFlight)
            {
                session.StartOrResume();
                diagnostics?.BeginFlightMeasurement();
                if (scenario.IsMission)
                {
                    viewingCamera = true;
                    onboard.enabled = true;
                    session.RecordCameraView();
                }
                pulse = scenario.IsMission ? default : new FlightInput(1, 0, .4, 0);
                pulseUntil = Time.unscaledTime + 1.5f;
                ShowStation();
            }
        }

        void OnDestroy()
        {
            ReleasePilot();
            if (session != null) worldAudio?.StopAudio();
            desktopInput?.Dispose();
            if (onboard != null) onboard.targetTexture = null;
            if (feed != null) { feed.Release(); Destroy(feed); }
        }

        void Update()
        {
            if (flight != null) { TickPiloting(); return; }
            if (session == null) return;
            if (quitting) return;
            TickOperator();
            session.Tick(Time.unscaledDeltaTime, ReadFlightInput());
            aircraft?.Display(session, Time.unscaledDeltaTime);
            worldAudio?.Display(session, Time.unscaledDeltaTime);
            RefreshTargetCue();
            RefreshOnboardCue();
            RefreshMissionHud();
            if (session.Phase == SessionPhase.Finished) Complete();
            if (acknowledge != null) acknowledge.interactable = session.LowCharge && !session.Acknowledged;
            if (Time.unscaledTime < nextTelemetry) return;
            nextTelemetry = Time.unscaledTime + .1f;
            RefreshReadings();
            workstation?.Display(viewingCamera ? feed : null, session.Reading,
                session.Phase == SessionPhase.Running ? "НАБЛЮДЕНИЕ" : "УЧЕБНЫЙ ПОЛИГОН");
            if (diagnosticsText != null) diagnosticsText.text = diagnostics.Describe(session) + "\n" + diagnostics.InputSummary + "\nКарты · " + desktopInput.EnabledMaps;
        }

        void CreateCanvas()
        {
            var root = new GameObject("Интерфейс", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900) / OperatorPreferences.InterfaceScale;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var input = new GameObject("Ввод", typeof(EventSystem));
            input.transform.SetParent(transform, false);
            SetupOperator(input.GetComponent<EventSystem>());
        }

        void NewPage()
        {
            if (page != null)
            {
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
            }
            page = Rect(canvas.transform, "Страница", 0, 0, 1440, 900);
            page.anchorMin = page.anchorMax = new Vector2(.5f, .5f);
            page.anchoredPosition = new Vector2(-720, 450);
            telemetry = status = nearHint = diagnosticsText = profileLabel = guidedInstruction = null;
            targetCue = onboardCue = null;
            pointButtons = null;
            missionGoal = missionReading = missionMessage = missionSignal = null;
            chargePlot = powerPlot = null;
            modal = false;
            EventSystem.current?.SetSelectedGameObject(null);
            acknowledge = null;
        }

        void ShowMenu(bool briefing)
        {
            NewPage();
            var selected = briefing && briefingScenario != null ? briefingScenario : scenario;
            Plate(0, 0, 1440, 900, Ink);
            Plate(72, 68, 42, 4, Accent);
            Label("УЧЕБНЫЙ ТРЕНАЖЁР", 132, 47, 500, 46, 19, Accent);
            Label("AeroTrain VR", 72, 109, 810, 122, 95, Color.white, true);
            Label(briefing ? "Специализированная система\nподготовки операторов БПЛА" : "Симулятор пилотирования\nгражданских БПЛА",
                76, 245, 730, 110, 39, Muted);
            Plate(76, 418, 668, 1, Surface);
            var location = LocationFor(selected);
            LocationImage(location, 76, 421, 674, 208);
            Label(location?.title ?? "Учебный полигон", 76, 641, 680, 34, 20, Accent, true);
            Label(briefing ? selected.title : "Взлетайте, облетайте объекты и садитесь на выбранную площадку.",
                76, 673, 670, 91, 28, Color.white, true);

            Plate(828, 108, 532, 677, Surface);
            if (briefing)
            {
                Label("Брифинг", 864, 142, 460, 54, 38, Color.white, true);
                Label("ЗАДАНИЕ", 864, 207, 454, 29, 16, Accent, true);
                Label(selected.description, 864, 237, 454, 111, 24, Color.white);
                Label("УЧЕБНАЯ ЦЕЛЬ", 864, 350, 454, 29, 16, Accent, true);
                Label(selected.objective, 864, 379, 454, 71, 22, Color.white);
                Label("УСЛОВИЕ ЗАВЕРШЕНИЯ", 864, 459, 454, 28, 16, Accent, true);
                Label(selected.completion, 864, 491, 454, 102, 21, Muted);
                Action("Перейти на полигон", 864, 617, 460, OpenGround, true);
                Action("Назад", 864, 682, 460, briefingPath == TrainingPath.Practice ? () => ShowMenu(false) : () => ShowProgram(briefingPath));
                if (selected.selectableSupport && briefingPath == TrainingPath.Practice)
                    Action(briefingControl ? "Режим контроля" : "Стандартный режим", 864, 735, 460, () =>
                    {
                        briefingControl = !briefingControl;
                        ShowMenu(true);
                    });
                if (briefingPath != TrainingPath.Practice)
                    Label($"{(briefingPath == TrainingPath.Control ? "Контроль" : "Программа")}  ·  Уровень {selected.level}",
                        864, 735, 455, 42, 19, Accent);
                if (briefingPath == TrainingPath.Practice && selected.scenarioId != TrainingProgram.Exam)
                    Action("Условия практики", 411, 790, 327, () =>
                    {
                        var profiles = EnvironmentProfile.Load();
                        int index = Array.FindIndex(profiles, p => p.id == (briefingWeather?.id ?? selected.environmentId));
                        briefingWeather = profiles[(index + 1) % profiles.Length];
                        ShowMenu(true);
                    });
                if ((briefingWeather ?? EnvironmentProfile.Find(selected.environmentId)) is { } weather)
                    Label($"{weather.title}  ·  {weather.timeOfDay}", 76, 790, 328, 42, 20, Accent);
                return;
            }

            Action("Быстрый полёт", 864, 127, 460, () => LaunchPilot(new PilotLaunch()), true);
            Action("Свободный полёт", 864, 185, 460, ShowPilotSetup);
            Action("Первый полёт · обучение", 864, 243, 460, () => LaunchPilot(new PilotLaunch { Mission = 1 }));
            Action("Миссии", 864, 301, 460, ShowPilotCatalog);
            Action("Настройки", 864, 359, 223, ShowSettings);
            Action("Параметры полёта", 1101, 359, 223, ShowPilotSettings);
            Label("Архив и инструменты", 865, 437, 459, 45, 19, Muted);
            Action("Программа подготовки", 864, 489, 223, () => ShowProgram(TrainingPath.Campaign));
            Action("Свободная практика", 1101, 489, 223, OpenScenarioCatalog);
            Action("Контрольное обучение", 864, 547, 223, () => ShowProgram(TrainingPath.Control));
            Action("Исследовательский режим", 1101, 547, 223, ShowResearch);
            Action("Результаты подготовки", 864, 605, 223, OpenHistory);
            Action("Панель обучаемого", 1101, 605, 223, OpenDashboard);
            Action("Выход", 864, 680, 223, Application.Quit);
            Action("Открытый регион", 1101, 680, 223, () =>
            {
                configurator.Site = FlightSite.OpenRegion;
                configurator.Start = 0;
                ShowPilotSetup();
            });
            if (InputModeManager.Notice != null) Label(InputModeManager.Notice, 864, 738, 458, 45, 16, Accent);
            Action("Начать обучение", 76, 787, 206, () => BeginBriefing(scenario, TrainingPath.Practice));
            Action("Практические сценарии", 292, 787, 224, OpenScenarioCatalog);
            Action("Учебные локации", 526, 787, 224, ShowLocations);
        }

        public void OpenGround()
        {
            pendingScenario = briefingScenario ?? scenario;
            pendingControl = briefingControl;
            pendingPath = briefingPath;
            pendingProfile = briefingPath == TrainingPath.Practice ? null : campaignProfile;
            pendingFreeLocation = null;
            pendingEnvironment = briefingWeather;
            pendingRecommendation = briefingRecommendation;
            pendingAdaptation = briefingWeather != null || briefingControl && briefingPath == TrainingPath.Practice
                ? "manual-practice-selection" : briefingRecommendation != null ? "recommended-repeat" : null;
            LaunchBriefing = true;
            requestedAt = Time.realtimeSinceStartupAsDouble;
            SceneManager.LoadScene(LocationFor(pendingScenario)?.sceneName ?? TrainingLocation.DefaultScene);
        }

        public void ReturnToMenu()
        {
            if (session?.Phase is SessionPhase.Running or SessionPhase.Paused || keepReport) return;
            returnProgram = session?.Path ?? TrainingPath.Practice;
            SceneManager.LoadScene(Menu);
        }

        public void ResetSession()
        {
            if (session.Phase is SessionPhase.Running or SessionPhase.Paused || keepReport) return;
            var attemptProfile = session.Path == TrainingPath.Practice ? null :
                new CampaignProfile { profileId = session.ProfileId, runId = session.CampaignRun };
            session = new TrainingSession(scenario, InputModeManager.Active, controlMode: session.ControlMode, environment: activeEnvironment,
                path: session.Path, profile: attemptProfile, qaRun: session.IsQa, recommendationRule: session.RecommendationRule,
                recommendationSources: session.RecommendationSources, adaptationReason: session.AdaptationReason);
            session.Prepare();
            pulseUntil = 0;
            aircraft?.Display(session, 0);
            SetInspectionView(false);
            viewingCamera = false;
            onboard.enabled = false;
            exportStatus = null;
            checklistStatus = null;
            ResetMissionView();
            ShowStation();
        }

        void Inspect()
        {
            session.Inspect();
            if (desktop != null && inspection != null) SetInspectionView(!inspection.enabled);
            ShowStation();
        }

        void SetInspectionView(bool inspect)
        {
            if (desktop == null || inspection == null) return;
            inspection.enabled = inspect;
            observer.enabled = !inspect;
        }

        void ToggleFeed()
        {
            viewingCamera = !viewingCamera;
            onboard.enabled = viewingCamera;
            if (viewingCamera) session.RecordCameraView();
            ShowStation();
        }

        void ShowStation()
        {
            if (freeLocation != null) { ShowFreeStation(); return; }
            if (session.Result != null) { ShowObjectiveReport(); return; }
            if (scenario.IsMission) { ShowMission(); return; }
            if (session.HasFlight) { ShowFlightStation(); return; }
            NewPage();
            desktop?.Capture(false);
            bool briefing = session.Phase == SessionPhase.Briefing;
            bool ready = session.Phase == SessionPhase.Preparation;
            bool active = session.Phase == SessionPhase.Running;
            bool paused = session.Phase == SessionPhase.Paused;
            bool report = session.Phase == SessionPhase.Analysis;

            Plate(32, 28, 436, 104, Ink);
            Label("AeroTrain VR", 55, 39, 385, 44, 33, Color.white, true);
            Label(session.IsQa ? "ПОЛИГОН  /  QA" : "ПОЛИГОН  /  РАБОЧЕЕ МЕСТО", 55, 88, 385, 29, 17, Accent);
            Plate(32, 150, 436, 148, Ink);
            Label("ТЕКУЩЕЕ ЗАДАНИЕ", 55, 163, 385, 31, 17, Accent);
            Label(scenario.title, 55, 197, 385, 81, 21, Color.white);
            Action("Журнал событий", 55, 319, 221, ShowJournal);
            if (diagnostics != null) Action("Диагностика ввода", 55, 381, 289, ShowDiagnostics);
            Plate(1002, 28, 406, report ? 650 : 560, Ink);
            Label(report ? "Итоговый отчёт" : "Состояние БПЛА", 1026, 47, 354, 53, 32, Color.white, true);
            Label("Синтетические данные\nФизическая верификация не проводилась", 1026, 105, 354, 60, 17, Muted);
            Plate(1026, 179, 354, 1, Surface);
            telemetry = Label("", 1026, 205, 354, 204, 24, Color.white);
            telemetry.alignment = TextAnchor.UpperLeft;
            status = Label("", 1026, 420, 354, 59, 19, Accent);

            if (report)
            {
                Label($"Оценка  {session.Score} / 3\nСобытий в журнале  {session.Events.Count}", 1026, 490, 354, 66, 21, Color.white);
                Label(exportStatus, 1026, 566, 354, 49, 17, Muted);
                if (session.ProfileId != null) Action("Разбор инструктора", 1026, 557, 354, ShowInstructor);
                Action("Повторить сохранение", 1026, 618, 354, () => { Save(); ShowStation(); });
            }
            else if (active || paused)
            {
                acknowledge = Action("Подтвердить предупреждение", 1026, 505, 354, session.Acknowledge);
            }

            if (viewingCamera && !report)
            {
                Plate(32, 445, 410, 258, Ink);
                Label("БОРТОВАЯ КАМЕРА", 50, 454, 374, 29, 17, Accent);
                var video = Rect(page, "Видеопоток", 50, 485, 374, 210).gameObject.AddComponent<RawImage>();
                video.texture = feed;
                video.raycastTarget = false;
            }
            Plate(32, 732, 1376, 133, Ink);
            string instruction = briefing ? scenario.description : report ? scenario.assessment :
                ready ? "Осмотрите модель и запустите демонстрацию." :
                "Следите за телеметрией. Подтвердите предупреждение, когда заряд достигнет порога.";
            Label(instruction, 55, 741, 1320, 40, 22, Color.white);
            if (briefing)
                Action("К подготовке", 55, 795, 260, () => { session.Prepare(); ShowStation(); }, true);
            if (ready)
            {
                Action(session.Inspected ? "Осмотр выполнен" : "Осмотреть БПЛА", 55, 795, 244, Inspect);
                Action("Запустить сессию", 315, 795, 244, () => { session.StartOrResume(); ShowStation(); }, true);
            }
            if (active || paused)
            {
                Action(active ? "Пауза" : "Продолжить", 55, 795, 244, () =>
                {
                    if (active) session.Pause(); else session.StartOrResume();
                    ShowStation();
                });
                Action("Завершить", 315, 795, 244, Complete, true);
            }
            if (ready || active || paused)
                Action(viewingCamera ? "Скрыть камеру" : "Бортовая камера", 575, 795, 244, ToggleFeed);
            if (report) Action("Новая сессия", 55, 795, 244, keepReport ? null : ResetSession, true);
            if (desktop != null && !active && !paused && !report)
                Action("Осмотреть полигон", 844, 795, 268, LeaveStation);
            Action(session.Path == TrainingPath.Practice ? "В меню" : "К программе", 1140, 795, 244, active || paused || keepReport ? null : ReturnToMenu);
            RefreshReadings();
        }

        public void Complete()
        {
            session.Finish();
            session.Analyze();
            if (session.Phase != SessionPhase.Analysis) return;
            worldAudio?.Confirm();
            onboard.enabled = false;
            viewingCamera = false;
            Save();
            ShowStation();
        }

        void Save()
        {
            try
            {
                string category = session.IsQa ? "QA" : session.Scenario.HasObjectives ? "Training" : "Research";
                SessionExport.Save(session, Path.Combine(session.Path == TrainingPath.Practice ? Application.persistentDataPath : CampaignRoot, category), Application.version);
                exportStatus = "JSON и CSV сохранены · " + category;
                keepReport = false;
                cachedAdaptiveHistory = null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning(error.Message);
                exportStatus = "Сохранение не удалось. Повторите попытку.";
                keepReport = true;
            }
        }

        void RefreshReadings()
        {
            if (telemetry == null) return;
            var r = session.Reading;
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            telemetry.text = session.HasFlight ? FlightReadout(r) : string.Format(culture,
                "Заряд                  {0:F1} %\nНапряжение     {1:F2} В\nТок                        {2:F1} А\nТемпература     {3:F1} °C\nВремя                  {4:F1} с",
                r.chargePercent, r.volts, r.amps, r.celsius, r.seconds);
            string phase = session.Phase switch
            {
                SessionPhase.Briefing => "Брифинг",
                SessionPhase.Preparation => "Подготовка",
                SessionPhase.Running => "Выполнение",
                SessionPhase.Paused => "Пауза",
                _ => "Завершена"
            };
            bool warning = session.LowCharge && (session.Phase == SessionPhase.Running || session.Phase == SessionPhase.Paused);
            status.color = warning ? new Color(1, .71f, .32f) : Accent;
            if (guidedInstruction != null) guidedInstruction.text = GuidedInstruction(session.GuidedStep);
            status.text = phase + (warning ? session.Acknowledged ? "\nНизкий заряд подтверждён" : "\nНизкий заряд аккумулятора" : session.Flight.Airborne ? session.Flight.Moving ? "\nБПЛА в движении" : "\nБПЛА в воздухе" : "\nБПЛА на площадке");
            if (acknowledge != null) acknowledge.interactable = warning && !session.Acknowledged;
            if (profileLabel != null) profileLabel.text = "РЕЖИМ НАГРУЗКИ  ·  " + ProfileLabel(session.SelectedLoad);
            chargePlot?.SetSeries(session.Samples, null, false, 100);
            powerPlot?.SetSeries(session.Samples, null, true, 125);
        }

        static RectTransform Rect(Transform parent, string name, int x, int y, int width, int height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        void Plate(int x, int y, int width, int height, Color color)
        {
            var image = Rect(page, "Панель", x, y, width, height).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        Text Label(string content, int x, int y, int width, int height, int size, Color color, bool bold = false)
        {
            var label = Rect(page, "Текст", x, y, width, height).gameObject.AddComponent<Text>();
            label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.text = content;
            label.color = color;
            label.alignment = TextAnchor.MiddleLeft;
            label.raycastTarget = false;
            return label;
        }

        Button Action(string title, int x, int y, int width, Action action, bool primary = false)
        {
            var root = Rect(page, title, x, y, width, 50);
            var image = root.gameObject.AddComponent<Image>();
            image.color = primary ? Accent : new Color(.16f, .25f, .35f);
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(.76f, .90f, 1);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(.62f, .77f, .88f);
            button.colors = colors;
            button.interactable = action != null;
            if (action != null)
            {
                button.onClick.AddListener(() => action());
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
                    EventSystem.current.SetSelectedGameObject(root.gameObject);
            }
            var label = Label(title, 0, 0, width, 50, 19, primary ? Ink : action != null ? Color.white : Muted, primary);
            label.rectTransform.SetParent(root, false);
            label.rectTransform.anchoredPosition = new Vector2(16, 0);
            label.rectTransform.sizeDelta = new Vector2(width - 32, 50);
            return button;
        }
    }
}
