using System;

namespace AeroTrain
{
    public enum BatteryKind { Demo, Energy }
    public enum LoadProfile { Idle, Low, Medium, High, Variable }

    [Serializable]
    public struct EnergyParameters
    {
        public double capacityWh, emptyVolts, fullVolts, thermalTimeSeconds, thermalGainCelsiusPerWatt;
        public static EnergyParameters Default => new()
        {
            capacityWh = 2.4, emptyVolts = 12.8, fullVolts = 16.8,
            thermalTimeSeconds = 75, thermalGainCelsiusPerWatt = .085
        };

        public readonly void Validate()
        {
            Check(capacityWh, .01, 1000, nameof(capacityWh));
            Check(emptyVolts, 1, 100, nameof(emptyVolts));
            Check(fullVolts, emptyVolts, 100, nameof(fullVolts));
            Check(thermalTimeSeconds, .1, 3600, nameof(thermalTimeSeconds));
            Check(thermalGainCelsiusPerWatt, 0, 1, nameof(thermalGainCelsiusPerWatt));
        }

        internal static void Check(double value, double min, double max, string name)
        {
            if (!double.IsFinite(value) || value < min || value > max)
                throw new ArgumentOutOfRangeException(name);
        }
    }

    public interface IBatteryModel
    {
        string Version { get; }
        BatteryReading Reading { get; }
        void Advance(double seconds, double watts);
    }

    public sealed class EnergyBattery : IBatteryModel
    {
        public const string ModelVersion = "energy-balance-1";
        readonly EnergyParameters parameters;
        readonly double ambient, initialWh;
        BatteryReading reading;

        public EnergyBattery(EnergyParameters parameters, double initialCharge, double ambient)
        {
            parameters.Validate();
            EnergyParameters.Check(initialCharge, 0, 100, nameof(initialCharge));
            EnergyParameters.Check(ambient, -50, 70, nameof(ambient));
            this.parameters = parameters;
            this.ambient = ambient;
            initialWh = parameters.capacityWh * initialCharge / 100;
            reading.celsius = ambient;
            reading.chargePercent = initialCharge;
            SetElectrical(0, 0, initialWh);
        }

        public string Version => ModelVersion;
        public BatteryReading Reading => reading;

        public void Advance(double seconds, double watts)
        {
            EnergyParameters.Check(seconds, 0, 3600, nameof(seconds));
            EnergyParameters.Check(watts, 0, 500, nameof(watts));
            double remaining = Math.Max(0, initialWh - reading.energyWh);
            double poweredSeconds = watts == 0 ? seconds : Math.Min(seconds, remaining * 3600 / watts);
            reading.energyWh = Math.Min(initialWh, reading.energyWh + watts * poweredSeconds / 3600);
            reading.seconds += seconds;
            double equilibrium = ambient + watts * parameters.thermalGainCelsiusPerWatt;
            reading.celsius = equilibrium + (reading.celsius - equilibrium) * Math.Exp(-poweredSeconds / parameters.thermalTimeSeconds);
            reading.celsius = ambient + (reading.celsius - ambient) * Math.Exp(-(seconds - poweredSeconds) / parameters.thermalTimeSeconds);
            remaining = Math.Max(0, initialWh - reading.energyWh);
            reading.chargePercent = 100 * remaining / parameters.capacityWh;
            SetElectrical(watts, remaining > 1e-12 ? watts : 0, remaining);
        }

        void SetElectrical(double requested, double delivered, double remaining)
        {
            reading.remainingWh = remaining;
            reading.requestedWatts = requested;
            reading.volts = parameters.emptyVolts + (parameters.fullVolts - parameters.emptyVolts) * reading.chargePercent / 100;
            reading.watts = delivered;
            reading.amps = delivered / reading.volts;
        }
    }

    public static class SyntheticLoad
    {
        public static double Power(LoadProfile profile, double seconds) => profile switch
        {
            LoadProfile.Idle => 5,
            LoadProfile.Low => 28,
            LoadProfile.Medium => 55,
            LoadProfile.High => 90,
            LoadProfile.Variable => ((int)(seconds / 8) % 3) switch { 0 => 28, 1 => 55, _ => 90 },
            _ => throw new ArgumentOutOfRangeException(nameof(profile))
        };

        public static IBatteryModel Create(BatteryKind kind, EnergyParameters parameters, double charge, double ambient) =>
            kind switch
            {
                BatteryKind.Demo => new DemoBatteryAdapter(charge, ambient),
                BatteryKind.Energy => new EnergyBattery(parameters, charge, ambient),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
    }
}
