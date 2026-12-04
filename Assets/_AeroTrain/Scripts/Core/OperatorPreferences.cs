using UnityEngine;

namespace AeroTrain
{
    public static class OperatorPreferences
    {
        public static float Sensitivity => PlayerPrefs.GetFloat("AeroTrain.Mouse", .15f);
        public static float FieldOfView => PlayerPrefs.GetFloat("AeroTrain.Fov", 65);
        public static bool InvertY => PlayerPrefs.GetInt("AeroTrain.Invert", 0) != 0;
        public static float InterfaceScale => PlayerPrefs.GetFloat("AeroTrain.Scale", 1);
        public static bool Muted => PlayerPrefs.GetInt("AeroTrain.Mute", 0) != 0;
        public static bool ShowTrainingTips => PlayerPrefs.GetInt("AeroTrain.TrainingTips", 1) != 0;
        public static float Volume => PlayerPrefs.GetFloat("AeroTrain.Volume", .85f);
        public static float AmbienceVolume => PlayerPrefs.GetFloat("AeroTrain.AmbienceVolume", 1);
        public static float AircraftVolume => PlayerPrefs.GetFloat("AeroTrain.AircraftVolume", 1);
        public static float InterfaceVolume => PlayerPrefs.GetFloat("AeroTrain.InterfaceVolume", 1);
        public static int Graphics => Mathf.Clamp(PlayerPrefs.GetInt("AeroTrain.Graphics", 2), 0, 2);
        public static bool Seated => PlayerPrefs.GetInt("AeroTrain.Seated", 1) != 0;
        public static void Save(string key, float value)
        {
            PlayerPrefs.SetFloat("AeroTrain." + key, value);
            PlayerPrefs.Save();
        }

        public static void Save(string key, int value)
        {
            PlayerPrefs.SetInt("AeroTrain." + key, value);
            PlayerPrefs.Save();
        }

        public static void Apply()
        {
            AudioListener.volume = Muted ? 0 : Volume;
            QualitySettings.SetQualityLevel(new[] { 1, 2, 5 }[Graphics], true);
        }
    }
}
