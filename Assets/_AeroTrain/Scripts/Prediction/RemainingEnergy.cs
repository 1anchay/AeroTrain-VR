namespace AeroTrain
{
    public interface IEnduranceEstimate
    {
        double? EstimateSeconds(BatteryReading snapshot);
    }

    public sealed class ConstantLoadEstimate : IEnduranceEstimate
    {
        public double? EstimateSeconds(BatteryReading snapshot) =>
            snapshot.watts > 0 && snapshot.remainingWh > 0 ? 3600 * snapshot.remainingWh / snapshot.watts : null;
    }
}
