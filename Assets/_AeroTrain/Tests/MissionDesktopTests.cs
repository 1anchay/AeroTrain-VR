using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AeroTrain.Tests
{
    public sealed class MissionDesktopTests
    {
        readonly List<string> reports = new();
        Mouse pointer;
        TrainingInterface ui;

        [TearDown]
        public void RemoveGeneratedReports()
        {
            foreach (var dir in reports)
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            reports.Clear();
        }

        [UnityTest]
        public IEnumerator AllMissionsRespondToDesktopPointerEvents()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
#if UNITY_EDITOR
            var routing = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            pointer = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return Open(3, "Осмотр зоны обслуживания ангара");
                yield return Click("Подсказка");
                yield return InspectPoint(0);
                yield return Capture("Hangar-HUD");
                yield return InspectPoint(1);
                yield return InspectPoint(2);
                yield return Finish(true, "Hangar-Report");
                yield return Click("Новая сессия");
                Assert.That(ui.Session.Progress.Hints, Is.Zero);
                Assert.That(ui.Session.CurrentObjective, Is.EqualTo(ObjectiveTrigger.InspectAircraft));
                yield return Click("В меню");

                yield return Open(4, "Проверка учебной территории", true);
                Assert.That(ui.Session.LayoutVariant, Is.EqualTo(1));
                Assert.That(GameObject.Find("Ограждение 1").transform.position.x, Is.EqualTo(.9f).Within(.015));
                yield return InspectPoint(0);
                yield return Capture("Territory-HUD");
                yield return InspectPoint(1);
                yield return InspectPoint(2);
                yield return Finish(true);
                yield return Click("В меню");

                yield return Open(5, "Техническое предупреждение");
                yield return InspectPoint(0);
                ui.Session.Tick(17);
                yield return null;
                yield return Capture("Warning-HUD");
                yield return Click("Подтвердить сигнал");
                yield return Click("Снизить нагрузку");
                ui.Session.Tick(.12);
                yield return Click("При любой нагрузке");
                yield return Click("При постоянной мощности");
                yield return Finish(true, "Warning-Report");
                Assert.That(ui.Session.Result.errors, Is.EqualTo(1));
            }
            finally
            {
                InputSystem.RemoveDevice(pointer);
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = routing;
#endif
            }
        }

        [UnityTest]
        public IEnumerator IndustrialSiteAndMissionsRespondToDesktopInput()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
