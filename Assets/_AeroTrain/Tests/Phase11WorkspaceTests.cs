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
    public sealed class Phase11WorkspaceTests
    {
        [UnityTest]
        public IEnumerator ReviewWorkspaceKeepsPilotBlockedAndPreservesTheCampaign()
        {
            string root = Path.Combine(Path.GetTempPath(), "AeroTrain-control-" + Guid.NewGuid().ToString("N"));
            TrainingInterface.ValidationRootOverride = root;
            TrainingInterface.CampaignRootOverride = root;
            InputModeManager.Select(OperatorMode.Desktop, false);
            var scenario = ScriptableObject.CreateInstance<ScenarioDefinition>();
            try
            {
                var session = new TrainingSession(scenario);
                session.Prepare();
                session.StartOrResume();
                session.Tick(2);
                session.Finish();
                session.Analyze();
                string fixtures = SessionExport.Save(session, Path.Combine(root, "fixtures"), "test");
                string inbox = Path.Combine(root, "ExpertInbox");
                Directory.CreateDirectory(inbox);
                string imported = Path.Combine(inbox, "report.json");
                File.Copy(Path.Combine(fixtures, "report.json"), imported);
                byte[] original = File.ReadAllBytes(imported);

                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                Press("Исследовательский режим");
                Press("Исследовательский центр");
                Press("Контроль исследования");
                Assert.That(Button("Запустить участников").interactable, Is.False);
                yield return Capture("Research-Readiness");
                Press("Протоколы");
                Press("Создать черновик");
                Press("Зафиксировать для рассмотрения");
                Assert.That(Object.FindObjectsByType<Text>().Any(t => t.text.Contains(ProtocolRegistry.Review)), Is.True);
                yield return Capture("Protocol-Registry");
                Press("Доказательства навыков");
                yield return Capture("Evidence-Reliability");
                Press("Эксперт");
                Press("Открыть очередь");
                Press("Воспроизвести");
                Object.FindObjectsByType<InputField>().Single(f => f.name == "Код эксперта").text = "fixture-reviewer";
                Object.FindObjectsByType<InputField>().Single(f => f.name == "Обоснование").text = "Проверочная запись для теста интерфейса.";
                Press("Сохранить разметку");
                var exports = Directory.GetFiles(Path.Combine(root, "ExpertReviews"), "*.json");
                Assert.That(File.ReadAllText(exports.Single()), Does.Contain("fixture-reviewer").And.Contain("replay_opened"));
                CollectionAssert.AreEqual(original, File.ReadAllBytes(imported));
                yield return Capture("Expert-Workspace");
                Press("Пилот A/B");
                yield return Capture("Pilot-Study");
                Press("Целостность данных");
                yield return Capture("Dataset-Integrity");
                Press("Аппаратный статус");
                yield return Capture("Hardware-Status");
                Press("Сводка доказательств");
                yield return Capture("Validation-Summary");
                Press("К панели обучаемого");
                Press("Карта навыков");
                Press("Достаточность доказательств");
                Assert.That(Object.FindObjectsByType<Text>().Any(t => t.text.Contains("Недостаточно наблюдений")), Is.True);
                Assert.That(ScenarioHistory.Load(root), Is.Empty);
            }
            finally
            {
                Object.Destroy(scenario);
                TrainingInterface.ValidationRootOverride = null;
                TrainingInterface.CampaignRootOverride = null;
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        static Button Button(string name) => Object.FindObjectsByType<Button>().Single(b => b.name == name);

        static void Press(string name)
        {
            var button = Button(name);
            Assert.That(button.interactable, Is.True, name);
            button.onClick.Invoke();
        }

        static IEnumerator Capture(string name)
        {
            string folder = Path.GetFullPath("Logs/Phase11Screenshots");
            if (!Directory.Exists(folder)) yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return null;
        }
    }
}
