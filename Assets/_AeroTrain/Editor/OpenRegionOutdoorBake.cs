
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AeroTrain.Editor
{
    public static class OpenRegionOutdoorBake
    {
        const string Scratch = "Assets/OutdoorProbeScratch";
        const string Output = "Assets/_AeroTrain/Settings/Resources/OpenRegion/Polish/OutdoorLight.asset";

        public static void Build()
        {
            if (AssetDatabase.IsValidFolder(Scratch)) throw new InvalidOperationException(Scratch);
            AssetDatabase.CreateFolder("Assets", "OutdoorProbeScratch");
            try
            {
                var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var site = OpenRegionOutdoorLighting.CreateBakeGeometry(new GameObject("Region bake fixtures").transform);
                var proxy = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                proxy.color = new Color(.31f, .36f, .24f);
                AssetDatabase.CreateAsset(proxy, $"{Scratch}/Terrain IBL.mat");
                foreach (var renderer in site.GetComponentsInChildren<MeshRenderer>())
                {
                    bool land = renderer.name.StartsWith("Рельеф ", StringComparison.Ordinal);
                    var size = renderer.bounds.size;
                    if (!land && (Mathf.Max(size.x, size.z) < 1.8f || renderer.sharedMaterial == null ||
                        renderer.name.StartsWith("Дальний", StringComparison.Ordinal) ||
                        renderer.name.StartsWith("Река ", StringComparison.Ordinal))) continue;
                    var lod = renderer.GetComponentInParent<LODGroup>();
                    if (lod != null)
                    {
                        var levels = lod.GetLODs();
                        if (levels.Length > 1 && Array.IndexOf(levels[levels.Length - 1].renderers, renderer) < 0) continue;
                    }
                    if (land) renderer.sharedMaterial = proxy;
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.ContributeGI);
                    renderer.receiveGI = ReceiveGI.LightProbes;
                }
                var probes = new GameObject("Outdoor probes").AddComponent<LightProbeGroup>();
                const int sizeGrid = OpenRegionOutdoorLighting.Resolution;
                const float spacing = OpenRegionOutdoorLighting.Spacing;
                const float min = OpenRegionLayout.Minimum;
                var positions = new List<Vector3>(sizeGrid * sizeGrid + 900);
                for (int z = 0; z < sizeGrid; z++)
                for (int x = 0; x < sizeGrid; x++)
                    positions.Add(ToPoint(min + x * spacing, min + z * spacing));
                foreach (Vector2 cluster in new[] { OpenRegionLayout.Yard, OpenRegionLayout.Town, OpenRegionLayout.Farm, new Vector2(18, 19), new Vector2(18, 233) })
                for (int z = -4; z <= 4; z++)
                for (int x = -4; x <= 4; x++)
                    positions.Add(ToPoint(cluster.x + x * 7.5f, cluster.y + z * 7.5f));
                probes.probePositions = positions.ToArray();

                var settings = new LightingSettings
                {
                    bakedGI = true, realtimeGI = false, lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
                    mixedBakeMode = MixedLightingMode.IndirectOnly, lightmapMaxSize = 512, lightmapResolution = 1,
                    directSampleCount = 16, indirectSampleCount = 64, environmentSampleCount = 64, maxBounces = 2,
                };
                EditorSettings.useLegacyProbeSampleCount = false;
                AssetDatabase.CreateAsset(settings, $"{Scratch}/Parameters.lighting");
                Lightmapping.lightingSettings = settings;

                var sun = new GameObject("Scenario sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.lightmapBakeType = LightmapBakeType.Mixed;
                sun.shadows = LightShadows.Soft;
                RenderSettings.sun = sun;
                RenderSettings.ambientMode = AmbientMode.Skybox;
                var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/_AeroTrain/Materials/RuralSky.mat");
                var sky = new Material(source);
                AssetDatabase.CreateAsset(sky, $"{Scratch}/Sky.mat");
                RenderSettings.skybox = sky;

                var output = AssetDatabase.LoadAssetAtPath<OpenRegionOutdoorLighting>(Output);
                if (output == null)
                {
                    output = ScriptableObject.CreateInstance<OpenRegionOutdoorLighting>();
                    AssetDatabase.CreateAsset(output, Output);
                }
                var oldTextures = output.ground;
                output.ground = new Texture2D[3];
                output.coefficients = new float[3 * sizeGrid * sizeGrid * 27];
                var directions = new[] { Vector3.up };
                var rgb = new Color[1];
                for (int scenario = 0; scenario < 3; scenario++)
                {
                    var weather = EnvironmentProfile.Find(scenario == 0 ? EnvironmentProfile.Clear : scenario == 1 ? "overcast" : "evening-dusk");
                    sun.intensity = weather.sunlight * (scenario == 2 ? .12f : 1);
                    sun.color = Mathf.CorrelatedColorTemperatureToRGB(weather.kelvin);
                    sun.transform.rotation = Quaternion.Euler(weather.sunElevation, weather.sunBearing, 0);
                    sky.SetTexture("_MainTex", weather.sky != null ? weather.sky : source.GetTexture("_MainTex"));
                    sky.SetFloat("_Rotation", weather.skyRotation);
                    sky.SetFloat("_Exposure", scenario == 2 ? .23f : weather.skyExposure);
                    EditorUtility.SetDirty(sky);
                    EditorSceneManager.SaveScene(stage, $"{Scratch}/Region.unity");
                    if (!Lightmapping.Bake() || LightmapSettings.lightProbes == null || LightmapSettings.lightProbes.count < sizeGrid * sizeGrid)
                        throw new InvalidOperationException($"Progressive CPU failed for scenario {scenario}");
                    var pixels = new Color[sizeGrid * sizeGrid];
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        LightProbes.GetInterpolatedProbe(positions[i], null, out var light);
                        int packed = (scenario * pixels.Length + i) * 27;
                        for (int c = 0; c < 3; c++)
                        for (int k = 0; k < 9; k++)
                            output.coefficients[packed + c * 9 + k] = light[c,k];
                        light.Evaluate(directions, rgb);
                        var color = rgb[0];
                        pixels[i] = new Color(Mathf.Max(0, color.r), Mathf.Max(0, color.g), Mathf.Max(0, color.b), 1);
                    }
                    var texture = new Texture2D(sizeGrid, sizeGrid, TextureFormat.RGBAHalf, false, true)
                        { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Outdoor " + scenario };
                    texture.SetPixels(pixels);
                    texture.Apply(false, true);
                    AssetDatabase.AddObjectToAsset(texture, output);
                    output.ground[scenario] = texture;
                    Debug.Log($"REGION_BAKE scenario={scenario} light_probes={LightmapSettings.lightProbes.count} cell={pixels[sizeGrid * 20 + 20]}");
                }

                if (oldTextures != null)
                    foreach (var texture in oldTextures)
                        if (texture != null) UnityEngine.Object.DestroyImmediate(texture, true);
                EditorUtility.SetDirty(output);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(Scratch);
            }
        }

        static Vector3 ToPoint(float x, float z) => new(x, OpenRegionLayout.Elevation(x,z) + 1.55f, z);
    }
}
