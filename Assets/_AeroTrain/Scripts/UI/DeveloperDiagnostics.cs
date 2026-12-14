using System;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace AeroTrain
{
    public sealed class DeveloperDiagnostics : MonoBehaviour
    {
        readonly FrameTiming[] timings = new FrameTiming[1];
        ProfilerRecorder draws, gc;
        float smoothed;
        double cpu, gpu, startedAt;
        bool benchmark, probeInput;
        int keyboardEvents, pointerEvents;
        float nextInputSample;
        string benchmarkFile = "desktop-baseline.json";
        double seconds, totalCpu, totalGpu, totalDraws, totalGc;
        int frames, cpuFrames, gpuFrames, drawFrames, gcFrames;
        public double LoadMilliseconds { get; set; }
        public float Fps => smoothed > 0 ? 1 / smoothed : 0;
        public float AllocatedMiB => Profiler.GetTotalAllocatedMemoryLong() / 1048576f;

        void OnEnable()
        {
            draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            benchmark = Environment.GetCommandLineArgs().Contains("--benchmark") || TrainingInterface.BenchmarkPractice;
            startedAt = Time.realtimeSinceStartupAsDouble;
            probeInput = InputModeManager.QaRequested && Environment.GetCommandLineArgs().Contains("--probe-input");
            if (probeInput) InputSystem.onEvent += CountInput;
        }

        public void BeginFlightMeasurement()
        {
            if (!Environment.GetCommandLineArgs().Contains("--benchmark") && !TrainingInterface.BenchmarkPractice) return;
            benchmark = true;
            benchmarkFile = Environment.GetCommandLineArgs().Contains("--benchmark-environment") ? "desktop-environment.json" :
                Environment.GetCommandLineArgs().Contains("--benchmark-mission") ? "desktop-mission.json" : "desktop-flight-practice.json";
            startedAt = Time.realtimeSinceStartupAsDouble;
            seconds = totalCpu = totalGpu = totalDraws = totalGc = 0;
            frames = cpuFrames = gpuFrames = drawFrames = gcFrames = 0;
        }

        void OnDisable()
        {
            if (probeInput) InputSystem.onEvent -= CountInput;
            draws.Dispose();
            gc.Dispose();
        }

        void CountInput(InputEventPtr input, InputDevice device)
        {
            if (!input.IsA<StateEvent>() && !input.IsA<DeltaStateEvent>()) return;
            if (device is Keyboard) keyboardEvents++;
            else if (device is Mouse) pointerEvents++;
        }

        void Update()
        {
            if (probeInput && Time.unscaledTime >= nextInputSample)
            {
                nextInputSample = Time.unscaledTime + 3;
                Debug.Log($"QA INPUT focus={Application.isFocused} cursor={Cursor.lockState} keyboard={keyboardEvents} pointer={pointerEvents}");
            }
            smoothed = smoothed == 0 ? Time.unscaledDeltaTime : Mathf.Lerp(smoothed, Time.unscaledDeltaTime, .075f);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
            {
                cpu = timings[0].cpuFrameTime;
                gpu = timings[0].gpuFrameTime;
            }
            if (!benchmark || Time.realtimeSinceStartupAsDouble < startedAt + 2) return;

            frames++;
            seconds += Time.unscaledDeltaTime;
            if (cpu > 0) { totalCpu += cpu; cpuFrames++; }
            if (gpu > 0) { totalGpu += gpu; gpuFrames++; }
            if (draws.Valid && draws.LastValue > 0) { totalDraws += draws.LastValue; drawFrames++; }
            if (gc.Valid) { totalGc += gc.LastValue; gcFrames++; }
            if (seconds < 5) return;
            benchmark = false;
            var report = new Benchmark
            {
                fps = frames / seconds, frames = frames, seconds = seconds,
                cpu_ms = cpuFrames > 0 ? totalCpu / cpuFrames : -1,
                gpu_ms = gpuFrames > 0 ? totalGpu / gpuFrames : -1,
                draw_calls = drawFrames > 0 ? totalDraws / drawFrames : -1,
                gc_bytes_per_frame = gcFrames > 0 ? totalGc / gcFrames : -1,
                unity_allocated_mib = AllocatedMiB, scene_load_ms = LoadMilliseconds,
                resolution = Screen.width + "x" + Screen.height,
                processor = SystemInfo.processorType, memory_mib = SystemInfo.systemMemorySize,
                graphics = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString()
            };
            try
            {
                string root = Path.Combine(Application.persistentDataPath, "QA");
                Directory.CreateDirectory(root);
                File.WriteAllText(Path.Combine(root, benchmarkFile), JsonUtility.ToJson(report, true));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("QA: " + error.Message);
            }
            if (TrainingInterface.BenchmarkPractice) Application.Quit();
        }

        public string InputSummary => $"Фокус {Application.isFocused} · Курсор {Cursor.lockState}\n" +
            $"Устройства {InputSystem.devices.Count} · Клавиатура {Keyboard.current != null} · Мышь {Mouse.current != null}\n" +
            $"События клавиатуры {keyboardEvents} · указателя {pointerEvents}";

        public string Describe(TrainingSession session) =>
            $"{Fps:F1} FPS   ·   CPU {TimeLabel(cpu)}   ·   GPU {TimeLabel(gpu)}\n" +
            $"Память Unity {AllocatedMiB:F0} МиБ · Вызовы отрисовки {(draws.Valid ? draws.LastValue.ToString() : "н/д")}\n" +
            $"Сцена {SceneManager.GetActiveScene().name} · Вход {TimeLabel(LoadMilliseconds)}\n" +
            $"Ввод {InputModeManager.Active} / XR {(InputModeManager.IsDisplayRunning ? "активен" : "выключен")}\n" +
            $"Сессия {session.Phase} / {session.SessionType}\nВерсия {Application.version}\nЭксперимент {session.Id}";

        static string TimeLabel(double milliseconds) => milliseconds > 0 ? $"{milliseconds:F2} мс" : "н/д";

        [Serializable]
        sealed class Benchmark
        {
            public double fps, seconds, cpu_ms, gpu_ms, draw_calls, unity_allocated_mib, scene_load_ms, gc_bytes_per_frame;
            public int frames, memory_mib;
            public string resolution, processor, graphics, api;
        }
    }
}
