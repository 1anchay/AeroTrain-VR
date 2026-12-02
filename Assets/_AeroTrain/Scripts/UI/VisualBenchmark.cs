using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        IEnumerator CaptureTourFrames(string root)
        {
            string run = $"{pilot.Site}-{pilot.Start}-{pilot.Weather}-{Guid.NewGuid():N}";
            string folder = Path.Combine(root, "Tours", run);
            Directory.CreateDirectory(folder);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var frameInterval = new WaitForSecondsRealtime(.067f);
            int frame = 0;
            while (clock.Elapsed.TotalSeconds < 9.7)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{frame++:0000}.png"));
                yield return frameInterval;
            }
            Debug.Log(FormattableString.Invariant($"TOUR CAPTURE run={run} frames={frame} seconds={clock.Elapsed.TotalSeconds:F3}"));
        }

        IEnumerator CaptureVisualBenchmark(string root)
        {
            bool reference = Environment.GetCommandLineArgs().Contains("--visual-baseline");
            string output = Path.Combine(root, reference ? "Reference" : "Phase14");
            Directory.CreateDirectory(output);
            float oldScale = Time.timeScale;
            Time.timeScale = 0;
            yield return new WaitForSecondsRealtime(.22f);
            bool priorPause = flightPause;
            flightPause = true;
            canvas.enabled = false;
            ChangePilotCamera(1);
            var shots = pilot.Weather switch
            {
                3 => new[] { ("Sunset", new Vector3(24, 4.5f, 10), new Vector3(26, 3.5f, 30)) },
                4 => new[] { ("Rain", new Vector3(24, 4.5f, 10), new Vector3(26, 3.5f, 30)) },
                7 => new[] { ("Night", new Vector3(24, 4.5f, 10), new Vector3(26, 3.5f, 30)) },
                _ => ComparisonPoses(pilot.Site)
            };
            foreach (var (id, eye, aim) in shots)
            {
                onboard.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
                onboard.fieldOfView = 72;
                yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(output, id + ".png"));
                yield return null;
                Debug.Log(FormattableString.Invariant($"VISUAL QA name={id} reference={reference} eye={eye.x:F2}/{eye.y:F2}/{eye.z:F2} aim={aim.x:F2}/{aim.y:F2}/{aim.z:F2} fov=72 resolution={Screen.width}x{Screen.height} weather={pilot.Weather}"));
            }
            canvas.enabled = true;
            flightPause = priorPause;
            Time.timeScale = oldScale;
        }

        static (string, Vector3, Vector3)[] ComparisonPoses(FlightSite site) => site switch
        {
            FlightSite.Training => new[] {
                ("Apron", new Vector3(25, 3, 7), new Vector3(28, 2.0f, 16)),
                ("GroundDetail", new Vector3(24.9f, 1.25f, 8.9f), new Vector3(26.4f, .16f, 13f)),
                ("Gates", new Vector3(26.8f, 2.7f, 10), new Vector3(28, 3.2f, 22)),
                ("Tunnel", new Vector3(28, 3, 23), new Vector3(28, 3, 33)) },
            FlightSite.Industrial => new[] {
                ("ContainerYard", new Vector3(23, 2.4f, 6), new Vector3(23, 2.3f, 24)),
                ("HangarInterior", new Vector3(34, 3.3f, 38), new Vector3(35, 2.2f, 46)) },
            FlightSite.Urban => new[] { ("UrbanStreet", new Vector3(109, 4, -3), new Vector3(112, 3.2f, 28)) },
            _ => new[] { ("Woodland", new Vector3(119, 7.6f, 3), new Vector3(128, 4.7f, 23)),
                         ("River", new Vector3(168, 5.8f, 14), new Vector3(167, -.7f, 33)) }
        };
    }
}
