
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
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
        static string EvidenceFolder => Path.Combine(Application.persistentDataPath, "QA", "Valley");

        readonly struct TourLeg
        {
            public readonly string Name;
            public readonly Vector3 Target;
            public readonly float Heading, Speed, Hold;
            public TourLeg(string name, float x, float y, float z, float heading, float speed = 8, float hold = 0)
            { Name = name; Target = new Vector3(x, y, z); Heading = heading; Speed = speed; Hold = hold; }
        }

        static readonly TourLeg[] RegionRoute =
        {
            new("takeoff", -3.45f, 4, -3.35f, 38, 2, 4),
            new("apron", 26.8f, 2.7f, 10, 0, 5, 2),
            new("ring", 27, 2.5f, 16, 0, 2.7f),
            new("ring-climb", 27, 8.3f, 17.5f, 0, 2.4f),
            new("raised-ring", 29, 8.6f, 23.8f, 6, 2.8f),
            new("tunnel", 28, 8.3f, 33, 0, 2.9f, 3),
            new("training-exit", 44, 13, 61, 25, 5),
            new("west-bank", 61, 29, 132, 15, 6, 5),
            new("forest", 53, 38, 210, 351, 6, 5),
            new("river", 117, 46, 247, 95, 6, 3),
            new("east-bank", 166, 42, 212, 151, 6, 3),
            new("approach", 210, 24, 148, 159, 6),
            new("yard", 226, 11, 104, 0, 4, 7),
            new("hangar-entry", 224, 2.8f, 118, 0, 2, 3),
            new("interior", 224, 2.7f, 131, 0, 1.8f, 8),
            new("hangar-exit", 224, 2.8f, 117, 180, 2.5f),
            new("second-hall-approach", 249, 10, 112.6f, 20, 4),
            new("second-hall-entry", 254, 2.8f, 123, 0, 2.3f, 2),
            new("second-hall-interior", 254, 2.8f, 136.1f, 0, 2.0f, 3),
            new("second-hall-exit", 254, 2.8f, 121, 180, 2.3f),
            new("yard-exit", 225, 12, 93, 262, 4, 4),
            new("bridge", 104, 14, 92, 267, 6, 5),
            new("west-crossing", 13, 24, 92, 267, 7),
            new("town-approach", -118, 29, 120, 310, 7),
            new("town", -158, 9.5f, 102, 3, 5, 12),
            new("street", -158, 7.8f, 140, 180, 4.3f, 5),
            new("farm-road", -153, 27, -46, 183, 8, 3),
            new("farm-approach", -186, 14, -119, 213, 6),
            new("farm", -196, 8.1f, -155, 202, 4, 8),
            new("landing", -195, -.03f, -155, 190, 2)
        };

        IEnumerator RecordRegionFlight(bool collision)
        {
            var args = Environment.GetCommandLineArgs();
            bool weatherFlight = args.Contains("--region-weather-flight");
            string tag = collision ? "Collision" : weatherFlight ? "Weather-" + pilot.Weather : "Tour";
            string folder = Path.Combine(EvidenceFolder, tag);
            bool profile = args.Contains("--region-profile");
            bool capture = !profile && !args.Contains("--region-no-capture");
            if (profile) tag = "Profile-" + pilot.Quality + "-" + pilot.Weather;
            Directory.CreateDirectory(capture ? folder : EvidenceFolder);
            var legs = collision ? new[]
            {
                new TourLeg("lift", 221, 2.65f, 105, 5, 2.6f, 1.0f),
                new TourLeg("collision-approach", 224, 2.7f, 123, 0, 4.7f),
                new TourLeg("collision", 224, 2.6f, 150, 0, 8.8f, .8f),
                new TourLeg("after-contact", 222.2f, 2.1f, 125.7f, 180, 3, 1),
                new TourLeg("damaged-landing", 222.2f, -.03f, 125.7f, 180, 2, 1)
            } : weatherFlight ? RegionRoute.Take(7).ToArray() : profile ? RegionRoute.Take(16).ToArray() : RegionRoute;
            var pad = InputSystem.AddDevice<Gamepad>();
            var clock = Stopwatch.StartNew();
            var frames = new List<float>(18000);
            var frameInfo = new FrameTiming[1];
            using var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            var trace = new List<(double time, string zone, float frame, int cells, long gc)>(22000);
            double cpu = 0, gpu = 0;
            int cpuCount = 0, gpuCount = 0;
            int leg = 0, image = 0, changes = 0, lastActive = region.ActiveSectors;
            double nearSince = -1, nextSample = 0, legStart = 0, nextImage = 0;
            float distance = 0, fastest = 0, longestStep = 0;
            Vector3 previous = flight.Body.position;
            int initialCollision = flight.Damage.Impacts;
            bool tourFinished = false;
            using var track = new StreamWriter(Path.Combine(EvidenceFolder, tag + ".csv"));
            track.WriteLine("real_seconds,leg,x,y,z,speed,charge,impacts,rotor_lift,landed,active_sectors,private_mib,unity_graphics_mib");
            using var process = Process.GetCurrentProcess();
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.up * .72f }.WithButton(GamepadButton.North));

            while (clock.Elapsed.TotalSeconds < (collision || weatherFlight ? 85 : profile ? 225 : 490))
            {
                double elapsed = clock.Elapsed.TotalSeconds;
                Vector3 p = flight.Body.position;
                Vector3 velocity = flight.Body.linearVelocity;
                float step = Vector3.Distance(previous, p);
                distance += step;
                longestStep = Mathf.Max(longestStep, step);
                fastest = Mathf.Max(fastest, velocity.magnitude);
                previous = p;
                int active = region.ActiveSectors;
                if (active != lastActive) { changes++; lastActive = active; }
                bool landed = flight.Airborne && flight.Landed;
                TourLeg destination = legs[leg];
                Vector3 displacement = destination.Target - p;
                Quaternion heading = Quaternion.Euler(0, flight.Body.rotation.eulerAngles.y, 0);
                Vector3 requested = displacement * .88f - velocity * .33f;
                Vector3 local = Quaternion.Inverse(heading) * requested;
                bool last = !weatherFlight && !profile && leg == legs.Length - 1;
                float horizontal = new Vector2(displacement.x, displacement.z).magnitude;
                bool near = last ? landed && (collision || horizontal < 5)
                    : horizontal < (destination.Speed > 5 ? 2.4f : 1.3f) && Mathf.Abs(displacement.y) < (destination.Speed > 5 ? 1.8f : .65f);
                if (collision && destination.Name == "collision" && flight.Damage.Impacts > 0) near = true;
                if (collision && destination.Name == "after-contact")
                    near = elapsed - legStart > 10 && velocity.magnitude < 1 && p.z < 135;
                if (near && nearSince < 0) nearSince = elapsed;
                if (!near && horizontal > 2.45f && destination.Name != "collision") nearSince = -1;
                if (!tourFinished && nearSince >= 0 && elapsed - nearSince >= destination.Hold)
                {
                    Debug.Log(FormattableString.Invariant($"REGION LEG id={destination.Name} seconds={elapsed:F2} at={p.x:F2}/{p.y:F2}/{p.z:F2}"));
                    if (collision && destination.Name == "collision" && flight.Damage.Impacts > initialCollision)
                    {
                        ChangePilotCamera(0);
                        ShowPilotHud();
                    }
                    if (leg < legs.Length - 1)
                    { leg++; nearSince = -1; legStart = elapsed; }
                    else tourFinished = true;
                }
                if (elapsed - legStart > 53 && !tourFinished)
                {
                    Debug.LogWarning(FormattableString.Invariant($"REGION LEG TIMEOUT id={destination.Name} p={p.x:F2}/{p.y:F2}/{p.z:F2}"));
                    break;
                }

                float yaw = Mathf.DeltaAngle(flight.Body.rotation.eulerAngles.y, destination.Heading);
                Vector2 stick = Vector2.ClampMagnitude(new Vector2(local.x, local.z) / flight.tuning.maximumSpeed, destination.Speed / flight.tuning.maximumSpeed);
                float rise = Mathf.Clamp(displacement.y * .38f, -.68f, .84f);
                if (last && horizontal > 2.6f && p.y < 3.3f) rise = .02f;
                if (last && horizontal < 1.35f) rise = -.56f;
                if (collision && last)
                {
                    stick = Vector2.zero;
                    rise = -.42f;
                }
                if (elapsed > .1 && !tourFinished && !flight.Damage.Critical)
                    InputSystem.QueueStateEvent(pad, new GamepadState
                    {
                        leftStick = new Vector2(ShapeAxis(yaw * .016f), ShapeAxis(rise)),
                        rightStick = ShapeStick(stick)
                    });
                else if (tourFinished || flight.Damage.Critical)
                    InputSystem.QueueStateEvent(pad, new GamepadState());

                if (!capture)
                {
                    frames.Add(Time.unscaledDeltaTime * 1000);
                    if (profile)
                        trace.Add((elapsed, destination.Name, Time.unscaledDeltaTime * 1000, region.ChangedDetailCells, gc.Valid ? gc.LastValue : -1));
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, frameInfo) > 0)
                    {
                        if (frameInfo[0].cpuFrameTime is > 0 and < 500) { cpu += frameInfo[0].cpuFrameTime; cpuCount++; }
                        if (frameInfo[0].gpuFrameTime is > 0 and < 500) { gpu += frameInfo[0].gpuFrameTime; gpuCount++; }
                    }
                }
                if (elapsed >= nextSample)
                {
                    nextSample += .5;
                    process.Refresh();
                    track.WriteLine(FormattableString.Invariant(
                        $"{elapsed:F2},{destination.Name},{p.x:F2},{p.y:F2},{p.z:F2},{velocity.magnitude:F2},{flight.Charge:F2},{flight.Damage.Impacts},{flight.Damage.Lift:F3},{landed},{active},{process.PrivateMemorySize64 / 1048576f:F1},{UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576f:F1}"));
                    track.Flush();
                }
                if (capture && elapsed >= nextImage)
                {
                    nextImage = elapsed + .093;
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{image++:00000}-{elapsed:F3}.png".Replace(',', '.')));
                }
                else yield return null;

                if (!collision && tourFinished && elapsed >= (capture && !weatherFlight ? 365 : 1)) break;
                if (collision && tourFinished && elapsed >= 20) break;
                if (flight.Damage.Critical && elapsed > legStart + 6) break;
            }

            if (profile)
            {
                using var frameOutput = new StreamWriter(Path.Combine(EvidenceFolder, tag + "-frame.csv"));
                frameOutput.WriteLine("sec,leg,frame_ms,activated_cells,gc_bytes");
                foreach (var value in trace)
                    frameOutput.WriteLine(FormattableString.Invariant($"{value.time:F4},{value.zone},{value.frame:F4},{value.cells},{value.gc}"));
            }
            InputSystem.RemoveDevice(pad);
            frames.Sort();
            float p99 = frames.Count == 0 ? 0 : frames[Mathf.Clamp(Mathf.CeilToInt(.99f * frames.Count) - 1, 0, frames.Count - 1)];
            float onePercentLow = frames.Count == 0 ? 0 : 1000 / frames.Skip(frames.Count - Mathf.Max(1, Mathf.CeilToInt(.01f * frames.Count))).Average();
            bool passed = tourFinished && (!collision || flight.Damage.Impacts > initialCollision && flight.Damage.Lift < .999f);
            Debug.Log(FormattableString.Invariant(
                $"REGION EVIDENCE mode={tag} passed={passed} captured={capture} frames={image} seconds={clock.Elapsed.TotalSeconds:F2} distance_m={distance:F2} max_speed={fastest:F2} max_frame_step_m={longestStep:F2} sector_changes={changes} impacts={flight.Damage.Impacts} lift={flight.Damage.Lift:F3} landed={flight.Landed} landing_speed={flight.LastLandingSpeed:F2} p99_ms={p99:F2} low_1pct_fps={onePercentLow:F2} avg_fps={(frames.Count > 0 ? 1000 / frames.Average() : 0):F2} cpu_ms={cpu / Mathf.Max(1, cpuCount):F2} gpu_ms={gpu / Mathf.Max(1, gpuCount):F2} world_ready_ms={worldLoadingMs:F0}"));
            yield return null;
            Application.Quit(passed ? 0 : 35);
        }

        static Vector2 ShapeStick(Vector2 value)
        {
            float magnitude = value.magnitude;
            if (magnitude < .015f) return Vector2.zero;
            float input = Mathf.Lerp(.12f, 1, magnitude);
            return value / magnitude * Mathf.Lerp(InputSystem.settings.defaultDeadzoneMin,
                InputSystem.settings.defaultDeadzoneMax, input);
        }

        static float ShapeAxis(float value)
        {
            if (Mathf.Abs(value) < .02f) return 0;
            return Mathf.Sign(value) * Mathf.Lerp(.12f, 1, Mathf.Clamp01(Mathf.Abs(value)));
        }

        IEnumerator CaptureRegionComparison()
        {
            string output = Path.Combine(EvidenceFolder, "Comparison");
            Directory.CreateDirectory(output);
            flightPause = true;
            Time.timeScale = 0;
            canvas.enabled = false;
            ChangePilotCamera(1);
            yield return new WaitForSecondsRealtime(1.3f);
            static Vector3 Above(float x, float z, float height) => new(x, OpenRegionLayout.Elevation(x, z) + height, z);
            var views = ComparisonPoses(FlightSite.Training).Concat(new[]
            {
                ("ContainerYard", new Vector3(193, 2.4f, 96), new Vector3(193, 2.3f, 114)),
                ("HangarInterior", new Vector3(224, 3.3f, 123), new Vector3(225, 2.2f, 131)),
                ("UrbanStreet", new Vector3(-159, 4, 88), new Vector3(-156, 3.2f, 119)),
                ("TownPorch", new Vector3(-159.5f,1.72f,101.2f),new Vector3(-168,1.7f,99)),
                ("EastGarden", new Vector3(-155.2f,1.64f,123),new Vector3(-145,2.15f,120)),
                ("TownLane", new Vector3(-155.7f,2.35f,151),new Vector3(-157,2,118)),
                ("TreeLine", Above(35, 215, 3.4f), Above(22, 225, 3.9f)),
                ("Glade", Above(45, 222, 1.45f), Above(40, 223, .48f)),
                ("Canopy", Above(14, 243, 17), Above(22, 218, 6)),
                ("Woodland", new Vector3(34, 31, 220), new Vector3(48, 23.8f, 240)),
                ("Bank", new Vector3(121, 2.4f, 174), new Vector3(137, .4f, 192)),
                ("Valley", new Vector3(110, 31, 138), new Vector3(136, 4, 209)),
                ("River", new Vector3(133, 5.7f, 173), new Vector3(141, .3f, 201)),
                ("Region", new Vector3(31, 120, -70), new Vector3(72, 0, 149)),
                ("SecondHangar", new Vector3(254, 3.2f, 128), new Vector3(253, 2.3f, 138)),
                ("Farm", new Vector3(-194, 20, -123), new Vector3(-213, 2, -162)),
                ("Bridge", new Vector3(72, 10.1f, 80), new Vector3(106, 0, 92)),
                ("WorkshopDetail", new Vector3(218.9f, 1.32f, 126.6f), new Vector3(217.2f, .52f, 130.4f)),
                ("MetalDetail", new Vector3(249, 3.2f, 130), new Vector3(247.45f, 3.5f, 135)),
                ("AsphaltDetail", new Vector3(-65, .56f, 99.3f), new Vector3(-63.5f, -.01f, 101.9f)),
                ("FacadeDetail", new Vector3(-168, 3.3f, 126), new Vector3(-164, 3.6f, 113)),
                ("ForestFloor", new Vector3(45, 28.5f, 231), new Vector3(38, 27, 237))
            });
            if (pilot.Weather is 3 or 4 or 7)
            {
                string name = pilot.Weather == 3 ? "Sunset" : pilot.Weather == 4 ? "Rain" : "Night";
                views = new[] { (name, new Vector3(24, 4.5f, 10), new Vector3(26, 3.5f, 30)),
                    (name + "-Industry", new Vector3(218, 9.5f, 101), new Vector3(231, 2.6f, 132)) };
            }
            foreach (var (id, eye, aim) in views)
            {
                region.Tick(true, eye);
                onboard.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
                onboard.fieldOfView = 72;
                // Warm the eye adaptation after jumping between indoor and outdoor poses.
                if (id is "WorkshopDetail" or "HangarInterior" or "SecondHangar" or "MetalDetail" or "UrbanStreet" or "AsphaltDetail" or "Farm")
                    yield return new WaitForSecondsRealtime(1.7f);
                yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(output, id + ".png"));
                Debug.Log(FormattableString.Invariant($"REGION FRAME name={id} eye={eye.x:F2}/{eye.y:F2}/{eye.z:F2} aim={aim.x:F2}/{aim.y:F2}/{aim.z:F2} size={Screen.width}x{Screen.height} weather={pilot.Weather}"));
                yield return null;
            }
            Application.Quit();
        }
    }
}
