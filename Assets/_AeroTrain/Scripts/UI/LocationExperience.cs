using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        static TrainingLocation pendingFreeLocation;
        static EnvironmentProfile pendingEnvironment;
        static bool pendingControl;
        TrainingLocation freeLocation;
        EnvironmentProfile activeEnvironment;
        bool briefingControl;
        int environmentSelection;

        void ShowLocations() => ShowLocations(TrainingLocation.LoadAvailable().FirstOrDefault());

        void ShowLocations(TrainingLocation selected)
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Учебные локации", 65, 51, 1310, 75, 55, Color.white, true);
            var locations = TrainingLocation.LoadAvailable();
            for (int i = 0; i < locations.Length; i++)
            {
                var choice = locations[i];
                Action(choice.title, 65, 160 + i * 62, 355, () => { environmentSelection = 0; ShowLocations(choice); }, choice == selected);
            }
            Action("В меню", 65, 801, 350, () => ShowMenu(false));
            if (selected == null)
            {
                Label("Нет доступных локаций.", 65, 355, 1300, 70, 28, Muted);
                return;
            }

            var conditions = EnvironmentProfile.Load();
            var exercises = ScenarioCatalog.Load(scenario).Scenarios.Where(s => s.locationId == selected.locationId).ToArray();
            Label("Упражнения", 65, 303, 355, 37, 21, Accent, true);
            for (int i = 0; i < exercises.Length; i++)
                Label(exercises[i].title, 65, 351 + i * 58, 355, 54, 17, Muted);
            Plate(447, 156, 929, 604, Surface);
            LocationImage(selected, 468, 177, 887, 282);
            Label(selected.title, 468, 478, 887, 41, 33, Color.white, true);
            Label(selected.description, 468, 524, 887, 55, 21, Muted);
            if (exercises.Length > 0)
                Label($"Упражнений {exercises.Length}  ·  Предварительный индекс {exercises.Min(s => s.ComplexityIndex):F2}–{exercises.Max(s => s.ComplexityIndex):F2}",
                    468, 585, 887, 36, 19, Color.white);
            Label("Свободное ознакомление", 468, 624, 887, 32, 19, Accent, true);
            if (conditions.Length > 0)
            {
                var profile = conditions[environmentSelection % conditions.Length];
                int width = 212;
                for (int i = 0; i < conditions.Length; i++)
                {
                    int selection = i;
                    var choice = conditions[i];
                    Action(choice.title, 468 + i * 222, 672, width, () =>
                    {
                        environmentSelection = selection;
                        ShowLocations(selected);
                    }, profile == choice);
                }
                Action("Ознакомиться с локацией", 896, 801, 480, () => EnterFreeLocation(selected, profile), true);
            }
            Action("Выбрать сценарий", 447, 801, 426, () => OpenScenarioCatalog(selected));
        }

        void EnterFreeLocation(TrainingLocation location, EnvironmentProfile profile)
        {
            pendingFreeLocation = location;
            pendingEnvironment = profile;
            pendingScenario = null;
            pendingPath = TrainingPath.Practice;
            pendingProfile = null;
            pendingRecommendation = null;
            pendingAdaptation = null;
            pendingControl = false;
            SceneManager.LoadScene(location.sceneName);
        }

        void ApplyLocation()
        {
            freeLocation = pendingFreeLocation;
            pendingFreeLocation = null;
            activeEnvironment = pendingEnvironment;
            pendingEnvironment = null;
            if (activeEnvironment == null && (scenario.environmentId != EnvironmentProfile.Clear || gameObject.scene.name == "IndustrialLogistics"))
                activeEnvironment = EnvironmentProfile.Find(scenario.environmentId);
            if (activeEnvironment != null)
                gameObject.AddComponent<EnvironmentView>().Apply(activeEnvironment);
        }

        void ShowFreeStation()
        {
            NewPage();
            desktop?.Capture(false);
            Plate(32, 28, 700, 112, Ink);
            Label(freeLocation.title, 52, 39, 650, 45, 28, Color.white, true);
            Label(activeEnvironment.title + "  ·  " + activeEnvironment.timeOfDay, 52, 85, 650, 40, 22, Accent);
            if (viewingCamera)
            {
                var image = Rect(page, "Бортовой обзор", 440, 245, 560, 315).gameObject.AddComponent<UnityEngine.UI.RawImage>();
                image.texture = feed;
                image.raycastTarget = false;
            }
            Plate(32, 780, 1376, 82, Ink);
            if (desktop != null) Action("Осмотреть площадку", 55, 798, 310, LeaveStation, true);
            Action(viewingCamera ? "Скрыть камеру" : "Бортовая камера", 382, 798, 292, ToggleFeed);
            Action("В меню", 1115, 798, 270, ReturnToMenu);
        }

        void ShowSoundChannels()
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Каналы звука", 125, 95, 1200, 100, 65, Color.white, true);
            AudioSetting("AmbienceVolume", "Окружение", OperatorPreferences.AmbienceVolume, 260);
            AudioSetting("AircraftVolume", "Аппарат", OperatorPreferences.AircraftVolume, 340);
            AudioSetting("InterfaceVolume", "Интерфейс и уведомления", OperatorPreferences.InterfaceVolume, 420);
            Action("К настройкам", 125, 718, 540, ShowSettings);
        }

        void AudioSetting(string key, string title, float value, int y)
        {
            Label($"{title}  ·  {value:P0}", 205, y, 397, 50, 23, Color.white);
            Action("−", 125, y, 60, () => Change(-.1f));
            Action("+", 605, y, 60, () => Change(.1f));

            void Change(float offset)
            {
                OperatorPreferences.Save(key, Mathf.Clamp01(value + offset));
                ShowSoundChannels();
            }
        }
    }
}
