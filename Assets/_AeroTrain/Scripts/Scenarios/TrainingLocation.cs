using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AeroTrain
{
    public sealed class TrainingLocation : ScriptableObject
    {
        public const string DefaultScene = "TrainingGround";
        public string locationId = "training-ground";
        public string sceneName = DefaultScene;
        public string title = "Учебный полигон";
        [TextArea] public string description;
        public Texture2D preview;

        public bool IsAvailable => !string.IsNullOrWhiteSpace(sceneName) &&
            SceneUtility.GetBuildIndexByScenePath("Assets/_AeroTrain/Scenes/" + sceneName + ".unity") >= 0;

        public static TrainingLocation[] LoadAvailable() =>
            Resources.LoadAll<TrainingLocation>("Locations")
                .Where(location => location.IsAvailable)
                .OrderBy(location => location.sceneName == DefaultScene ? 0 : 1).ThenBy(location => location.locationId, StringComparer.Ordinal)
                .ToArray();

        public static TrainingLocation Find(string id)
        {
            var locations = LoadAvailable();
            return locations.FirstOrDefault(location => location.locationId == id)
                ?? locations.FirstOrDefault(location => location.sceneName == DefaultScene);
        }
    }
}
