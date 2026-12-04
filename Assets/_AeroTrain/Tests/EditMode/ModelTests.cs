using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AeroTrain.Tests
{
    public sealed class ModelTests
    {
        [Test]
        public void MotionIsDeterministicBoundedAndResettable()
        {
            var model = new TrainingFlightModel();
            var twin = new TrainingFlightModel();
            var command = new FlightInput(1, 1, 1, 0);
            bool contacted = false;
            for (int i = 0; i < 400; i++)
            {
                var s = model.Step(.02, command);
                Assert.That(s, Is.EqualTo(twin.Step(.02, command)));
                Assert.That(s.y, Is.InRange(0, TrainingFlightModel.Ceiling));
                Assert.That(s.x, Is.InRange(TrainingFlightModel.MinX, TrainingFlightModel.MaxX));
                Assert.That(s.z, Is.InRange(TrainingFlightModel.MinZ, TrainingFlightModel.MaxZ));
                contacted |= s.boundaryContact;
            }
            Assert.That(contacted, Is.True);
            model.Reset();
            Assert.That(model.State, Is.EqualTo(default(FlightState)));
            Assert.Throws<ArgumentOutOfRangeException>(() => model.Step(.01, command));
            Assert.That(new FlightInput(double.NaN, double.PositiveInfinity, -9, 9).Throttle, Is.Zero);
        }

        [Test]
        public void EnergyBalanceAndUnitsAtConstantPower()
        {
            var config = EnergyParameters.Default;
            config.capacityWh = 10;
            var model = new EnergyBattery(config, 80, 20);
            model.Advance(60, 120);
            var state = model.Reading;
            Assert.That(state.energyWh, Is.EqualTo(2).Within(1e-10));
            Assert.That(state.remainingWh, Is.EqualTo(6).Within(1e-10));
            Assert.That(state.chargePercent, Is.EqualTo(60).Within(1e-10));
            Assert.That(state.volts * state.amps, Is.EqualTo(120).Within(1e-10));
            Assert.That(state.celsius, Is.GreaterThan(20));
            Assert.That(new ConstantLoadEstimate().EstimateSeconds(state), Is.EqualTo(180).Within(1e-9));
        }

        [Test]
        public void DepletionClipsEnergyAndInvalidInputsAreRejected()
        {
            var p = EnergyParameters.Default;
            var model = new EnergyBattery(p, 10, 20);
            model.Advance(500, 100);
            Assert.That(model.Reading.chargePercent, Is.Zero);
            Assert.That(model.Reading.energyWh, Is.EqualTo(.24).Within(1e-10));
            Assert.That(model.Reading.watts, Is.Zero);
            Assert.That(new ConstantLoadEstimate().EstimateSeconds(model.Reading), Is.Null);
            Assert.Throws<ArgumentOutOfRangeException>(() => model.Advance(-1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => model.Advance(1, double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => model.Advance(double.PositiveInfinity, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnergyBattery(p, 101, 20));
            p.emptyVolts = 0;
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnergyBattery(p, 30, 20));
        }

        [Test]
        public void FramePartitionAndPauseDoNotChangeTrajectoryOrEvents()
        {
            var definition = ScriptableObject.CreateInstance<ScenarioDefinition>();
            definition.battery = BatteryKind.Energy;
            definition.interactiveFlight = true;
            definition.initialCharge = 21;
            try
            {
                var a = new TrainingSession(definition);
                var b = new TrainingSession(definition);
                foreach (var session in new[] { a, b }) { session.Prepare(); session.StartOrResume(); }
                var command = new FlightInput(1, 0, 1, 0);
                for (int i = 0; i < 60; i++) a.Tick(1d / 60, command);
                for (int i = 0; i < 4; i++) b.Tick(.25, command);
                Assert.That(a.Flight, Is.EqualTo(b.Flight));
                Assert.That(a.Reading, Is.EqualTo(b.Reading));
                a.Pause();
                var paused = a.Reading;
                a.Tick(60, command);
                Assert.That(a.Reading, Is.EqualTo(paused));
                a.StartOrResume();
                a.Tick(6, command);
                Assert.That(a.Events.Count(x => x.action == "low_charge"), Is.EqualTo(1));
                Assert.That(a.Events.First(x => x.action == "low_charge").seconds, Is.GreaterThan(0));
                Assert.That(a.BoundaryContacts, Is.GreaterThan(0));
            }
            finally { UnityEngine.Object.DestroyImmediate(definition); }
        }

        [Test]
        public void ComparisonUsesSameProfileAndProducesReproducibleExport()
        {
            var parameters = EnergyParameters.Default;
            var a = EnergyComparison.Run(BatteryKind.Demo, BatteryKind.Energy, parameters, 60, 20, LoadProfile.Variable, 30);
            var b = EnergyComparison.Run(BatteryKind.Demo, BatteryKind.Energy, parameters, 60, 20, LoadProfile.Variable, 30);
            Assert.That(a.baseline, Is.EqualTo(b.baseline));
            Assert.That(a.candidate, Is.EqualTo(b.candidate));
            Assert.That(a.baseline.Select(x => x.requestedWatts), Is.EqualTo(a.candidate.Select(x => x.requestedWatts)));
            Assert.That(a.baseline[^1].chargePercent, Is.Not.EqualTo(a.candidate[^1].chargePercent));
            string root = Path.Combine(Path.GetTempPath(), "AeroTrainTests", a.experimentId);
            try
            {
                var folder = SessionExport.SaveComparison(a, root);
                Assert.That(SessionExport.SaveComparison(a, root), Is.EqualTo(folder));
                Assert.That(File.ReadAllLines(Path.Combine(folder, "comparison.csv")).Length, Is.EqualTo(63));
                Assert.That(File.ReadAllText(Path.Combine(folder, "comparison.json")), Does.Contain("synthetic_load"));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
