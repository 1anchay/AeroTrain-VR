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
    public sealed class FlightPracticeTests
    {
        [UnityTest]
        public IEnumerator PracticeAndResearchUseTheirNormalMenus()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Click("Исследовательский режим");
            Click("Запустить сравнение");
            Click("Экспорт JSON и CSV");
            yield return Capture("EnergyResearch");
            Click("В меню");
            Click("Практические сценарии");
            Click("Уровень 1", true);
            Click(TrainingInterface.PracticeTitle);
            Click("Открыть брифинг");
            Click("Перейти на полигон");
            yield return null;
            yield return null;
            var ui = Object.FindAnyObjectByType<TrainingInterface>();
            var session = ui.Session;
            Assert.That(session.HasFlight, Is.True);
            Assert.That(session.BatteryVersion, Is.EqualTo(EnergyBattery.ModelVersion));
            var aircraft = ui.onboard.transform.parent.parent;
            var rotor = aircraft.Find("Rotor1");
            Assert.That(rotor, Is.Not.Null);
            var originalPosition = aircraft.position;
            var originalRotation = rotor.localRotation;
            Click("Осмотреть БПЛА");
            Click("Начать практику");
            Click("Бортовая камера");
            Click("Вверх");
            yield return new WaitForSecondsRealtime(.45f);
            Click("Вперёд");
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(session.Flight.y, Is.GreaterThan(.05));
            Assert.That(session.Flight.z, Is.GreaterThan(.02));
            Assert.That(aircraft.position.y, Is.GreaterThan(originalPosition.y));
            Assert.That(Quaternion.Angle(originalRotation, rotor.localRotation), Is.GreaterThan(1));
            Click("Сменить нагрузку");
            session.Tick(20);
            yield return Capture("FlightTelemetry");
            Click("Подтвердить низкий заряд");
            Click("Пауза");
            var paused = session.Reading;
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(session.Reading, Is.EqualTo(paused));
            Click("Завершить");
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Analysis));
            Assert.That(session.Score, Is.EqualTo(4));
            var folder = Path.Combine(Application.persistentDataPath, "Research", session.Id);
            Assert.That(File.ReadAllLines(Path.Combine(folder, "telemetry.csv"))[0], Does.Contain("power_w,energy_wh"));
            Assert.That(File.ReadAllText(Path.Combine(folder, "report.json")), Does.Contain("training-motion-1"));
            yield return Capture("FlightReport");
            Click("Новая сессия");
            Assert.That(aircraft.position, Is.EqualTo(originalPosition));
            Assert.That(ui.Session.Reading.energyWh, Is.Zero);
        }

        static void Click(string name, bool prefix = false)
        {
            var button = Object.FindObjectsByType<Button>().Single(b => prefix ? b.name.StartsWith(name) : b.name == name);
            Assert.That(button.interactable, Is.True, name);
            button.onClick.Invoke();
        }

        static IEnumerator Capture(string name)
        {
            const string folder = "Temp/AeroTrainScreenshots";
            yield return new WaitForSecondsRealtime(1);
            if (!Directory.Exists(folder)) yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(folder, name + ".png")));
            yield return null;
        }
    }
}
