using UnityEngine;

namespace AeroTrain
{
    [CreateAssetMenu(menuName = "AeroTrain/Учебный сценарий")]
    public sealed class ScenarioDefinition : ScriptableObject
    {
        public BatteryKind battery;
        public bool interactiveFlight;
        public EnergyParameters energy = EnergyParameters.Default;
        public LoadProfile initialProfile = LoadProfile.Medium;
        [Min(1)] public float maximumSimulationSeconds = 300;
        [Range(0, 5)] public int requiredLoadProfiles;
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
