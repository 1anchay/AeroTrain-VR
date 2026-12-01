namespace AeroTrain
{
    public interface IEnduranceEstimate
    {
        double? EstimateSeconds(BatteryReading snapshot);
    }

    public sealed class ConstantLoadEstimate : IEnduranceEstimate
    {
        public double? EstimateSeconds(BatteryReading snapshot) =>
            Valid(snapshot) && double.IsFinite(3600 * snapshot.remainingWh / snapshot.watts)
                ? 3600 * snapshot.remainingWh / snapshot.watts : null;

        static bool Valid(BatteryReading snapshot) => double.IsFinite(snapshot.watts) &&
            double.IsFinite(snapshot.remainingWh) && snapshot.watts > 0 && snapshot.remainingWh > 0;
    }
}
