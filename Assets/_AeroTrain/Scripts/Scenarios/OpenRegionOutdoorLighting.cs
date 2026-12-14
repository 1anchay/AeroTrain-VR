
using UnityEngine;
using UnityEngine.Rendering;

namespace AeroTrain
{
    public sealed class OpenRegionOutdoorLighting : ScriptableObject
    {
        public const int Resolution = 41;
        public const float Spacing = 25;
        public Texture2D[] ground;
        public float[] coefficients;
        public bool Valid => ground?.Length == 3 && ground[0] != null && ground[1] != null && ground[2] != null &&
            coefficients?.Length == 3 * Resolution * Resolution * 27;

        public static GameObject CreateBakeGeometry(Transform anchor) => OpenRegion.CreateLightingGeometry(anchor);

        public static int Scenario(int weather) => weather == 7 ? 2 : weather is 1 or 2 or 3 or 4 ? 1 : 0;

        public SphericalHarmonicsL2 Sample(Vector3 p, int scenario)
        {
            float x = Mathf.Clamp((p.x - OpenRegionLayout.Minimum) / Spacing, 0, Resolution - 1);
            float z = Mathf.Clamp((p.z - OpenRegionLayout.Minimum) / Spacing, 0, Resolution - 1);
            int i = Mathf.Min(Mathf.FloorToInt(x), Resolution - 2);
            int j = Mathf.Min(Mathf.FloorToInt(z), Resolution - 2);
            x -= i;
            z -= j;
            SphericalHarmonicsL2 light = default;
            for (int c = 0; c < 3; c++)
            for (int k = 0; k < 9; k++)
            {
                int stride = (scenario * Resolution * Resolution + j * Resolution + i) * 27 + c * 9 + k;
                light[c,k] = Mathf.Lerp(
                    Mathf.Lerp(coefficients[stride], coefficients[stride + 27], x),
                    Mathf.Lerp(coefficients[stride + Resolution * 27], coefficients[stride + (Resolution + 1) * 27], x), z);
            }
            return light;
        }
    }

    internal sealed partial class OpenRegion
    {
        void RenderOutdoorProbes()
        {
            if (worldSize != OpenRegionLayout.Size) return;
            var volume = Resources.Load<OpenRegionOutdoorLighting>(Art + "Polish/OutdoorLight");
            if (volume == null || !volume.Valid) return;
            int scenario = OpenRegionOutdoorLighting.Scenario(weather);
            ground.SetTexture("_RegionIrradiance", volume.ground[scenario]);
            ground.SetFloat("_RegionProbeWeight", 1);

            MaterialPropertyBlock block = new();
            var sample = new SphericalHarmonicsL2[1];
            foreach (Transform item in root)
            {
                string name = item.name;
                if (name is not ("ranch-house" or "cottage-house" or "barn" or "farm-stand" or "warehouse" or
                    "house" or "open-hangar" or "container" or "painted_wooden_bench" or "mailbox" or "farm-gate")) continue;
                foreach (var renderer in item.GetComponentsInChildren<MeshRenderer>())
                {
                    if (renderer.lightProbeUsage == LightProbeUsage.CustomProvided) continue;
                    sample[0] = volume.Sample(renderer.bounds.center, scenario);
                    block.Clear();
                    renderer.GetPropertyBlock(block);
                    block.CopySHCoefficientArraysFrom(sample);
                    renderer.SetPropertyBlock(block);
                    renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
                }
            }
        }
    }
}
