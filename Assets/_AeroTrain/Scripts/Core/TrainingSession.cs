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

    [Serializable]
    public struct RecordedCommand
    {
        public long tick;
        public double vertical, lateral, forward, turn;
        public string load;
    }

    public sealed class TrainingSession
    {
        readonly List<SessionEvent> events = new();
        readonly List<BatteryReading> samples = new();
        readonly List<RecordedCommand> commands = new();
        readonly IBatteryModel battery;
        readonly IFlightModel flight;
        double pending;
        long tick;
        int loadsSeen;
        bool warned, acknowledged, inspected, contact;
        bool airborneObserved, translated, cameraObserved, landed;
        FlightInput lastInput;
        LoadProfile lastLoad;
        public ScenarioProgress Progress { get; }
        public ScenarioResult Result { get; private set; }
        public FlightState PreviousFlight { get; private set; }

        public TrainingSession(ScenarioDefinition scenario, OperatorMode mode = OperatorMode.Desktop, float? qaCharge = null, bool controlMode = false, EnvironmentProfile environment = null,
            TrainingPath path = TrainingPath.Practice, CampaignProfile profile = null, bool qaRun = false, string recommendationRule = null, string[] recommendationSources = null, string adaptationReason = null)
        {
            Scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            if (scenario.HasObjectives) Progress = new ScenarioProgress(scenario.objectives, scenario.assessmentWeights, scenario.IsMission, profile != null || adaptationReason != null);
            Path = path;
            RecommendationRule = recommendationRule;
            RecommendationSources = recommendationSources ?? Array.Empty<string>();
            AdaptationReason = adaptationReason;
            ProfileId = profile?.profileId;
            CampaignRun = profile?.runId;
            ControlMode = scenario.controlSupport || (scenario.selectableSupport && (controlMode || path == TrainingPath.Control));
            var difficulty = scenario.difficultyVector;
            if (scenario.selectableSupport && ControlMode) difficulty.supportDemand = scenario.controlSupportDemand;
            Difficulty = difficulty;
            DifficultyIndex = difficulty.Index(scenario.difficultyWeights);
            EnvironmentId = environment != null ? environment.id : scenario.environmentId;
            EnvironmentVersion = environment != null ? environment.version : "1.0";
            Mode = mode;
            IsQa = qaCharge.HasValue || qaRun;
            InitialCharge = qaCharge ?? scenario.initialCharge;
            EnergyParameters.Check(scenario.maximumSimulationSeconds, 1, 3600, nameof(scenario.maximumSimulationSeconds));
            Parameters = scenario.energy;
            battery = SyntheticLoad.Create(scenario.battery, Parameters, InitialCharge, scenario.ambientCelsius);
            if (scenario.interactiveFlight) flight = new TrainingFlightModel();
            SelectedLoad = scenario.initialProfile;
            Record("briefing");
        }

        public OperatorMode Mode { get; }
        public bool IsQa { get; }
        public float InitialCharge { get; }
        public EnergyParameters Parameters { get; }
        public string InputMode => Mode == OperatorMode.Vr ? "vr" : "desktop";
        public string SessionType => IsQa ? "qa" : "training";
        public string BatteryVersion => battery.Version;
        public ScenarioDefinition Scenario { get; }
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public SessionPhase Phase { get; private set; }
        public string CompletionReason { get; private set; }
        public LoadProfile SelectedLoad { get; private set; }
        public FlightState Flight => flight?.State ?? default;
        public bool HasFlight => flight != null;
        public float RenderFraction => Phase == SessionPhase.Running ? (float)(pending / TrainingFlightModel.StepSeconds) : 1;
        public BatteryReading Reading
        {
            get
            {
                var reading = battery.Reading;
                reading.seconds = tick * TrainingFlightModel.StepSeconds;
                if (Phase != SessionPhase.Running)
                {
                    if (battery.Version == DemoBattery.Version && reading.amps > 0) reading.volts += .32;
                    reading.watts = reading.amps = 0;
                }
                return reading;
            }
        }

        public bool LowCharge => battery.Reading.chargePercent <= Scenario.lowChargeThreshold;
        public bool Acknowledged => acknowledged;
        public bool Inspected => inspected;
        public bool ControlMode { get; }
        public TrainingPath Path { get; }
        public string RecommendationRule { get; }
        public string[] RecommendationSources { get; }
        public string AdaptationReason { get; }
        public string ProfileId { get; }
        public string CampaignRun { get; }
        public bool GuidedFlight => Path == TrainingPath.Campaign && Scenario.scenarioId == TrainingProgram.FlightLesson;
        public int GuidedStep => !Inspected ? 0 : !airborneObserved ? 1 : !translated ? 2 : !cameraObserved ? 3 :
            !landed ? 4 : CountLoads() < Scenario.requiredLoadProfiles ? 5 : !Acknowledged ? 6 : 7;
        public bool ReadyToStart => !Scenario.requiredBriefing || Inspected &&
            Progress.Met(ObjectiveTrigger.AssessEnvironment) && Progress.Met(ObjectiveTrigger.BriefingAnswer);
        public DifficultyProfile Difficulty { get; }
        public double DifficultyIndex { get; }
        public string EnvironmentId { get; }
        public string EnvironmentVersion { get; }
        public int LayoutVariant { get; private set; }
        public ObjectiveTrigger? CurrentObjective
        {
            get
            {
                if (!Scenario.IsMission) return null;
                foreach (var goal in Scenario.objectives)
                    if (!Progress.Met(goal.trigger)) return goal.trigger;
                return null;
            }
        }

        public bool SetLayoutVariant(int variant)
        {
            if (!Scenario.alternateLayout || Phase != SessionPhase.Preparation || variant is < 0 or > 1 || variant == LayoutVariant)
                return false;
            LayoutVariant = variant;
            Record("layout_" + variant);
            return true;
        }

        public bool InspectMissionPoint(ObjectiveTrigger trigger, bool clearlyVisible)
        {
            if (!Scenario.IsMission || Phase != SessionPhase.Running || !Array.Exists(Scenario.missionPoints, p => p.trigger == trigger) || Progress.Met(trigger)) return false;
            if (CurrentObjective == trigger && clearlyVisible)
            {
                Credit(trigger);
                return true;
            }
            bool outOfOrder = CurrentObjective != trigger;
            Progress.AttemptError(trigger, outOfOrder);
            Record(outOfOrder ? "mission_out_of_order" : "mission_point_not_visible");
            Record("objective_attempt_" + trigger);
            return false;
        }

        public bool ReduceMissionLoad()
        {
            if (!Scenario.IsMission || Phase != SessionPhase.Running || CurrentObjective != ObjectiveTrigger.ReduceLoad ||
                !Acknowledged || SelectedLoad <= LoadProfile.Low) return false;
            SetLoad(LoadProfile.Low);
            Credit(ObjectiveTrigger.ReduceLoad);
            return true;
        }

        public int Warnings => warned ? 1 : 0;
        public int BoundaryContacts { get; private set; }
        public IReadOnlyList<SessionEvent> Events => events;
        public IReadOnlyList<BatteryReading> Samples => samples;
        public IReadOnlyList<RecordedCommand> Commands => commands;
        public int MaxScore => Scenario.requiredLoadProfiles > 1 ? 4 : 3;
        public int Score => (inspected ? 1 : 0) + (Reading.seconds >= Scenario.minimumObservationSeconds ? 1 : 0)
            + (acknowledged ? 1 : 0)
            + (MaxScore == 4 && CountLoads() >= Scenario.requiredLoadProfiles ? 1 : 0);

        int CountLoads()
        {
            int bits = loadsSeen, count = 0;
            while (bits != 0) { count += bits & 1; bits >>= 1; }
            return count;
        }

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
            Credit(ObjectiveTrigger.InspectAircraft);
        }

        public void StartOrResume()
        {
            if (Phase != SessionPhase.Preparation && Phase != SessionPhase.Paused || !ReadyToStart) return;
            Record(Phase == SessionPhase.Preparation ? "started" : "resumed");
            Phase = SessionPhase.Running;
            if (samples.Count == 0)
            {
                battery.Advance(0, SyntheticLoad.Power(SelectedLoad, 0));
                samples.Add(Reading);
            }
            ObserveWarning();
            if (Reading.chargePercent <= 1e-9) Finish("battery_depleted");
        }

        public void SetLoad(LoadProfile profile)
        {
            if (!HasFlight || Phase != SessionPhase.Running || SelectedLoad == profile || !Enum.IsDefined(typeof(LoadProfile), profile)) return;
            SelectedLoad = profile;
            Record("load_" + profile.ToString().ToLowerInvariant());
        }

        public void Tick(double delta, FlightInput input = default)
        {
            if (Phase != SessionPhase.Running || !double.IsFinite(delta) || delta <= 0) return;
            const double step = TrainingFlightModel.StepSeconds;
            pending += delta;
            while (pending + 1e-10 >= step && Phase == SessionPhase.Running)
            {
                pending = Math.Max(0, pending - step);
                if (HasFlight)
                {
                    RecordCommand(input);
                    PreviousFlight = Flight;
                    FlightState next = flight.Step(step, input);
                    if (next.boundaryContact && !contact)
                    {
                        BoundaryContacts++;
                        Progress?.Error(true);
                        Record("boundary_contact");
                    }
                    contact = next.boundaryContact;
                    if (GuidedFlight) RecordGuidedFlight(next);
                }
                double load = SyntheticLoad.Power(SelectedLoad, tick * step);
                if (HasFlight && Flight.Airborne)
                    load = Math.Min(125, load + 12 + (Flight.Moving ? 8 : 0) + Math.Max(0, Flight.vy) * 6);
                battery.Advance(step, load);
                loadsSeen |= 1 << (int)SelectedLoad;
                tick++;
                ObserveWarning();
                if (tick % 50 == 0) samples.Add(Reading);
                if (Reading.chargePercent <= 1e-9) Finish("battery_depleted");
                else if (tick * step >= Scenario.maximumSimulationSeconds) Finish("time_limit");
            }
        }

        void RecordGuidedFlight(FlightState state)
        {
            if (!airborneObserved && state.y >= .25)
            {
                airborneObserved = true;
                Record("guided_takeoff");
            }
            if (state.Airborne && airborneObserved && !translated && Math.Abs(state.x) + Math.Abs(state.z) >= .35)
            {
                translated = true;
                Record("guided_translation");
            }
            if (!landed && translated && cameraObserved && !state.Airborne &&
                Math.Abs(state.x) <= Scenario.padHalfWidth && Math.Abs(state.z) <= Scenario.padHalfWidth)
            {
                landed = true;
                Record("guided_landed");
            }
        }

        void RecordCommand(FlightInput input)
        {
            if (tick != 0 && lastLoad == SelectedLoad && lastInput.Throttle == input.Throttle &&
                lastInput.Roll == input.Roll && lastInput.Pitch == input.Pitch && lastInput.Yaw == input.Yaw) return;
            commands.Add(new RecordedCommand
            {
                tick = tick, vertical = input.Throttle, lateral = input.Roll, forward = input.Pitch, turn = input.Yaw,
                load = SelectedLoad.ToString().ToLowerInvariant()
            });
            lastInput = input;
            lastLoad = SelectedLoad;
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
            if (Scenario.IsMission && (Phase != SessionPhase.Running || CurrentObjective != ObjectiveTrigger.AcknowledgeWarning)) return;
            acknowledged = true;
            Record("warning_acknowledged");
            Credit(ObjectiveTrigger.AcknowledgeWarning);
        }

        public void RecordCameraView()
        {
            if (Phase == SessionPhase.Preparation || Phase == SessionPhase.Running || Phase == SessionPhase.Paused)
            {
                Record("onboard_camera_viewed");
                if (GuidedFlight && Flight.Airborne && !cameraObserved)
                {
                    cameraObserved = true;
                    Record("guided_airborne_camera");
                }
            }
        }

        public void Finish(string reason = "operator_finished")
        {
            if (Phase != SessionPhase.Running && Phase != SessionPhase.Paused) return;
            if (Progress != null && reason == "operator_finished")
            {
                if (!Flight.Airborne && Math.Abs(Flight.x) <= Scenario.padHalfWidth && Math.Abs(Flight.z) <= Scenario.padHalfWidth && (!warned || acknowledged)) Credit(ObjectiveTrigger.SafeFinish);
                else
                {
                    Progress.Error(true);
                    Record(Flight.Airborne ? "unsafe_finish_airborne" : warned && !acknowledged ? "unsafe_finish_warning" : "unsafe_finish_off_pad");
                }
            }
            if (Scenario.IsMission)
                foreach (var goal in Scenario.objectives)
                    if (!Progress.Met(goal.trigger)) Record("objective_skipped_" + goal.trigger);
            if (GuidedFlight && reason == "operator_finished" && GuidedStep == 7 && !Flight.Airborne &&
                Math.Abs(Flight.x) <= Scenario.padHalfWidth && Math.Abs(Flight.z) <= Scenario.padHalfWidth)
                Record("guided_flight_complete");
            Result = Progress?.Evaluate();
            Phase = SessionPhase.Finished;
            CompletionReason = reason;
            samples.Add(Reading);
            Record("finished");
        }

        public void Analyze()
        {
            if (Phase != SessionPhase.Finished) return;
            Phase = SessionPhase.Analysis;
            Record("analysis_opened");
        }

        public void SubmitObjective(ObjectiveTrigger trigger, bool evidence)
        {
            if (Progress == null || !Progress.Matches(trigger) || Progress.Met(trigger)) return;
            bool active = Phase == SessionPhase.Running || Phase == SessionPhase.Paused;
            bool available = trigger switch
            {
                ObjectiveTrigger.BriefingAnswer or ObjectiveTrigger.AssessEnvironment => Phase == SessionPhase.Preparation,
                ObjectiveTrigger.CheckTelemetry => active && Reading.seconds >= Scenario.minimumObservationSeconds,
                ObjectiveTrigger.ExplainForecast => Phase == SessionPhase.Running && Reading.watts > 0 && Reading.remainingWh > 0,
                ObjectiveTrigger.SubmitChecklist => active && (!Progress.Matches(ObjectiveTrigger.ObserveTarget) || Progress.Met(ObjectiveTrigger.ObserveTarget)),
                ObjectiveTrigger.ObserveTarget => active,
                _ => false
            };
            if (Scenario.IsMission)
                available &= CurrentObjective == trigger &&
                    (trigger != ObjectiveTrigger.ExplainForecast || Reading.watts <= SyntheticLoad.Power(LoadProfile.Low, Reading.seconds));
            if (available && evidence) Credit(trigger);
            else if (Phase == SessionPhase.Preparation || active)
            {
                bool outOfOrder = Scenario.IsMission && CurrentObjective != trigger;
                Progress.AttemptError(trigger, outOfOrder);
                if (outOfOrder) Record("mission_out_of_order");
                else if (available) Record("answer_wrong_" + trigger);
                else Record("conditions_missing_" + trigger);
                Record("objective_attempt_" + trigger);
            }
        }

        public void RequestHint()
        {
            if (Progress == null || Phase is SessionPhase.Finished or SessionPhase.Analysis || string.IsNullOrWhiteSpace(Scenario.hint)) return;
            Progress.Hint();
            Record("hint_opened");
        }

        void Credit(ObjectiveTrigger trigger)
        {
            if (Progress?.Credit(trigger) == true) Record("objective_" + trigger);
        }

        void ObserveWarning()
        {
            if (warned || !LowCharge) return;
            warned = true;
            Record("low_charge");
        }

        void Record(string action) => events.Add(new SessionEvent { seconds = Reading.seconds, action = action });
    }
}
