using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AeroTrain
{
    public sealed class EnvironmentView : MonoBehaviour
    {
        EnvironmentProfile profile;
        Material sky;
        readonly Dictionary<Material, Material> surfaces = new();
        (Transform plant, Quaternion rest)[] plants;

        public void Apply(EnvironmentProfile selected, bool animatePlants = true)
        {
            if (selected == null) return;
            profile = selected;
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.intensity = profile.sunlight;
                sun.color = Mathf.CorrelatedColorTemperatureToRGB(profile.kelvin);
                sun.transform.rotation = Quaternion.Euler(profile.sunElevation, profile.sunBearing, 0);
                sun.shadowStrength = Mathf.Lerp(1, .58f, profile.cloudCover);
            }
            RenderSettings.ambientSkyColor = profile.ambientSky;
            RenderSettings.ambientEquatorColor = profile.ambientEquator;
            RenderSettings.ambientGroundColor = profile.ambientGround;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = profile.reflections;
            RenderSettings.fog = profile.fogDensity > 0;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = profile.fogColor;
            RenderSettings.fogDensity = profile.fogDensity;
            if (RenderSettings.skybox != null)
            {
                sky = new Material(RenderSettings.skybox);
                if (profile.sky != null) sky.SetTexture("_MainTex", profile.sky);
                sky.SetFloat("_Exposure", profile.skyExposure);
                sky.SetFloat("_Rotation", profile.skyRotation);
                RenderSettings.skybox = sky;
                DynamicGI.UpdateEnvironment();
            }

            foreach (var mesh in GetComponentsInLocation<MeshRenderer>())
            {
                var original = mesh.sharedMaterial;
                if (original == null || original.name is not ("Asphalt" or "RoadShoulder" or "ApronConcrete")) continue;
                if (!surfaces.TryGetValue(original, out var local))
                {
                    local = new Material(original);
                    local.color *= profile.pavementTint;
                    local.SetFloat("_Smoothness", original.GetFloat("_Smoothness") * profile.pavementGloss);
                    surfaces.Add(original, local);
                }
                mesh.sharedMaterial = local;
            }
            if (!animatePlants) return;
            plants = GetComponentsInLocation<LODGroup>()
                .Where(t => t.name.StartsWith("Дуб") || t.name.StartsWith("Куст"))
                .Select(t => (t.transform, t.transform.localRotation)).ToArray();
        }

        IEnumerable<T> GetComponentsInLocation<T>() where T : Component =>
            gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>());

        void Update()
        {
            if (profile == null || plants == null) return;
            float time = Time.time * profile.swaySpeed;
            for (int i = 0; i < plants.Length; i++)
            {
                var (plant, rest) = plants[i];
                if (plant == null) continue;
                float bend = Mathf.Sin(time + i * 1.61f) * profile.swayDegrees;
                plant.localRotation = rest * Quaternion.Euler(bend * .45f, 0, bend);
            }
        }

        void OnDestroy()
        {
            if (sky != null) Destroy(sky);
            foreach (var local in surfaces.Values) Destroy(local);
        }
    }
}
