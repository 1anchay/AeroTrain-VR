using System;
using System.Collections.Generic;

namespace AeroTrain
{
    public enum SessionPhase { Briefing, Preparation, Running, Paused, Finished, Analysis }

    [Serializable]
    public struct SessionEvent
    {
        public double seconds;
        public string action;
    }

    public sealed class TrainingSession
    {
        readonly List<SessionEvent> events = new();
        readonly List<BatteryReading> samples = new();
        readonly ScenarioDefinition scenario;
        double elapsed;
        int lastSecond;
        bool warned, acknowledged, inspected;

        public TrainingSession(ScenarioDefinition scenario, OperatorMode mode = OperatorMode.Desktop, float? qaCharge = null)
        {
            this.scenario = scenario;
            Mode = mode;
            IsQa = qaCharge.HasValue;
            InitialCharge = qaCharge ?? scenario.initialCharge;
            Record("briefing");
        }

        public OperatorMode Mode { get; }
        public bool IsQa { get; }
        public float InitialCharge { get; }
        public string InputMode => Mode == OperatorMode.Vr ? "vr" : "desktop";
        public string SessionType => IsQa ? "qa" : "training";
        public ScenarioDefinition Scenario => scenario;
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public SessionPhase Phase { get; private set; }
        public BatteryReading Reading => DemoBattery.Sample(elapsed, InitialCharge, scenario.ambientCelsius,
            Phase == SessionPhase.Running);
        public bool LowCharge => Reading.chargePercent <= scenario.lowChargeThreshold;
        public bool Acknowledged => acknowledged;
        public bool Inspected => inspected;
        public IReadOnlyList<SessionEvent> Events => events;
        public IReadOnlyList<BatteryReading> Samples => samples;
        public int Score => (inspected ? 1 : 0) + (elapsed >= scenario.minimumObservationSeconds ? 1 : 0)
            + (acknowledged ? 1 : 0);

        public void Prepare()
        {
            if (Phase != SessionPhase.Briefing) return;
            Phase = SessionPhase.Preparation;
            Record("prepared");
        }

        public void Inspect()
        {
            if (Phase != SessionPhase.Preparation || inspected) return;
            inspected = true;
            Record("airframe_inspected");
        }

        public void StartOrResume()
        {
            if (Phase != SessionPhase.Preparation && Phase != SessionPhase.Paused) return;
            Record(Phase == SessionPhase.Preparation ? "started" : "resumed");
            Phase = SessionPhase.Running;
            if (samples.Count == 0) samples.Add(Reading);
            ObserveWarning();
        }

        public void Tick(double delta)
        {
            if (Phase != SessionPhase.Running || !(delta > 0) || double.IsInfinity(delta)) return;
            double end = Math.Min(elapsed + delta, InitialCharge / 0.45);
            while (lastSecond + 1 <= end)
            {
                elapsed = ++lastSecond;
                samples.Add(Reading);
                ObserveWarning();
            }
            elapsed = end;
            ObserveWarning();
            if (elapsed >= InitialCharge / 0.45) Finish();
        }

        public void Pause()
        {
            if (Phase != SessionPhase.Running) return;
            Phase = SessionPhase.Paused;
            Record("paused");
        }

        public void Acknowledge()
        {
            if (!warned || acknowledged || (Phase != SessionPhase.Running && Phase != SessionPhase.Paused)) return;
            acknowledged = true;
            Record("warning_acknowledged");
        }

        public void RecordCameraView()
        {
            if (Phase == SessionPhase.Preparation || Phase == SessionPhase.Running || Phase == SessionPhase.Paused)
                Record("onboard_camera_viewed");
        }

        public void Finish()
        {
            if (Phase != SessionPhase.Running && Phase != SessionPhase.Paused) return;
            Phase = SessionPhase.Finished;
            samples.Add(Reading);
            Record("finished");
        }

        public void Analyze()
        {
            if (Phase != SessionPhase.Finished) return;
            Phase = SessionPhase.Analysis;
            Record("analysis_opened");
        }

        void ObserveWarning()
        {
            if (warned || !LowCharge) return;
            warned = true;
            events.Add(new SessionEvent
            {
                seconds = Math.Max(0, (InitialCharge - scenario.lowChargeThreshold) / 0.45),
                action = "low_charge"
            });
        }

        void Record(string action) => events.Add(new SessionEvent { seconds = elapsed, action = action });
    }
}
