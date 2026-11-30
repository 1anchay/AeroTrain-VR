using System;

namespace AeroTrain
{
    public sealed class DemoBatteryAdapter : IBatteryModel
    {
        readonly double charge, ambient;
        public string Version => DemoBattery.Version;
        public BatteryReading Reading { get; private set; }

        public DemoBatteryAdapter(double charge, double ambient)
        {
            EnergyParameters.Check(charge, 0, 100, nameof(charge));
            EnergyParameters.Check(ambient, -50, 70, nameof(ambient));
            this.charge = charge;
            this.ambient = ambient;
            Reading = DemoBattery.Sample(0, charge, ambient, false);
        }

        public void Advance(double seconds, double watts)
        {
            EnergyParameters.Check(seconds, 0, 3600, nameof(seconds));
            EnergyParameters.Check(watts, 0, 500, nameof(watts));
            double elapsed = Reading.seconds + seconds;
            var next = DemoBattery.Sample(elapsed, charge, ambient, true);
            next.watts = next.volts * next.amps;
            next.requestedWatts = watts;
            double powered = Math.Min(elapsed, DemoBattery.DepletionSeconds(charge));
            double start = DemoBattery.Sample(0, charge, ambient, true).volts;
            double end = DemoBattery.Sample(powered, charge, ambient, false).volts - .32;
            next.energyWh = 8 * (start + end) * .5 * powered / 3600;
            if (next.chargePercent < 1e-9) next.chargePercent = 0;
            Reading = next;
        }
    }
}
