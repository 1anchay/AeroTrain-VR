using System;
using UnityEngine;

namespace AeroTrain
{
    public static class ScenarioReplay
    {
        public static (bool matches, double positionError, double energyError) Verify(SessionExport.Report report)
        {
            const double step = TrainingFlightModel.StepSeconds;
            if (report == null || report.motion_model != TrainingFlightModel.Version || report.modelVersion != EnergyBattery.ModelVersion ||
                report.fixed_step_seconds != step || report.commands == null || report.commands.Length == 0 ||
                report.commands[0].tick != 0 || !double.IsFinite(report.finalReading.seconds) ||
                report.finalReading.seconds < step || report.finalReading.seconds > 3600 || report.commands.Length > 180000)
                throw new ArgumentException("This report cannot be replayed by the current models.");
            long ticks = (long)Math.Round(report.finalReading.seconds / step);
            var scenario = ScriptableObject.CreateInstance<ScenarioDefinition>();
            try
            {
                scenario.interactiveFlight = true;
                scenario.battery = BatteryKind.Energy;
                scenario.energy = report.energy_parameters;
                scenario.initialCharge = report.initialChargePercent;
                scenario.ambientCelsius = report.ambientCelsius;
                scenario.lowChargeThreshold = report.lowChargeThresholdPercent;
                scenario.maximumSimulationSeconds = (float)report.maximum_simulation_seconds;
                scenario.initialProfile = Profile(report.initial_load_profile);
                var session = new TrainingSession(scenario);
                session.Prepare();
                session.StartOrResume();
                var command = default(FlightInput);
                int next = 0;
                for (long i = 0; i < ticks; i++)
                {
                    if (next < report.commands.Length && report.commands[next].tick < i)
                        throw new ArgumentException("Commands must have unique increasing tick numbers.");
                    if (next < report.commands.Length && report.commands[next].tick == i)
                    {
                        var c = report.commands[next++];
                        if (!double.IsFinite(c.vertical) || !double.IsFinite(c.lateral) ||
                            !double.IsFinite(c.forward) || !double.IsFinite(c.turn))
                            throw new ArgumentException("Non-finite flight command.");
                        command = new FlightInput(c.vertical, c.lateral, c.forward, c.turn);
                        session.SetLoad(Profile(c.load));
                    }
                    session.Tick(step, command);
                }
                if (next != report.commands.Length) throw new ArgumentException("Commands extend past the end of the report.");
                var a = session.Flight;
                var b = report.final_flight;
                double position = Math.Sqrt(Math.Pow(a.x - b.x, 2) + Math.Pow(a.y - b.y, 2) + Math.Pow(a.z - b.z, 2));
                double energy = Math.Abs(session.Reading.energyWh - report.finalReading.energyWh);
                return (position < 1e-8 && energy < 1e-8 && Math.Abs(session.Reading.seconds - report.finalReading.seconds) < 1e-8 &&
                    Math.Abs(a.vx - b.vx) < 1e-8 && Math.Abs(a.vy - b.vy) < 1e-8 && Math.Abs(a.vz - b.vz) < 1e-8 &&
                    Math.Abs(a.yaw - b.yaw) < 1e-8 && Math.Abs(a.roll - b.roll) < 1e-8 && Math.Abs(a.pitch - b.pitch) < 1e-8 &&
                    a.boundaryContact == b.boundaryContact && session.BoundaryContacts == report.boundary_contacts, position, energy);
            }
            finally
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(scenario);
                else UnityEngine.Object.DestroyImmediate(scenario);
            }
        }

        static LoadProfile Profile(string name) =>
            Enum.TryParse(name, true, out LoadProfile value) && Enum.IsDefined(typeof(LoadProfile), value)
                ? value : throw new ArgumentException("Unsupported load profile.");
    }
}