#if UNITY_EDITOR
            var routing = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            pointer = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                yield return Click("Учебные локации");
                yield return Click("Промышленно-логистический комплекс");
                yield return Capture("Location-Catalog", "Phase07");
                yield return Click("Пасмурная погода");
                yield return Click("Ознакомиться с локацией");
                yield return null;
                yield return null;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("IndustrialLogistics"));
                ui = Object.FindAnyObjectByType<TrainingInterface>();
                Assert.That(ui.Session.EnvironmentId, Is.EqualTo("overcast"));
                Assert.That(RenderSettings.fogDensity, Is.EqualTo(EnvironmentProfile.Find("overcast").fogDensity));
                yield return Click("Бортовая камера");
                Assert.That(ui.onboard.enabled, Is.True);
                yield return Click("В меню");

                yield return Open(2, "Ориентирование в логистическом комплексе");
                Assert.That(ui.Session.EnvironmentId, Is.EqualTo(EnvironmentProfile.Clear));
                yield return InspectPoint(0);
                yield return InspectPoint(1);
                yield return InspectPoint(2);
                yield return Click("Контрольный список");
                yield return Click("На перроне у склада");
                yield return Click("К панели станции");
                yield return Finish(true);
                yield return Capture("Orientation-Report", "Phase07");
                yield return Click("В меню");

                yield return Open(5, "Техническое состояние при тумане", start: false);
                Assert.That(ui.Session.ControlMode, Is.False);
                Assert.That(ui.Session.EnvironmentId, Is.EqualTo("morning-fog"));
                yield return Click("В меню");
                yield return Open(5, "Техническое состояние при тумане", control: true);
                Assert.That(ui.Session.ControlMode, Is.True);
                Assert.That(ui.Session.EnvironmentId, Is.EqualTo("morning-fog"));
                yield return InspectPoint(0);
                ui.Session.Tick(17);
                yield return null;
                yield return Capture("Fog-HUD", "Phase07");
                yield return Click("Подтвердить сигнал");
                yield return Click("Снизить нагрузку");
                ui.Session.Tick(.12);
                yield return Click("При любой нагрузке");
                yield return Click("При постоянной мощности");
                yield return Finish(true);
                Assert.That(ui.Session.Result.initialErrors, Is.EqualTo(1));
                Assert.That(ui.Session.Result.corrections, Is.EqualTo(1));
                yield return Capture("Fog-Report", "Phase07");
            }
            finally
            {
                InputSystem.RemoveDevice(pointer);
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = routing;
#endif
            }
        }

        [UnityTest]
        public IEnumerator NewCampaignCompletesAllStagesFromDesktop()
        {
            string root = Path.Combine(Path.GetTempPath(), "AeroTrain-campaign-" + System.Guid.NewGuid().ToString("N"));
            TrainingInterface.CampaignRootOverride = root;
            InputModeManager.Select(OperatorMode.Desktop, false);
#if UNITY_EDITOR
            var routing = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            pointer = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                yield return Click("Программа подготовки");
                Assert.That(ReadProgress().CompletedCount, Is.Zero);
                yield return Click("6  ·", true);
                Assert.That(Object.FindObjectsByType<Button>().Single(b => b.name == "Открыть занятие").interactable, Is.False);
                yield return Capture("Campaign-Locked", "Phase08");

                foreach (var stage in TrainingProgram.Stages)
                foreach (string id in stage.Required)
                {
                    yield return Click("Продолжить обучение");
                    yield return Click("Перейти на полигон");
                    yield return null;
                    yield return null;
                    ui = Object.FindAnyObjectByType<TrainingInterface>();
                    Assert.That(ui.Session.Scenario.scenarioId, Is.EqualTo(id));
                    Assert.That(ui.Session.InputMode, Is.EqualTo("desktop"));
                    Assert.That(Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>().Length, Is.EqualTo(1));
                    Assert.That(new[] { ui.observer, ui.inspection }.Count(c => c != null && c.enabled), Is.EqualTo(1));
                    if (id == "training-ground-intro")
                    {
                        yield return Click("Осмотреть БПЛА");
                        yield return Click("Запустить сессию");
                        ui.Session.Tick(20);
                        yield return null;
                        yield return Click("Подтвердить предупреждение");
                    }
                    else if (!ui.Session.Scenario.IsMission)
                        yield return RunCampaignPractice(id);
                    else
                        yield return RunCampaignMission(id);
                    var attempted = ui.Session;
                    yield return Click("Завершить");
                    Assert.That(ReadProgress().Passed(id), Is.True, id + ": " + string.Join(", ", attempted.Events.Select(e => e.action)));
                    if (id == TrainingProgram.Exam)
                    {
                        var report = ReadProgress().Attempts(id).Single();
                        Assert.That(report.program_level, Is.EqualTo(6));
                        Assert.That(report.training_path, Is.EqualTo("campaign"));
                        Assert.That(report.location_id, Is.EqualTo("industrial-logistics"));
                        Assert.That(report.environment_id, Is.EqualTo("evening-dusk"));
                        Assert.That(report.assessment_result.objectivesMet, Is.EqualTo(11));
                        Assert.That(report.assessment_result.initialErrors, Is.EqualTo(1));
                        Assert.That(report.assessment_result.corrections, Is.EqualTo(1));
                        Assert.That(ScenarioReplay.Verify(report).matches, Is.True);
                        Assert.That(File.ReadLines(Path.Combine(root, "Training", report.experimentId, "telemetry.csv")).First(),
                            Does.EndWith("program_level,training_path,program_version,location_id,environment_id"));
                        yield return Capture("Exam-Report", "Phase08");
                    }
                    yield return Click("К программе");
                    yield return null;
                    yield return null;
                }
                Assert.That(ReadProgress().CompletedCount, Is.EqualTo(7));
                Assert.That(ReadProgress().AttemptCount, Is.EqualTo(11));
                yield return Capture("Campaign-Complete", "Phase08");
                yield return Click("Итоговый профиль");
                Assert.That(Object.FindObjectsByType<Text>().Any(t => t.text == "Итоговый профиль подготовки"), Is.True);
                yield return Click("6");
                yield return Capture("Campaign-Profile", "Phase08");

                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                yield return Click("Программа подготовки");
                Assert.That(ReadProgress().CompletedCount, Is.EqualTo(7));
                yield return Click("Начать заново");
                yield return Click("Отмена");
                Assert.That(ReadProgress().CompletedCount, Is.EqualTo(7));
                yield return Click("Начать заново");
                yield return Click("Начать заново");
                Assert.That(ReadProgress().CompletedCount, Is.Zero);
                Assert.That(ScenarioHistory.Load(root).Count, Is.EqualTo(11));
            }
            finally
            {
                TrainingInterface.CampaignRootOverride = null;
                if (Directory.Exists(root)) Directory.Delete(root, true);
                InputSystem.RemoveDevice(pointer);
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = routing;
#endif
            }

            CampaignProgress ReadProgress() => new(CampaignProfile.Load(root), ScenarioHistory.Load(root));
        }

        IEnumerator RunCampaignPractice(string id)
        {
            if (id == "technical-preparation")
            {
                yield return Answer("С осмотра и сверки телеметрии");
                yield return Click("Осмотреть БПЛА");
                yield return Click("Начать практику");
                ui.Session.Tick(3.1);
                yield return Answer("Заряд, %");
            }
            else if (id == TrainingProgram.FlightLesson)
            {
                yield return Click("Осмотреть БПЛА");
                yield return Click("Начать практику");
                ui.Session.Tick(.78, new FlightInput(1, 0, .5, 0));
                yield return Click("Бортовая камера");
                ui.Session.Tick(1.3, new FlightInput(-1, 0, 0, 0));
                Assert.That(ui.Session.Flight.Airborne, Is.False);
                for (int i = 0; i < 2; i++) yield return Click("Сменить нагрузку");
                ui.Session.Tick(17);
                yield return null;
                yield return Click("Подтвердить низкий заряд");
                Assert.That(ui.Session.GuidedStep, Is.EqualTo(7));
            }
            else if (id == "civil-inspection")
            {
                yield return Answer("Служебный автомобиль");
                yield return Click("Начать практику");
                ui.Session.Tick(.1);
                yield return Click("Бортовая камера");
                yield return Click("Контрольный список");
                yield return Click("Подтвердить кадр");
                yield return Click("Оранжевые дорожные ограждения");
                yield return Click("К панели станции");
            }
            else
            {
                Assert.That(id, Is.EqualTo("energy-monitoring"));
                yield return Answer("Заряд, прогноз и предупреждения");
                yield return Click("Начать практику");
                ui.Session.Tick(1);
                yield return Answer("При постоянной мощности");
                ui.Session.Tick(7);
                yield return null;
                yield return Click("Подтвердить низкий заряд");
            }
        }

        IEnumerator RunCampaignMission(string id)
        {
            bool exam = id == TrainingProgram.Exam;
            yield return Click("Осмотреть БПЛА");
            if (exam)
            {
                Assert.That(ui.Session.ReadyToStart, Is.False);
                yield return Click("Проверить условия");
                yield return Click("Учитывать только номер метки");
                yield return Click("Проверить условия");
                yield return Click("Сверить объект и ориентир в кадре");
                yield return Click("Проверить задание");
                yield return Click("Наблюдения и проверка питания");
            }
            if (id == "territory-check") yield return Click("Раскладка А");
            yield return Click("Начать задание");
            for (int i = 0; i < ui.Session.Scenario.missionPoints.Length; i++) yield return InspectPoint(i);
            if (id == "industrial-orientation") yield return Answer("На перроне у склада");
            if (exam)
            {
                yield return Answer("Погрузчик у склада");
                ui.Session.Tick(1.2);
                yield return Click("Интерпретировать телеметрию");
                yield return Click("Заряд, %");
                yield return Capture("Exam-Telemetry", "Phase08");
            }
            if (ui.Session.CurrentObjective != ObjectiveTrigger.AcknowledgeWarning) yield break;
            ui.Session.Tick(17);
            yield return null;
            if (exam) yield return Capture("Exam-Warning", "Phase08");
            yield return Click("Подтвердить сигнал");
            yield return Click("Снизить нагрузку");
            ui.Session.Tick(.12);
            yield return Click("При постоянной мощности");
        }

        IEnumerator Answer(string answer)
        {
            yield return Click("Контрольный список");
            yield return Click(answer);
            yield return Click("К панели станции");
        }

        [UnityTest]
        public IEnumerator AdaptiveDashboardRecommendsAndComparesARepeatedAttempt()
        {
            string root = Path.Combine(Path.GetTempPath(), "AeroTrain-adaptive-" + System.Guid.NewGuid().ToString("N"));
            TrainingInterface.CampaignRootOverride = root;
            InputModeManager.Select(OperatorMode.Desktop, false);
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                Press("Панель обучаемого");
                Assert.That(Object.FindObjectsByType<Text>().Any(t => t.text.StartsWith("Попыток пока нет")), Is.True);
                Press("К программе");
                Press("Продолжить обучение");
                Press("Перейти на полигон");
                yield return null;
                yield return null;
                Press("Запустить сессию");
                Press("Завершить");
                Press("Разбор инструктора");
                yield return Capture("Instructor-Feedback", "Phase09");
                Press("Назад");
                Press("К программе");
                yield return null;
                yield return null;
                Press("Рекомендуемые занятия");
                yield return Capture("Adaptive-Recommendations", "Phase09");
                Press("Открыть упражнение");
                Press("Перейти на полигон");
                yield return null;
                yield return null;
                ui = Object.FindAnyObjectByType<TrainingInterface>();
                Assert.That(ui.Session.RecommendationRule, Is.EqualTo("required-exercise"));
                Assert.That(ui.Session.RecommendationSources.Length, Is.EqualTo(1));
                Press("Осмотреть БПЛА");
                Press("Запустить сессию");
                ui.Session.Tick(20);
                yield return null;
                Press("Подтвердить предупреждение");
                Press("Завершить");
                Press("К программе");
                yield return null;
                yield return null;
                yield return Capture("Training-Progress", "Phase09");
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                Press("Панель обучаемого");
                yield return Capture("Operator-Dashboard", "Phase09");
                Press("Карта навыков");
                yield return Capture("Skill-Profile", "Phase09");
                Press("Сравнение попыток");
                yield return Capture("Attempt-Comparison", "Phase09");
                var history = ScenarioHistory.Load(root);
                Assert.That(history.Count, Is.EqualTo(2));
                Assert.That(history[0].schema_version, Is.EqualTo(5));
                Assert.That(history[0].recommendation_sources, Does.Contain(history[1].experimentId));
                Assert.That(Object.FindObjectsByType<Text>().Any(t => t.text.Contains("Попыток 2")), Is.True);
            }
            finally
            {
                TrainingInterface.CampaignRootOverride = null;
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }

            static void Press(string title)
            {
                var button = Object.FindObjectsByType<Button>().Single(b => b.name == title);
                Assert.That(button.interactable, Is.True, title);
                button.onClick.Invoke();
            }
        }

        IEnumerator Open(int level, string title, bool layout = false, bool control = false, bool start = true)
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            yield return Click("Практические сценарии");
            yield return Click("Уровень " + level, true);
            yield return Click(title);
            yield return Click("Открыть брифинг");
            if (control) yield return Click("Стандартный режим");
            yield return Click("Перейти на полигон");
            yield return null;
            yield return null;
            ui = Object.FindAnyObjectByType<TrainingInterface>();
            Assert.That(ui.Session.InputMode, Is.EqualTo("desktop"));
            if (!start) yield break;
            if (layout) yield return Click("Раскладка А");
            yield return Click("Осмотреть БПЛА");
            yield return Click("Начать задание");
            Assert.That(ui.onboard.enabled, Is.True);
        }

        IEnumerator InspectPoint(int index)
        {
            var point = ui.Session.Scenario.missionPoints[index];
            var target = GameObject.Find(point.sceneObject).GetComponentInChildren<Renderer>().bounds.center;
            var direction = target - ui.onboard.transform.position;
            float desired = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(ui.onboard.transform.eulerAngles.y, desired);
            if (Mathf.Abs(delta) >= 1.6f)
                ui.Session.Tick(Mathf.Abs(delta) / 80, new FlightInput(0, 0, 0, Mathf.Sign(delta)));
            yield return null;
            yield return null;
            yield return Click("Точка " + (index + 1));
            Assert.That(ui.Session.Progress.Met(point.trigger), Is.True);
        }

        IEnumerator Finish(bool success, string screenshot = null)
        {
            string root = Path.Combine(Application.persistentDataPath, "Training", ui.Session.Id);
            reports.Add(root);
            yield return Click("Завершить");
            Assert.That(ui.Session.Result.completed, Is.EqualTo(success));
            Assert.That(File.Exists(Path.Combine(root, "telemetry.csv")), Is.True);
            var report = JsonUtility.FromJson<SessionExport.Report>(File.ReadAllText(Path.Combine(root, "report.json")));
            Assert.That(report.assessment_result.objectives.All(o => o.completed), Is.True);
            Assert.That(report.layout_variant, Is.EqualTo(ui.Session.LayoutVariant));
            Assert.That(report.statistics_eligible, Is.False);
            Assert.That(ScenarioReplay.Verify(report).matches, Is.True);
            if (screenshot != null) yield return Capture(screenshot);
        }

        IEnumerator Click(string name, bool prefix = false)
        {
            var button = Object.FindObjectsByType<Button>().SingleOrDefault(b => prefix ? b.name.StartsWith(name) : b.name == name);
            Assert.That(button, Is.Not.Null, name);
            Assert.That(button.interactable, Is.True, name);
            var rect = (RectTransform)button.transform;
            var position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            InputSystem.QueueStateEvent(pointer, new MouseState { position = position });
            yield return null;
            InputSystem.QueueStateEvent(pointer, new MouseState { position = position }.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(pointer, new MouseState { position = position });
            yield return null;
        }

        static IEnumerator Capture(string name, string phase = "Phase06")
        {
            string folder = $"Logs/{phase}Screenshots";
            if (!Directory.Exists(folder)) yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(folder, name + ".png")));
            yield return null;
        }
    }
}
