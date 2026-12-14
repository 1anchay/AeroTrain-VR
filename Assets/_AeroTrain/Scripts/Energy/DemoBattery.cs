using System;

namespace AeroTrain
{
    [Serializable]
    public struct BatteryReading
    {
        public double seconds, chargePercent, volts, amps, celsius, watts, energyWh, remainingWh, requestedWatts;
    }

    public static class DemoBattery
    {
        public const string Version = "demo-battery-1";

        public static double DepletionSeconds(double charge) => charge / .45;

        public static BatteryReading Sample(double elapsed, double initialCharge, double ambient, bool active)
        {
            double charge = Math.Max(0, initialCharge - elapsed * 0.45);
            return new BatteryReading
            {
                seconds = elapsed,
                chargePercent = charge,
                amps = active && charge > 0 ? 8 : 0,
                volts = 13.2 + 0.036 * charge - (active && charge > 0 ? 0.32 : 0),
                celsius = ambient + 16 * (1 - Math.Exp(-elapsed / 80))
            };
        }
    }
}
