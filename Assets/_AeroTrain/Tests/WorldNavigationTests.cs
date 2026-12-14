using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AeroTrain.Tests
{
    public sealed class WorldNavigationTests
    {
        [UnityTest]
        public IEnumerator LocationPickerOpensAnExistingScenarioWithoutVr()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Click("Учебные локации");
            Assert.That(Object.FindObjectsByType<RawImage>().Any(image => image.texture != null), Is.True);
            Click("Выбрать сценарий");
            Click("Уровень 1", true);
            Click("Техническая подготовка");
            Click("Открыть брифинг");
            Click("Перейти на полигон");
            yield return null;
            yield return null;

            var ui = Object.FindAnyObjectByType<TrainingInterface>();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(TrainingLocation.DefaultScene));
            Assert.That(ui.Session.InputMode, Is.EqualTo("desktop"));
            Assert.That(Object.FindAnyObjectByType<WorldAudio>(), Is.Not.Null);
            Assert.That(Resources.Load<AudioClip>("WorldAudio/Alert"), Is.Not.Null);
            Click("Бортовая камера");
            Assert.That(ui.onboard.enabled, Is.True);
            Assert.That(ui.onboard.targetTexture, Is.Not.Null);
            Assert.That(ui.Session.Reading.chargePercent, Is.EqualTo(70).Within(1e-9));
        }

        static void Click(string label, bool prefix = false)
        {
            var button = Object.FindObjectsByType<Button>().Single(b => prefix ? b.name.StartsWith(label) : b.name == label);
            Assert.That(button.interactable, Is.True, label);
            button.onClick.Invoke();
        }
    }
}
