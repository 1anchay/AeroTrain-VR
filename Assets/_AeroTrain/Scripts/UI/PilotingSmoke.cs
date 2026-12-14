using System.Collections;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Debug = UnityEngine.Debug;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        static int ReadQaNumber(string prefix)
        {
            foreach (string arg in System.Environment.GetCommandLineArgs())
                if (arg.StartsWith(prefix, System.StringComparison.Ordinal) && int.TryParse(arg.Substring(prefix.Length), out int value))
                    return value;
            return 0;
        }

        static int ReadQaQuality() => System.Environment.GetCommandLineArgs().Any(a => a.StartsWith("--world-quality=", System.StringComparison.Ordinal))
            ? Mathf.Clamp(ReadQaNumber("--world-quality="), 0, 4) : 2;

        static FlightSite ReadQaSite() => (FlightSite)Mathf.Clamp(ReadQaNumber("--world-site="), 0, FlightWorld.Sites.Length - 1);

        IEnumerator CaptureWorldMenu(bool homeShot = false)
        {
            if (homeShot)
            {
                Directory.CreateDirectory(EvidenceFolder);
                yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceFolder, "Home.png"));
                yield return null;
                configurator.Site = FlightSite.OpenRegion;
                ShowPilotSetup();
                yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceFolder, "Setup.png"));
                yield return null;
                Application.Quit();
                yield break;
            }
            yield return null;
            yield return new WaitForEndOfFrame();
            string folder = Path.Combine(Application.persistentDataPath, "QA", "Phase14Flight");
            Directory.CreateDirectory(folder);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Location-Selection.png"));
            yield return null;
            Application.Quit();
        }

        IEnumerator CaptureWorldSurvey(string folder)
        {
            // Camera survey uses fixed inspection positions. The flight smoke above uses the normal input maps.
            Time.timeScale = 0;
            ChangePilotCamera(2);
            canvas.enabled = false;
            var eye = observer.transform;
            Vector3 shuttle = GameObject.Find("practice-shuttle")?.transform.position ?? Vector3.zero;
            var shots = pilot.Site switch
            {
                FlightSite.Training => new[] {
                    ("TrainingGround-Overview", new Vector3(18, 13, 5), new Vector3(31, 3, 27)),
                    ("Obstacle-Gates", new Vector3(26.8f, 2.7f, 10), new Vector3(28, 3.2f, 22)),
                    ("Obstacle-Tunnel", new Vector3(28, 3.0f, 23), new Vector3(28, 3.0f, 33)),
                    ("Dynamic-Obstacles", shuttle + new Vector3(4, 6, -6), shuttle + Vector3.up * .6f) },
                FlightSite.Industrial => new[] {
                    ("Industrial-Exterior", new Vector3(25, 11, 2), new Vector3(33, 3, 32)),
                    ("Container-Corridor", new Vector3(23, 2.4f, 6), new Vector3(23, 2.3f, 24)),
                    ("Industrial-Interior", new Vector3(34, 3.3f, 38), new Vector3(35, 2.2f, 46)) },
                FlightSite.Urban => new[] { ("Urban-District", new Vector3(104, 11, -4), new Vector3(119, 3, 30)) },
                _ => new[] { ("Natural-Terrain", new Vector3(144, 13, 1), new Vector3(148, 1, 37)) }
            };
            operatorYaw = operatorPitch = 0;
            foreach (var shot in shots)
            {
                originalObserver = shot.Item2;
                originalAngle = Quaternion.LookRotation(shot.Item3 - shot.Item2).eulerAngles;
                eye.SetPositionAndRotation(originalObserver, Quaternion.Euler(originalAngle));
                yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, shot.Item1 + ".png"));
                yield return null;
            }
            canvas.enabled = true;
            Time.timeScale = 1;
        }

        IEnumerator VerifyWindowsFlight()
        {
            // QA only. This injects virtual device events into the same action maps as a physical pad.
            string folder = Path.Combine(Application.persistentDataPath, "QA", "Phase14Flight");
            Directory.CreateDirectory(folder);
            var timer = Stopwatch.StartNew();
            float sampleTime = Time.unscaledTime;
            var frameTimes = new List<float>(220);
            var timing = new FrameTiming[1];
            double sampledCpu = 0, sampledGpu = 0;
            int cpuSamples = 0, gpuSamples = 0;
            string siteName = pilot.Site.ToString();
            bool movie = System.Environment.GetCommandLineArgs().Contains("--capture-tour");
            bool tour = movie || System.Environment.GetCommandLineArgs().Contains("--world-tour");
            float peakHeight = 0;
            int stage = 0;
            bool defaultFpv = onboard.enabled && !observer.enabled && onboard.targetTexture == null;
            var pad = InputSystem.AddDevice<Gamepad>();
            if (movie) StartCoroutine(CaptureTourFrames(folder));
            Vector3 start = flight.Body.position;
            var airborne = new GamepadState { leftStick = new Vector2(.25f, .78f), rightStick = new Vector2(.21f, .4f) };
            yield return null;
            InputSystem.QueueStateEvent(pad, (tour ? new GamepadState { leftStick = Vector2.up * .72f } : airborne).WithButton(GamepadButton.North));
            while (timer.Elapsed.TotalSeconds < (tour ? 9.8 : 1.8))
            {
                peakHeight = Mathf.Max(peakHeight, flight.Height);
                if (tour)
                {
                    double seconds = timer.Elapsed.TotalSeconds;
                    // From the shore a straight descent ends in water. Climb above
                    // the tree line and hold altitude for the final photograph instead.
                    bool overWater = pilot.Site == FlightSite.OpenRegion && pilot.Start == 4;
                    int next = overWater ? (seconds < 2.6 ? 0 : seconds < 8 ? 1 : 3)
                        : seconds < 1.25 ? 0 : seconds < 6.5 ? 1 : 2;
                    if (stage != next)
                    {
                        stage = next;
                        InputSystem.QueueStateEvent(pad, stage == 1
                            ? new GamepadState { rightStick = Vector2.up * .66f }
                            : stage == 3 ? new GamepadState() : new GamepadState { leftStick = Vector2.down * .73f });
                    }
                }
                frameTimes.Add(Time.unscaledDeltaTime * 1000);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
                {
                    if (timing[0].cpuFrameTime > 0) { sampledCpu += timing[0].cpuFrameTime; cpuSamples++; }
                    if (timing[0].gpuFrameTime > 0) { sampledGpu += timing[0].gpuFrameTime; gpuSamples++; }
                }
                yield return null;
            }
            float height = flight.Height;
            float moved = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(flight.Body.position.x, flight.Body.position.z));
            float heading = flight.Body.rotation.eulerAngles.y;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForEndOfFrame();
            if (!Application.isBatchMode) ScreenCapture.CaptureScreenshot(Path.Combine(folder, siteName + "-FreeFlight.png"));
            yield return null;
            RequestPhoto();
            yield return new WaitForEndOfFrame();
            if (!Application.isBatchMode) ScreenCapture.CaptureScreenshot(Path.Combine(folder, siteName + "-FPV.png"));
            float frameRate = frameTimes.Count / Mathf.Max(.1f, Time.unscaledTime - sampleTime);
            frameTimes.Sort();
            float p95 = frameTimes[Mathf.Min(frameTimes.Count - 1, Mathf.FloorToInt(frameTimes.Count * .95f))];
            float timeout = Time.unscaledTime + 4;
            while (photoBusy && Time.unscaledTime < timeout) yield return null;
            ChangePilotCamera(2);
            ShowPilotHud();
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, siteName + "-Operator.png"));
            ChangePilotCamera(4);
            ShowPilotHud();
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, siteName + "-Console.png"));
            bool passed = defaultFpv && flight.Motors && (tour ? peakHeight : height) > 1.3f && moved > .5f && onboard.targetTexture != null &&
                photoMessage == "Снимок сохранён";
            Debug.Log(FormattableReport());
            if (System.Environment.GetCommandLineArgs().Contains("--visual-benchmark"))
                yield return CaptureVisualBenchmark(folder);
            if (System.Environment.GetCommandLineArgs().Contains("--world-survey"))
                yield return CaptureWorldSurvey(folder);
            InputSystem.RemoveDevice(pad);
            yield return null;
            Application.Quit(passed ? 0 : 34);

            string FormattableReport() => System.FormattableString.Invariant(
                $"QA PILOT site={siteName} quality={pilot.Quality} start={pilot.Start} software_input=true passed={passed} default_fpv={defaultFpv} photo_saved={photoMessage == "Снимок сохранён"} landed={flight.Landed} height_m={height:F2} moved_m={moved:F2} heading_deg={heading:F1} rendered_fps={frameRate:F1} p95_ms={p95:F1} cpu_ms={sampledCpu / Mathf.Max(1,cpuSamples):F2} gpu_ms={sampledGpu / Mathf.Max(1,gpuSamples):F2} world_ready_ms={worldLoadingMs:F0} unity_alloc_mib={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576f:F1}");
        }
    }
}
