
using UnityEngine;
using UnityEngine.Rendering;

namespace AeroTrain
{
    public sealed class OpenRegionProbeLighting : ScriptableObject
    {
        public static readonly Vector3 Origin = new(-9, .45f, -11);
        public static readonly Vector3 Spacing = new(3, 2.2f, 3.2f);
        public const int CountX = 7, CountY = 3, CountZ = 8, Channels = 27;
        public float[] day, night;
        public bool Valid => day?.Length == CountX * CountY * CountZ * Channels && night?.Length == day.Length;

        static int Index(int x, int y, int z) => ((z * CountY + y) * CountX + x) * Channels;

        public static Vector3 Position(int x, int y, int z) => Origin + Vector3.Scale(Spacing, new Vector3(x, y, z));

        public SphericalHarmonicsL2 Sample(Vector3 local, int weather)
        {
            var p = local - Origin;
            p = new Vector3(Mathf.Clamp(p.x / Spacing.x, 0, CountX - 1),
                Mathf.Clamp(p.y / Spacing.y, 0, CountY - 1), Mathf.Clamp(p.z / Spacing.z, 0, CountZ - 1));
            int x = Mathf.Min(Mathf.FloorToInt(p.x), CountX - 2);
            int y = Mathf.Min(Mathf.FloorToInt(p.y), CountY - 2);
            int z = Mathf.Min(Mathf.FloorToInt(p.z), CountZ - 2);
            float dusk = weather switch { 7 => 1, 3 => .56f, 2 or 4 => .37f, 1 => .23f, 5 => .18f, _ => 0 };
            SphericalHarmonicsL2 result = default;
            for (int dz = 0; dz < 2; dz++)
            for (int dy = 0; dy < 2; dy++)
            for (int dx = 0; dx < 2; dx++)
            {
                float weight = (dx == 0 ? x + 1 - p.x : p.x - x) *
                    (dy == 0 ? y + 1 - p.y : p.y - y) * (dz == 0 ? z + 1 - p.z : p.z - z);
                int start = Index(x + dx, y + dy, z + dz);
                for (int color = 0; color < 3; color++)
                for (int term = 0; term < 9; term++)
                {
                    int i = start + color * 9 + term;
                    result[color, term] += Mathf.Lerp(day[i], night[i], dusk) * weight;
                }
            }
            return result;
        }

        public void Store(float[] coefficients, int x, int y, int z, SphericalHarmonicsL2 harmonics)
        {
            int start = Index(x, y, z);
            for (int color = 0; color < 3; color++)
            for (int term = 0; term < 9; term++)
                coefficients[start + color * 9 + term] = harmonics[color, term];
        }
    }

    internal sealed partial class OpenRegion
    {
        static readonly string ProbeResource = Art + "HangarIndirect";

        void ApplyHallProbes(Transform hall)
        {
            var probes = Resources.Load<OpenRegionProbeLighting>(ProbeResource);
            if (probes == null || !probes.Valid) return;
            var block = new MaterialPropertyBlock();
            var coefficient = new SphericalHarmonicsL2[1];
            foreach (var renderer in hall.GetComponentsInChildren<MeshRenderer>())
            {
                Vector3 p = renderer.bounds.center - hall.position;
                coefficient[0] = probes.Sample(p, weather);
                block.Clear();
                renderer.GetPropertyBlock(block);
                block.CopySHCoefficientArraysFrom(coefficient);
                renderer.SetPropertyBlock(block);
                renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
            }
        }
    }
}
