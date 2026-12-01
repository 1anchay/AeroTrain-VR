using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace AeroTrain
{
    public static class SessionExport
    {
        const string CommonColumns = "experiment_id,seconds,charge_percent,volts,amps,celsius,input_mode,session_type,schema_version";
        const string EnergyColumns = ",power_w,energy_wh,remaining_wh,requested_power_w";

        [Serializable]
        public sealed class Report
        {
            public string experimentId, scenarioId, applicationVersion, modelVersion, environment, phase;
            public int schema_version, difficulty_level, layout_variant;
            public long saved_utc_ticks;
            public string location_id, training_path, program_version, profile_id, campaign_run;
            public int program_level;
            public string adaptive_policy, recommendation_rule, adaptation_reason, base_environment_id;
            public string[] recommendation_sources;
            public string scenarioTitle, configuration_version, environment_id, environment_version;
            public DifficultyProfile difficulty_vector, base_difficulty_vector, difficulty_weights;
            public double difficulty_index;
            public ScenarioResult assessment_result;
            public string input_mode, session_type, data_source = "simulation";
            public string operating_system, graphics_device, completion_reason, motion_model;
            public bool synthetic = true, control_mode;
            public bool statistics_eligible;
            public float initialChargePercent, ambientCelsius, lowChargeThresholdPercent, minimumObservationSeconds;
            public int score, maxScore, warnings, boundary_contacts, required_load_profiles;
            public double fixed_step_seconds, maximum_simulation_seconds;
            public string initial_load_profile;
            public EnergyParameters energy_parameters;
            public BatteryReading finalReading;
            public FlightState final_flight;
            public BatteryReading[] samples;
            public SessionEvent[] events;
            public RecordedCommand[] commands;
        }

        public static string Save(TrainingSession session, string root, string applicationVersion)
        {
            if (session.Phase != SessionPhase.Analysis) throw new InvalidOperationException("Session analysis has not begun.");
            var scenario = session.Scenario;
            var report = new Report
            {
                adaptive_policy = session.ProfileId != null || session.AdaptationReason != null ? AdaptiveLearning.Version : null,
                recommendation_rule = session.RecommendationRule, recommendation_sources = session.RecommendationSources,
                base_environment_id = scenario.environmentId, adaptation_reason = session.AdaptationReason,
                experimentId = session.Id, scenarioId = scenario.scenarioId, applicationVersion = applicationVersion,
                location_id = scenario.locationId, training_path = TrainingProgram.PathId(session.Path),
                program_level = TrainingProgram.StageOf(scenario.scenarioId), program_version = TrainingProgram.Version,
                profile_id = session.ProfileId, campaign_run = session.CampaignRun,
                scenarioTitle = scenario.title, configuration_version = scenario.configurationVersion, layout_variant = session.LayoutVariant,
                data_source = scenario.dataSource, difficulty_level = scenario.level, difficulty_vector = session.Difficulty, base_difficulty_vector = scenario.difficultyVector,
                difficulty_weights = scenario.difficultyWeights, difficulty_index = session.DifficultyIndex,
                assessment_result = session.Result, saved_utc_ticks = DateTime.UtcNow.Ticks,
                modelVersion = session.BatteryVersion, environment = scenario.environment, phase = session.Phase.ToString(),
                environment_id = session.EnvironmentId, environment_version = session.EnvironmentVersion, control_mode = session.ControlMode,
                initialChargePercent = session.InitialCharge, ambientCelsius = scenario.ambientCelsius,
                lowChargeThresholdPercent = scenario.lowChargeThreshold,
                minimumObservationSeconds = scenario.minimumObservationSeconds,
                input_mode = session.InputMode, session_type = session.SessionType, statistics_eligible = false,
                operating_system = SystemInfo.operatingSystemFamily.ToString(), graphics_device = SystemInfo.graphicsDeviceName,
                score = session.Score, maxScore = session.MaxScore, finalReading = session.Reading,
                samples = session.Samples.ToArray(), events = session.Events.ToArray(), commands = session.Commands.ToArray(),
                schema_version = session.ProfileId != null || session.AdaptationReason != null ? 5 : scenario.HasObjectives ? 4 : !session.HasFlight && session.BatteryVersion == DemoBattery.Version ? 2 : 3,
                completion_reason = session.CompletionReason, warnings = session.Warnings,
                boundary_contacts = session.BoundaryContacts, motion_model = session.HasFlight ? TrainingFlightModel.Version : "",
                fixed_step_seconds = TrainingFlightModel.StepSeconds, energy_parameters = session.Parameters,
                final_flight = session.Flight, maximum_simulation_seconds = scenario.maximumSimulationSeconds,
                initial_load_profile = scenario.initialProfile.ToString().ToLowerInvariant(),
                required_load_profiles = scenario.requiredLoadProfiles
            };

            return SavePair(root, report.experimentId, folder =>
            {
                File.WriteAllText(Path.Combine(folder, "report.json"), JsonUtility.ToJson(report, true));
                bool energy = session.HasFlight || session.BatteryVersion != DemoBattery.Version;
                bool includeProgram = session.Path != TrainingPath.Practice && !session.IsQa;
                var csv = new StringBuilder(CommonColumns).Append(energy ? EnergyColumns : "");
                if (includeProgram) csv.Append(",program_level,training_path,program_version,location_id,environment_id");
                csv.Append('\n');
                foreach (var sample in report.samples)
                {
                    AppendCommon(csv, report.experimentId, report.input_mode, report.session_type, report.schema_version, sample);
                    if (energy) AppendEnergy(csv, sample);
                    if (includeProgram)
                        csv.Append(',').Append(report.program_level).Append(',').Append(report.training_path).Append(',')
                            .Append(report.program_version).Append(',').Append(report.location_id).Append(',').Append(report.environment_id);
                    csv.Append('\n');
                }
                File.WriteAllText(Path.Combine(folder, "telemetry.csv"), csv.ToString());
            });
        }

        public static string SaveComparison(EnergyComparison comparison, string root)
        {
            return SavePair(root, comparison.experimentId, folder =>
            {
                File.WriteAllText(Path.Combine(folder, "comparison.json"), JsonUtility.ToJson(comparison, true));
                var csv = new StringBuilder(CommonColumns).Append(EnergyColumns).Append(",series,model_version\n");
                for (int i = 0; i < comparison.baseline.Length; i++)
                {
                    Append(comparison.baseline[i], "baseline", comparison.baselineVersion);
                    Append(comparison.candidate[i], "candidate", comparison.candidateVersion);
                }
                File.WriteAllText(Path.Combine(folder, "comparison.csv"), csv.ToString());

                void Append(BatteryReading sample, string series, string version)
                {
                    AppendCommon(csv, comparison.experimentId, comparison.input_mode, comparison.session_type, comparison.schema_version, sample);
                    AppendEnergy(csv, sample);
                    csv.Append(',').Append(series).Append(',').Append(version).Append('\n');
                }
            });
        }

        static void AppendCommon(StringBuilder csv, string id, string mode, string kind, int schema, BatteryReading s) =>
            csv.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:R},{2:R},{3:R},{4:R},{5:R},{6},{7},{8}",
                id, s.seconds, s.chargePercent, s.volts, s.amps, s.celsius, mode, kind, schema);

        static void AppendEnergy(StringBuilder csv, BatteryReading s) =>
            csv.AppendFormat(CultureInfo.InvariantCulture, ",{0:R},{1:R},{2:R},{3:R}", s.watts, s.energyWh, s.remainingWh, s.requestedWatts);

        static string SavePair(string root, string id, Action<string> write)
        {
            Directory.CreateDirectory(root);
            string destination = Path.Combine(root, id);
            if (Directory.Exists(destination)) return destination;
            string staging = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            Directory.CreateDirectory(staging);
            try
            {
                write(staging);
                try { Directory.Move(staging, destination); }
                catch (IOException) when (Directory.Exists(destination)) { }
                return destination;
            }
            finally
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
            }
        }
    }
}
