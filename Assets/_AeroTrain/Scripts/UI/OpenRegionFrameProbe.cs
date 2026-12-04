
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        readonly struct FrameSample
        {
            public readonly float Total;
            public readonly double Cpu, Gpu;
            public readonly long Gc, Batches;
            public readonly int Activations;
            public FrameSample(float time, FrameTiming timing, long gc, long batches, int activations)
            { Total = time; Cpu = timing.cpuFrameTime; Gpu = timing.gpuFrameTime; Gc = gc; Batches = batches; Activations = activations; }
        }

        IEnumerator SampleRegionZones()
        {
            Directory.CreateDirectory(EvidenceFolder);
            string label = $"{pilot.Quality}-{pilot.Weather}";
            using var output = new StreamWriter(Path.Combine(EvidenceFolder, "Frames-" + label + ".csv"));
            output.WriteLine("zone,frame,frame_ms,cpu_ms,gpu_ms,gc_bytes,batches,activation_count");
            using var allocations = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            var measurement = new FrameTiming[1];
            var cases = new (string Name, Vector3 Eye, Vector3 Target)[]
            {
                ("course", new(24.6f,3,7.1f), new(28,2.4f,24)),
                ("grove", new(44,31,221), new(21,27,249)),
                ("yard", new(204,6,104), new(225,2.2f,128)),
                ("hall-1", new(224,2.7f,123), new(224,2,134)),
                ("hall-2", new(254,2.7f,128), new(254,2,140)),
                ("town", new(-158,4.6f,105), new(-157,2.8f,142)),
                ("river", new(124,4,162), new(136,-.1f,193)),
                ("farm", new(-199,8,-142), new(-211,1.8f,-167))
            };
            flightPause = true;
            canvas.enabled = false;
            ChangePilotCamera(1);
            foreach (var (zone, eye, target) in cases)
            {
                if (pilot.Weather != 0 && zone is not ("yard" or "hall-1" or "grove")) continue;
                onboard.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                onboard.fieldOfView = 72;
                region.Tick(true, eye);
                yield return new WaitForSecondsRealtime(1.7f);
                var frames = new List<FrameSample>(1400);
                double end = Time.realtimeSinceStartupAsDouble + 8.5;
                while (Time.realtimeSinceStartupAsDouble < end)
                {
                    FrameTimingManager.CaptureFrameTimings();
                    bool exists = FrameTimingManager.GetLatestTimings(1, measurement) > 0;
                    frames.Add(new FrameSample(Time.unscaledDeltaTime * 1000, exists ? measurement[0] : default,
                        allocations.Valid ? allocations.LastValue : -1, draws.Valid ? draws.LastValue : -1, region.ChangedDetailCells));
                    yield return null;
                }
                for (int i = 0; i < frames.Count; i++)
                {
                    var value = frames[i];
                    output.WriteLine(FormattableString.Invariant($"{zone},{i},{value.Total:F4},{value.Cpu:F4},{value.Gpu:F4},{value.Gc},{value.Batches},{value.Activations}"));
                }
                output.Flush();
                var sorted = frames.Select(t => t.Total).OrderByDescending(t => t).ToArray();
                var gpu = frames.Where(t => t.Gpu is > 0 and < 500).Select(t => t.Gpu);
                var cpu = frames.Where(t => t.Cpu is > 0 and < 500).Select(t => t.Cpu);
                double low = 1000 / sorted.Take(Mathf.Max(1, Mathf.CeilToInt(sorted.Length * .01f))).Average();
                Debug.Log(FormattableString.Invariant(
                    $"REGION_ZONE name={zone} quality={pilot.Quality} weather={pilot.Weather} size={Screen.width}x{Screen.height} count={frames.Count} fps={1000/sorted.Average():F2} low_1pct={low:F2} cpu_ms={cpu.DefaultIfEmpty().Average():F2} gpu_ms={gpu.DefaultIfEmpty().Average():F2} worst_ms={sorted[0]:F2}"));
            }
            Application.Quit();
        }
    }
}
