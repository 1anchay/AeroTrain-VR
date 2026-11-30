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

        IEnumerator Open(int level, string title, bool layout = false)
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            yield return Click("Практические сценарии");
            yield return Click("Уровень " + level, true);
            yield return Click(title);
            yield return Click("Открыть брифинг");
            yield return Click("Перейти на полигон");
            yield return null;
            yield return null;
            ui = Object.FindAnyObjectByType<TrainingInterface>();
            Assert.That(ui.Session.InputMode, Is.EqualTo("desktop"));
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
            InputSystem.QueueStateEvent(pointer, new MouseState { position = position });
            yield return null;
        }

        static IEnumerator Capture(string name)
        {
            const string folder = "Logs/Phase06Screenshots";
            if (!Directory.Exists(folder)) yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(folder, name + ".png")));
            yield return null;
        }
    }
}
