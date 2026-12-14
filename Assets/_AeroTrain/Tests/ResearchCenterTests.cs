using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AeroTrain.Tests
{
    public sealed class ResearchCenterTests
    {
        [UnityTest]
        public IEnumerator ResearchCenterImportsRunsResumesAndExportsWithoutCampaignData()
        {
            string root = Path.Combine(Path.GetTempPath(), "AeroTrain-validation-" + Guid.NewGuid().ToString("N"));
            TrainingInterface.ValidationRootOverride = root;
            TrainingInterface.CampaignRootOverride = root;
            InputModeManager.Select(OperatorMode.Desktop, false);
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                Center();
                yield return Capture("Research-Center");
                Press("Модели");
                Press("Запустить модельные проверки");
                Assert.That(HasText("motion-origin  ·  PASS"), Is.True);
                yield return Capture("Model-Validation");
                Press("Наборы данных");
                Press("Импортировать синтетический пример");
                Assert.That(HasText("synthetic-demo-1"), Is.True);
                yield return Capture("Dataset-Import");
                Press("Рассчитать отклонения примера");
                Assert.That(HasText("synthetic-import-voltage  ·  NOT RUN"), Is.True);
                yield return Capture("Validation-Summary");
                Press("Чувствительность");
                Press("Рассчитать чувствительность");
                Assert.That(HasText("Критическое нарушение"), Is.True);
                yield return Capture("Sensitivity-Analysis");
                Press("Эксперимент");
                Press("Открыть синтетическую демонстрацию");
                Press("Ознакомление");
                Press("Исходная проверка");
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                Center();
                Press("Модели");
                Press("Запустить модельные проверки");
                Press("Чувствительность");
                Press("Рассчитать чувствительность");
                Press("Эксперимент");
                Press("Открыть синтетическую демонстрацию");
                Assert.That(HasText("Этапов 2/6"), Is.True);
                foreach (string step in ResearchExperiment.Stages.Skip(2)) Press(step);
                yield return Capture("Experimental-Protocol");
                Press("Сводка и экспорт");
                Press("Экспортировать отчёт JSON");
                var exported = Directory.GetFiles(Path.Combine(root, "Exports"), "*.json").Single();
                Assert.That(File.ReadAllText(exported), Does.Contain("\"statistics_eligible\": false"));
                Assert.That(ScenarioHistory.Load(root), Is.Empty);
                yield return Capture("Research-Report");
                Press("В меню");
                Press("Начать обучение");
                Press("Перейти на полигон");
                yield return null;
                yield return null;
                Press("Диагностика ввода");
                yield return new WaitForSecondsRealtime(.25f);
                Assert.That(HasText("Карты ·"), Is.True);
                yield return Capture("Input-Diagnostics");
            }
            finally
            {
                TrainingInterface.ValidationRootOverride = null;
                TrainingInterface.CampaignRootOverride = null;
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        static bool HasText(string value) => Object.FindObjectsByType<Text>().Any(t => t.text.Contains(value));
        static void Center() { Press("Исследовательский режим"); Press("Исследовательский центр"); }
        static void Press(string title)
        {
            var button = Object.FindObjectsByType<Button>().Single(b => b.name == title);
            Assert.That(button.interactable, Is.True, title);
            button.onClick.Invoke();
        }

        static IEnumerator Capture(string name)
        {
            string folder = Path.GetFullPath("Logs/Phase10Screenshots");
            if (!Directory.Exists(folder)) yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return null;
        }
    }
}
