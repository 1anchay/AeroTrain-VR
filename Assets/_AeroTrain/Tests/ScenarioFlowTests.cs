using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AeroTrain.Tests
{
    public sealed class ScenarioFlowTests
    {
        readonly List<string> generatedReports = new();

        [TearDown]
        public void RemoveGeneratedProgress()
        {
            foreach (string folder in generatedReports)
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            generatedReports.Clear();
        }

        [UnityTest]
        public IEnumerator ThreeScenarioExercisesCompleteThroughDesktopMenus()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;

            yield return Open("Техническая подготовка", 1, true);
            CheckAnswer("С осмотра и сверки телеметрии");
            Click("Осмотреть БПЛА");
            Click("Подсказки");
            Click("Вернуться");
            Click("Начать практику");
            Session.Tick(3.1);
            CheckAnswer("Заряд, %");
            yield return Finish("technical-preparation", 1, "ScenarioResults");

            yield return Open("Осмотр гражданского объекта", 2);
            CheckAnswer("Служебный автомобиль");
            Click("Начать практику");
            Session.Tick(.1);
            Click("Бортовая камера");
            yield return null;
            Click("Контрольный список");
            Assert.That(Object.FindObjectsByType<RectTransform>().Any(r => r.name == "Рамка объекта в бортовом кадре"), Is.True);
            Click("Подтвердить кадр");
            Assert.That(Session.Progress.Met(ObjectiveTrigger.ObserveTarget), Is.True, "car in onboard view");
            Click("Оранжевые дорожные ограждения");
            Click("К панели станции");
            yield return Finish("civil-inspection", 0);

            yield return Open("Контроль энергетического состояния", 3);
            CheckAnswer("Заряд, прогноз и предупреждения");
            Click("Начать практику");
            Session.Tick(1);
            CheckAnswer("При постоянной мощности");
            Session.Tick(7);
            yield return null;
            Click("Подтвердить низкий заряд");
            yield return Finish("energy-monitoring", 0);

            Click("Исследовательский режим");
            Click("Конфигурации сценариев");
            Assert.That(Object.FindObjectsByType<Text>().Any(t => t.text == "Сравнение конфигураций"), Is.True);
            Click("В лабораторию");
            Click("Повторные занятия и журналы");
            Click("Воспроизвести команды");
            Assert.That(Object.FindObjectsByType<Text>().Any(t => t.text == "Воспроизведение совпало с отчётом."), Is.True);
        }

        static TrainingSession Session => Object.FindAnyObjectByType<TrainingInterface>().Session;

        static IEnumerator Open(string title, int level, bool screenshot = false)
        {
            Click("Практические сценарии");
            Click("Уровень " + level, true);
            Click(title);
            if (screenshot) yield return Capture("ScenarioCatalog");
            Click("Открыть брифинг");
            Click("Перейти на полигон");
            yield return null;
            yield return null;
            Assert.That(Session.InputMode, Is.EqualTo("desktop"));
            Assert.That(Session.Progress, Is.Not.Null);
        }

        static void CheckAnswer(string answer)
        {
            Click("Контрольный список");
            Click(answer);
            Click("К панели станции");
        }

        IEnumerator Finish(string id, int hints, string screenshot = null)
        {
            var current = Session;
            generatedReports.Add(Path.Combine(Application.persistentDataPath, "Training", current.Id));
            Click("Завершить");
            Assert.That(current.Phase, Is.EqualTo(SessionPhase.Analysis));
            Assert.That(current.Result.completed, Is.True,
                string.Join("\n", current.Result.criteria.Select(c => c.explanation)));
            Assert.That(current.Result.hints, Is.EqualTo(hints));
            var saved = ScenarioHistory.Load(Application.persistentDataPath).Single(r => r.experimentId == current.Id);
            Assert.That(saved.scenarioId, Is.EqualTo(id));
            Assert.That(saved.assessment_result.completed, Is.True);
            if (screenshot != null) yield return Capture(screenshot);
            Click("В меню");
            yield return null;
            yield return null;
        }

        static void Click(string label, bool prefix = false)
        {
            var button = Object.FindObjectsByType<Button>().Single(b => prefix ? b.name.StartsWith(label) : b.name == label);
            Assert.That(button.interactable, Is.True, label);
            button.onClick.Invoke();
        }

        static IEnumerator Capture(string name)
        {
            const string folder = "Temp/AeroTrainScreenshots";
            if (!Directory.Exists(folder)) yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(folder, name + ".png")));
            yield return null;
        }
    }
}
