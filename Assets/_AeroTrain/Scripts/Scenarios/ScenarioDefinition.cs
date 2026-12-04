using UnityEngine;

namespace AeroTrain
{
    [System.Serializable]
    public struct InstructorLine
    {
        public string action, training, control;
    }

    [CreateAssetMenu(menuName = "AeroTrain/Учебный сценарий")]
    public sealed class ScenarioDefinition : ScriptableObject
    {
        [Range(0, 6)] public int level;
        public string configurationVersion = "1.0";
        public string dataSource = "simulation";
        public string prerequisite;
        public DifficultyProfile difficultyVector;
        public DifficultyProfile difficultyWeights = DifficultyProfile.EqualWeights;
        public ScenarioObjective[] objectives;
        public double[] assessmentWeights = { 1, 1, 1, 1, 1, 1 };
        [Min(.01f)] public float padHalfWidth = 1;
        public string briefingQuestion, correctAnswer, incorrectAnswer;
        public string checklistQuestion, checklistCorrect, checklistIncorrect, targetObject;
        [TextArea] public string hint;
        public MissionPoint[] missionPoints;
        public bool alternateLayout, controlSupport, selectableSupport;
        public bool requiredBriefing;
        public string environmentQuestion, environmentCorrect, environmentIncorrect;
        public InstructorLine[] instructor;
        [Range(0, 1)] public double controlSupportDemand;
        public string environmentId = EnvironmentProfile.Clear;
        public bool IsMission => missionPoints is { Length: > 0 };
        public bool HasObjectives => objectives is { Length: > 0 };
        public double ComplexityIndex => difficultyVector.Index(difficultyWeights);

        public BatteryKind battery;
        public bool interactiveFlight;
        public EnergyParameters energy = EnergyParameters.Default;
        public LoadProfile initialProfile = LoadProfile.Medium;
        [Min(1)] public float maximumSimulationSeconds = 300;
        [Range(0, 5)] public int requiredLoadProfiles;
        public string locationId = "training-ground";
        public string scenarioId = "training-ground-intro";
        public string title = "Ознакомление с учебным полигоном и техническим состоянием БПЛА";
        [TextArea] public string description = "Осмотрите квадрокоптер и полигон. Запустите демонстрацию и наблюдайте за изменением параметров батареи.";
        public string objective = "Различать уровень заряда, напряжение, ток и температуру.";
        public string difficulty = "Начальный";
        public string environment = "Ясный день, аппарат на стартовой площадке";
        [Range(1, 100)] public float initialCharge = 28;
        public float ambientCelsius = 20;
        [Range(1, 99)] public float lowChargeThreshold = 20;
        [Min(1)] public float minimumObservationSeconds = 10;
        public string[] events = { "Осмотр БПЛА", "Наблюдение за телеметрией", "Подтверждение низкого заряда" };
        public string completion = "Завершите сессию вручную или дождитесь разряда батареи.";
        public string assessment = "По одному баллу за осмотр, наблюдение и подтверждение предупреждения.";
    }
}
