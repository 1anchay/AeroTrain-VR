
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

public sealed class Phase141BenchmarkRuntime : MonoBehaviour
{
    public Camera mainView, feedView;
    public RenderTexture feed;
    public RawImage panel;
    public string pipeline;

    IEnumerator Start()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        string folder = Path.Combine(Application.persistentDataPath, "Benchmark");
        Directory.CreateDirectory(folder);
        var timer = Stopwatch.StartNew();
        var times = new List<float>(1800);
        var timing = new FrameTiming[1];
        var wait = new WaitForEndOfFrame();
        int cpuCount = 0, gpuCount = 0;
        double cpu = 0, gpu = 0;
        while (timer.Elapsed.TotalSeconds < 13)
        {
            yield return wait;
            double seconds = timer.Elapsed.TotalSeconds;
            if (seconds < 4) continue;
            times.Add(Time.unscaledDeltaTime * 1000);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) == 0) continue;
            if (timing[0].cpuFrameTime > 0) { cpu += timing[0].cpuFrameTime; cpuCount++; }
            if (timing[0].gpuFrameTime > 0) { gpu += timing[0].gpuFrameTime; gpuCount++; }
        }
        times.Sort();
        float p99 = times[Mathf.Min(times.Count - 1, Mathf.CeilToInt(times.Count * .99f) - 1)];
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, pipeline + "-Yard.png"));
        yield return null;
        mainView.transform.SetPositionAndRotation(new Vector3(1.7f, 1.65f, -4.8f), Quaternion.LookRotation(new Vector3(-1.6f, -.4f, 6.9f)));
        yield return null;
        yield return wait;
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, pipeline + "-Interior.png"));
        var prior = RenderTexture.active;
        var pixels = new Texture2D(feed.width, feed.height, TextureFormat.RGB24, false);
        RenderTexture.active = feed;
        pixels.ReadPixels(new Rect(0, 0, feed.width, feed.height), 0, 0);
        RenderTexture.active = prior;
        byte[] image = pixels.EncodeToJPG(93);
        File.WriteAllBytes(Path.Combine(folder, pipeline + "-Feed.jpg"), image);
        var sample = pixels.GetPixels32();
        byte min = 255, max = 0;
        foreach (var color in sample)
        {
            min = (byte)Mathf.Min(min, color.g);
            max = (byte)Mathf.Max(max, color.g);
        }
        Destroy(pixels);
        using var process = Process.GetCurrentProcess();
        string result = FormattableString.Invariant(
            $"PIPELINE name={pipeline} size={Screen.width}x{Screen.height} frame_samples={times.Count} fps={1000 / (Sum(times) / times.Count):F2} p99_ms={p99:F2} cpu_ms={cpu / Math.Max(1, cpuCount):F2} gpu_ms={gpu / Math.Max(1, gpuCount):F2} unity_graphics_mib={Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576d:F1} process_private_mib={process.PrivateMemorySize64 / 1048576d:F1} render_texture={feed.width}x{feed.height} signal_range={min}-{max} jpeg_bytes={image.Length} openxr_hardware=false");
        File.WriteAllText(Path.Combine(folder, pipeline + ".txt"), result);
        Debug.Log(result);
        yield return null;
        Application.Quit(max > min + 10 ? 0 : 30);
    }

    static double Sum(List<float> values)
    {
        double value = 0;
        foreach (float interval in values) value += interval;
        return value;
    }
}
