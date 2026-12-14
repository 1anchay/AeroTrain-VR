
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AeroTrain.Editor
{
    public static class OpenRegionProbeBake
    {
        const string Output = "Assets/_AeroTrain/Settings/Resources/OpenRegion/HangarIndirect.asset";
        const string Scratch = "Assets/OpenRegionLightingScratch";

        public static void Build()
        {
            if (AssetDatabase.IsValidFolder(Scratch))
                throw new InvalidOperationException("The lighting scratch folder already exists.");
            AssetDatabase.CreateFolder("Assets", "OpenRegionLightingScratch");
            var staging = ScriptableObject.CreateInstance(typeof(OpenRegionProbeLighting)) as OpenRegionProbeLighting;
            staging.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                staging.day = Bake(staging, false);
                staging.night = Bake(staging, true);
                staging.hideFlags = HideFlags.None;
                var existing = AssetDatabase.LoadAssetAtPath<OpenRegionProbeLighting>(Output);
                if (existing == null) AssetDatabase.CreateAsset(staging, Output);
                else
                {
                    EditorUtility.CopySerialized(staging, existing);
                    EditorUtility.SetDirty(existing);
                }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(Scratch);
                if (staging != null && !AssetDatabase.Contains(staging)) Object.DestroyImmediate(staging);
            }
        }

        static float[] Bake(OpenRegionProbeLighting destination, bool night)
        {
            string label = night ? "night" : "day";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSettings.useLegacyProbeSampleCount = false;
            var settings = new LightingSettings
            {
                bakedGI = true,
                realtimeGI = false,
                lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
                mixedBakeMode = MixedLightingMode.IndirectOnly,
                lightmapMaxSize = 512,
                lightmapResolution = 4,
                directSampleCount = 32,
                indirectSampleCount = 128,
                environmentSampleCount = 128,
                maxBounces = 3
            };
            AssetDatabase.CreateAsset(settings, $"{Scratch}/{label}.lighting");
            Lightmapping.lightingSettings = settings;

            var hall = (GameObject)PrefabUtility.InstantiatePrefab(Resources.Load<GameObject>("WorldKit/open-hangar"));
            hall.transform.rotation = Quaternion.Euler(0, 180, 0);
            BakeStatic(hall);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Bake geometry for concrete apron";
            ground.transform.localScale = Vector3.one * 3;
            ground.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Visual14/concrete_floor_02");
            BakeStatic(ground);

            var skySource = AssetDatabase.LoadAssetAtPath<Material>("Assets/_AeroTrain/Materials/RuralSky.mat");
            var sky = new Material(skySource);
            if (night)
            {
                sky.SetFloat("_Exposure", .09f);
                sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_AeroTrain/Art/Skies/industrial_sunset_puresky.hdr"));
            }
            AssetDatabase.CreateAsset(sky, $"{Scratch}/{label}-sky.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.skybox = sky;
            RenderSettings.sun = AddLight(LightType.Directional, new Vector3(36, 155, 0), night ? .05f : 1.25f, new Color(1, .93f, .82f), 0);
            foreach (float z in new[] { -4f, 4f })
                AddLight(LightType.Point, new Vector3(0, 4.5f, z), night ? 8f : 3.2f, new Color(1, .83f, .63f), 13);

            const int nx = OpenRegionProbeLighting.CountX;
            const int ny = OpenRegionProbeLighting.CountY;
            const int nz = OpenRegionProbeLighting.CountZ;
            var positions = new Vector3[nx * ny * nz];
            var group = new GameObject("Hangar irradiance grid").AddComponent<LightProbeGroup>();
            for (int z = 0; z < nz; z++)
            for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++)
                positions[(z * ny + y) * nx + x] = OpenRegionProbeLighting.Position(x, y, z);
            group.probePositions = positions;
            EditorSceneManager.SaveScene(scene, $"{Scratch}/{label}.unity");
            if (!Lightmapping.Bake()) throw new InvalidOperationException("Lightmapper failed for " + label);
            if (LightmapSettings.lightProbes == null || LightmapSettings.lightProbes.count < positions.Length)
                throw new InvalidOperationException("Lighting bake did not produce the hangar probe grid");
            float[] coefficients = new float[positions.Length * OpenRegionProbeLighting.Channels];
            for (int z = 0; z < nz; z++)
            for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++)
            {
                LightProbes.GetInterpolatedProbe(OpenRegionProbeLighting.Position(x, y, z), null, out var harmonics);
                destination.Store(coefficients, x, y, z, harmonics);
            }
            Debug.Log($"AEROTRAIN_PROBES scenario={label} probes={LightmapSettings.lightProbes.count} energies={coefficients[0]:F3}/{coefficients[27]:F3}");
            return coefficients;
        }

        static void BakeStatic(GameObject root)
        {
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.ContributeGI);
        }

        static Light AddLight(LightType type, Vector3 positionOrAngles, float intensity, Color color, float range)
        {
            var light = new GameObject(type.ToString()).AddComponent<Light>();
            if (type == LightType.Directional) light.transform.eulerAngles = positionOrAngles;
            else light.transform.position = positionOrAngles;
            light.type = type;
            light.intensity = intensity;
            light.color = color;
            light.range = range;
            light.shadows = LightShadows.Soft;
            light.lightmapBakeType = LightmapBakeType.Mixed;
            return light;
        }
    }
}
