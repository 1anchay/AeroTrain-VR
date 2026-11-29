using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed class TrainingInterface : MonoBehaviour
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
        public TrainingSession Session => session;

        void Start()
        {
            CreateCanvas();
            if (onboard == null)
            {
                ShowMenu(false);
                return;
            }

            feed = new RenderTexture(480, 270, 16);
            onboard.targetTexture = feed;
            onboard.enabled = false;
            session = new TrainingSession(scenario);
            if (LaunchBriefing) session.Prepare();
            LaunchBriefing = false;
            ShowStation();
        }

        void OnDestroy()
        {
            if (onboard != null) onboard.targetTexture = null;
            if (feed != null) Destroy(feed);
        }

        void Update()
        {
            if (session == null) return;
            session.Tick(Time.unscaledDeltaTime);
            if (session.Phase == SessionPhase.Finished) Complete();
            RefreshReadings();
        }

        void CreateCanvas()
        {
            var root = new GameObject("Интерфейс", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var input = new GameObject("Ввод", typeof(EventSystem), typeof(InputSystemUIInputModule));
            input.transform.SetParent(transform, false);
            input.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            if (observer != null) root.AddComponent<XrConsole>().Bind(canvas, observer);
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
            telemetry = status = null;
            acknowledge = null;
        }

        void ShowMenu(bool briefing)
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Plate(72, 68, 42, 4, Accent);
            Label("УЧЕБНЫЙ ТРЕНАЖЁР", 132, 47, 500, 46, 19, Accent);
            Label("AeroTrain VR", 72, 109, 810, 122, 95, Color.white, true);
            Label("Специализированная система\nподготовки операторов БПЛА", 76, 245, 790, 110, 39, Muted);
            Plate(76, 418, 668, 1, Surface);
            Label("ВВОДНЫЙ СЦЕНАРИЙ", 76, 443, 680, 40, 18, Accent);
            Label(scenario.title, 76, 501, 670, 112, 34, Color.white, true);
            Label("Начальный уровень · Демонстрационная телеметрия", 76, 633, 672, 52, 20, Muted);


            Plate(828, 108, 532, 677, Surface);
            if (briefing)
            {
                Label("Брифинг", 864, 142, 460, 54, 38, Color.white, true);
                Label(scenario.description, 864, 226, 454, 123, 25, Color.white);
                Label(scenario.objective, 864, 366, 454, 89, 24, Accent);
                Label(scenario.completion, 864, 478, 454, 94, 22, Muted);
                Action("Перейти на полигон", 864, 617, 460, OpenGround, true);
                Action("Назад", 864, 682, 460, () => ShowMenu(false));
                return;
            }

            Action("Начать обучение", 864, 147, 460, () => ShowMenu(true), true);
            Action("Практические сценарии", 864, 222, 460, () => ShowMenu(true));
            Action("Свободная симуляция   ·   позже", 864, 297, 460, null);
            Action("Исследовательский режим   ·   позже", 864, 372, 460, null);
            Action("Результаты подготовки   ·   позже", 864, 447, 460, null);
            Action("Настройки   ·   позже", 864, 522, 460, null);
            Action("Выход", 864, 665, 460, Application.Quit);
        }

        public void OpenGround()
        {
            LaunchBriefing = true;
            SceneManager.LoadScene("TrainingGround");
        }

        public void ReturnToMenu() => SceneManager.LoadScene(Menu);

        public void ResetSession()
        {
            session = new TrainingSession(scenario);
            session.Prepare();
            if (inspection != null) inspection.enabled = false;
            viewingCamera = false;
            onboard.enabled = false;
            exportStatus = null;
            ShowStation();
        }

        void Inspect()
        {
            session.Inspect();
            if (!XrConsole.IsTracking && inspection != null) inspection.enabled = !inspection.enabled;
            ShowStation();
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
            NewPage();
            bool briefing = session.Phase == SessionPhase.Briefing;
            bool ready = session.Phase == SessionPhase.Preparation;
            bool active = session.Phase == SessionPhase.Running;
            bool paused = session.Phase == SessionPhase.Paused;
            bool report = session.Phase == SessionPhase.Analysis;

            Plate(32, 28, 436, 104, Ink);
            Label("AeroTrain VR", 55, 39, 385, 44, 33, Color.white, true);
            Label("ПОЛИГОН  /  РАБОЧЕЕ МЕСТО", 55, 88, 385, 29, 17, Accent);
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
            if (report) Action("Новая сессия", 55, 795, 244, ResetSession, true);
            Action("В меню", 1140, 795, 244, active || paused ? null : ReturnToMenu);
            RefreshReadings();
        }

        public void Complete()
        {
            session.Finish();
            session.Analyze();
            if (session.Phase != SessionPhase.Analysis) return;
            onboard.enabled = false;
            viewingCamera = false;
            Save();
            ShowStation();
        }

        void Save()
        {
            try
            {
                SessionExport.Save(session, Path.Combine(Application.persistentDataPath, "Research"), Application.version);
                exportStatus = "JSON и CSV сохранены · Research";
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning(error.Message);
                exportStatus = "Сохранение не удалось. Повторите попытку.";
            }
        }

        void RefreshReadings()
        {
            if (telemetry == null) return;
            var r = session.Reading;
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            telemetry.text = string.Format(culture,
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
            status.text = phase + (warning ? session.Acknowledged ? "\nНизкий заряд подтверждён" : "\nНизкий заряд аккумулятора" : "\nБПЛА на площадке");
            if (acknowledge != null) acknowledge.interactable = warning && !session.Acknowledged;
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
            if (action != null) button.onClick.AddListener(() => action());
            var label = Label(title, 0, 0, width, 50, 19, primary ? Ink : action != null ? Color.white : Muted, primary);
            label.rectTransform.SetParent(root, false);
            label.rectTransform.anchoredPosition = new Vector2(16, 0);
            label.rectTransform.sizeDelta = new Vector2(width - 32, 50);
            return button;
        }
    }
}
