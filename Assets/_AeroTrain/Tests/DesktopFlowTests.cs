using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AeroTrain.Tests
{
    public sealed class DesktopFlowTests
    {
        [UnityTest]
        public IEnumerator MenuGroundSessionAndReport()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            yield return Capture("MainMenu");
            Click("Начать обучение");
            Assert.That(Object.FindObjectsByType<Text>().Any(t => t.text == "Брифинг"));
            Click("Перейти на полигон");
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("TrainingGround"));
            var ui = Object.FindAnyObjectByType<TrainingInterface>();
            Assert.That(ui.Session.Phase, Is.EqualTo(SessionPhase.Preparation));
            Assert.That(XrConsole.IsTracking, Is.False, "Run this desktop test with the headset inactive.");
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                Assert.That(root.GetComponentsInChildren<Component>(true).All(c => c != null), Is.True, root.name);
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    Assert.That(renderer.sharedMaterials.All(m => m != null && m.shader != null
                        && m.shader.isSupported && m.shader.name != "Hidden/InternalErrorShader"), Is.True, renderer.name);
            }

            var car = GameObject.Find("Служебный автомобиль").GetComponent<BoxCollider>().size;
            Assert.That(car.y, Is.InRange(1f, 2.5f));
            Assert.That(Mathf.Max(car.x, car.z), Is.EqualTo(4.55f).Within(.01f));
            yield return Capture("TrainingGround");
            Click("Осмотреть БПЛА");
            Assert.That(ui.Session.Inspected, Is.True);
            yield return Capture("Quadcopter");
            Click("Бортовая камера");
            Assert.That(ui.onboard.enabled, Is.True);
            Click("Запустить сессию");
            Click("Пауза");
            Assert.That(ui.Session.Phase, Is.EqualTo(SessionPhase.Paused));
            Click("Продолжить");
            ui.Session.Tick(20);
            yield return null;
            Click("Подтвердить предупреждение");
            Click("Завершить");
            Assert.That(ui.Session.Phase, Is.EqualTo(SessionPhase.Analysis));
            Assert.That(ui.Session.Score, Is.EqualTo(3));
            string report = Path.Combine(Application.persistentDataPath, "Research", ui.Session.Id);
            Assert.That(File.Exists(Path.Combine(report, "report.json")), Is.True);
            Assert.That(File.Exists(Path.Combine(report, "telemetry.csv")), Is.True);
            yield return Capture("SessionReport");
            Click("Новая сессия");
            Assert.That(ui.Session.Phase, Is.EqualTo(SessionPhase.Preparation));
            Click("В меню");
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("MainMenu"));
        }

        static void Click(string buttonName)
        {
            var button = Object.FindObjectsByType<Button>()
                .Single(b => b.name == buttonName);
            Assert.That(button.interactable, Is.True, buttonName);
            button.onClick.Invoke();
        }

        static IEnumerator Capture(string name)
        {
            const string folder = "Temp/AeroTrainScreenshots";
            if (!Directory.Exists(folder)) yield break;
            yield return new WaitForSecondsRealtime(1);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(folder, name + ".png")));
            yield return null;
        }
    }
}
