using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Debug = UnityEngine.Debug;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        IEnumerator VerifyWindowsFlight()
        {
            // QA only. This injects virtual device events into the same action maps as a physical pad.
            string folder = Path.Combine(Application.persistentDataPath, "QA", "Phase12Flight");
            Directory.CreateDirectory(folder);
            var timer = Stopwatch.StartNew();
            float sampleTime = Time.unscaledTime;
            int frames = 0;
            bool defaultFpv = onboard.enabled && !observer.enabled && onboard.targetTexture == null;
            var pad = InputSystem.AddDevice<Gamepad>();
            Vector3 start = flight.Body.position;
            var airborne = new GamepadState { leftStick = new Vector2(.25f, .78f), rightStick = new Vector2(.21f, .4f) };
            yield return null;
            InputSystem.QueueStateEvent(pad, airborne.WithButton(GamepadButton.North));
            while (timer.Elapsed.TotalSeconds < 1.8)
            {
                frames++;
                yield return null;
            }
            float height = flight.Height;
            float moved = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(flight.Body.position.x, flight.Body.position.z));
            float heading = flight.Body.rotation.eulerAngles.y;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForEndOfFrame();
            if (!Application.isBatchMode) ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Windows-FreeFlight.png"));
            yield return null;
            RequestPhoto();
            yield return new WaitForEndOfFrame();
            if (!Application.isBatchMode) ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Windows-FPV.png"));
            float frameRate = frames / Mathf.Max(.1f, Time.unscaledTime - sampleTime);
            float timeout = Time.unscaledTime + 4;
            while (photoBusy && Time.unscaledTime < timeout) yield return null;
            ChangePilotCamera(2);
            ShowPilotHud();
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Windows-Operator.png"));
            ChangePilotCamera(4);
            ShowPilotHud();
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "Windows-Console.png"));
            bool passed = defaultFpv && flight.Motors && height > 1.3f && moved > .5f && onboard.targetTexture != null &&
                photoMessage == "Снимок сохранён";
            Debug.Log(FormattableReport());
            InputSystem.RemoveDevice(pad);
            yield return null;
            Application.Quit(passed ? 0 : 34);

            string FormattableReport() => System.FormattableString.Invariant(
                $"QA PILOT software_input=true passed={passed} default_fpv={defaultFpv} photo_saved={photoMessage == "Снимок сохранён"} height_m={height:F2} moved_m={moved:F2} heading_deg={heading:F1} rendered_fps={frameRate:F1} unity_alloc_mib={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576f:F1}");
        }
    }
}
