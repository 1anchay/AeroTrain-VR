using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AeroTrain.Editor
{
    public static partial class TrainingGroundBuilder
    {
        const string WorldArt = Art + "World/";
        const string LocationSettings = Root + "Settings/Resources/Locations/";
        const string PreviewPath = LocationSettings + "TrainingGround.jpg";

        static void BuildWorldDetails()
        {
            var concrete = WorldMaterial("ApronConcrete", WorldArt + "concrete/", "body.jpg", Color.white, .3f, 0);
            concrete.mainTextureScale = Vector2.one / 3.7f;
            Surface("Бетонная площадка у ангара", -22, 10.03f, 1.5f, 21.2f, 20, .028f, concrete, true);
            Surface("Основание рабочего места", -8.1f, -8.25f, -4.03f, -5.2f, 1, .031f, concrete);

            var hangar = WorldModel("Ангар обслуживания", "hangar", new Vector3(-10.4f, 0, 27), 180, 19.6f);
            AddHangarColliders(hangar);
            for (int i = 0; i < 3; i++)
            {
                float x = 14 + 4 * i;
                var rail = WorldModel("Стальное ограждение " + (i + 1), "guard-rail", AtGrade(x, 11), 0, 4f);
                AddStructureCollider(rail);
            }

            WorldModel("Знак STOP", "stop-sign", AtGrade(12.1f, 4.7f), 205, .8f);
            WorldModel("Опора освещения перрона", "street-light", AtGrade(13.9f, -1.1f), -95, 1.65f);
            WorldModel("Дорожная опора освещения", "street-light", AtGrade(-21.4f, 10.65f), 94, 1.65f);

            var shrubs = new GameObject("Растительность обочин");
            var shrubNear = AssetDatabase.LoadAssetAtPath<GameObject>(WorldArt + "shrub/model.obj");
            var shrubFar = AssetDatabase.LoadAssetAtPath<GameObject>(WorldArt + "shrub/distance.obj");
            var leaves = WorldMaterial("RoadsideShrub", WorldArt + "shrub/", "leaf.png", new Color(.77f, .81f, .68f), .27f, 0);
            leaves.SetFloat("_AlphaClip", 1);
            leaves.SetFloat("_Cutoff", .5f);
            leaves.SetFloat("_Cull", 0);
            leaves.EnableKeyword("_ALPHATEST_ON");
            leaves.SetOverrideTag("RenderType", "TransparentCutout");
            leaves.renderQueue = (int)RenderQueue.AlphaTest;

            var random = new System.Random(71257);
            var banks = new[] { new Vector2(-14, -1), new Vector2(16, 3), new Vector2(-20, 15), new Vector2(15, 16),
                new Vector2(22, 21), new Vector2(3, 24), new Vector2(-25, 27), new Vector2(29, 27) };
            foreach (var bank in banks)
            for (int i = 0; i < 4; i++)
            {
                float x = bank.x + (float)(random.NextDouble() - .5) * 3.5f;
                float z = bank.y + (float)(random.NextDouble() - .5) * 2.2f;
                var plant = new GameObject("Куст у обочины");
                plant.transform.SetParent(shrubs.transform, false);
                plant.transform.SetPositionAndRotation(AtGrade(x, z), Quaternion.Euler(0, random.Next(360), 0));
                plant.transform.localScale = Vector3.one * Mathf.Lerp(.85f, 1.55f, (float)random.NextDouble());
                var near = AddPlantMesh(shrubNear, plant.transform, leaves);
                var far = AddPlantMesh(shrubFar, plant.transform, leaves);
                var lod = plant.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(.06f, near), new LOD(.015f, far) });
                lod.RecalculateBounds();
            }
        }

        static Vector3 AtGrade(float x, float z) => new(x, Elevation(x, z) + .035f, z);

        static Renderer[] AddPlantMesh(GameObject source, Transform parent, Material material)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.transform.SetParent(parent, false);
            var renderers = instance.GetComponentsInChildren<MeshRenderer>();
            // Work in source units and preserve author UVs across the two LODs.
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.OccludeeStatic);
            }
            instance.transform.position -= Vector3.up * (bounds.min.y - parent.position.y);
            return renderers;
        }

        [Serializable] sealed class WorldPalette { public WorldPaint[] materials; }
        [Serializable] sealed class WorldPaint { public string name, texture; public float r, g, b, roughness, metallic; }

        static GameObject WorldModel(string title, string slug, Vector3 location, float yaw, float width)
        {
            string folder = WorldArt + slug + "/";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "model.obj");
            var root = new GameObject(title) { isStatic = true };
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
            model.transform.SetParent(root.transform, false);
            var palette = JsonUtility.FromJson<WorldPalette>(File.ReadAllText(folder + "palette.json"));
            var materials = palette.materials.ToDictionary(p => p.name, p =>
                WorldMaterial(slug + "_" + p.name, folder, p.texture, new Color(p.r, p.g, p.b), 1 - p.roughness, p.metallic));
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => materials[m.name]).ToArray();
                renderer.gameObject.isStatic = true;
            }
            float scale = width / Mathf.Max(bounds.size.x, bounds.size.z);
            model.transform.localScale *= scale;
            model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            root.transform.SetPositionAndRotation(location, Quaternion.Euler(0, yaw, 0));
            return root;
        }

        static Bounds StructureBounds(GameObject root)
        {
            Vector3 localMin = Vector3.positiveInfinity, localMax = Vector3.negativeInfinity;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var bounds = filter.sharedMesh.bounds;
                foreach (int x in new[] { -1, 1 })
                foreach (int y in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z));
                    var point = root.transform.InverseTransformPoint(filter.transform.TransformPoint(corner));
                    localMin = Vector3.Min(localMin, point);
                    localMax = Vector3.Max(localMax, point);
                }
            }
            return new Bounds((localMin + localMax) * .5f, localMax - localMin);
        }

        static void AddStructureCollider(GameObject root)
        {
            var bounds = StructureBounds(root);
            AddBox(root, bounds.center, bounds.size);
        }

        static void AddHangarColliders(GameObject root)
        {
            var bounds = StructureBounds(root);
            var size = bounds.size;
            var center = bounds.center;
            float y = 1.8f;
            foreach (int side in new[] { -1, 1 })
            {
                AddBox(root, new Vector3(center.x + side * (size.x / 2 - .35f), y, center.z),
                    new Vector3(.7f, 3.6f, size.z));
                AddBox(root, new Vector3(center.x - side * size.x * .23f, y, center.z + side * (size.z / 2 - .35f)),
                    new Vector3(size.x * .51f, 3.6f, .7f));
            }
        }

        static void AddBox(GameObject root, Vector3 center, Vector3 size)
        {
            var box = root.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        static Material WorldMaterial(string name, string folder, string albedo, Color tint, float smoothness, float metallic)
        {
            var color = string.IsNullOrEmpty(albedo) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(folder + albedo);
            var material = Material(name, tint, color, smoothness, metallic);
            if (string.IsNullOrEmpty(albedo)) return material;
            string stem = Path.GetFileNameWithoutExtension(albedo);
            string normalPath = folder + "normal.jpg";
            string dedicatedNormal = folder + stem + "-normal.jpg";
            if (File.Exists(dedicatedNormal)) normalPath = dedicatedNormal;
            if (!File.Exists(normalPath)) return material;
            ConfigureTexture(normalPath, true, false);
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            material.EnableKeyword("_NORMALMAP");
            string maskPath = folder + "mask.png";
            string dedicatedMask = folder + stem + "-mask.png";
            if (File.Exists(dedicatedMask)) maskPath = dedicatedMask;
            if (!File.Exists(maskPath)) return material;
            ConfigureTexture(maskPath, false, false);
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetTexture("_OcclusionMap", mask);
            material.SetFloat("_Metallic", 1);
            material.SetFloat("_Smoothness", 1);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            return material;
        }

        static void ConfigureTexture(string path, bool normal, bool srgb)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType == type && importer.sRGBTexture == srgb && importer.maxTextureSize == 1024) return;
            importer.textureType = type;
            importer.sRGBTexture = srgb;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        static void AddColorGrading(Camera observer)
        {
            const string path = Root + "Settings/TrainingGroundVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                var color = profile.Add<ColorAdjustments>(false);
                color.contrast.Override(7f);
                color.saturation.Override(-8f);
                AssetDatabase.AddObjectToAsset(color, profile);
                var tone = profile.Add<Tonemapping>(false);
                tone.mode.Override(TonemappingMode.Neutral);
                AssetDatabase.AddObjectToAsset(tone, profile);
                EditorUtility.SetDirty(profile);
            }
            var volume = new GameObject("Цветокоррекция полигона").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            observer.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        static void ConfigureLocation()
        {
            Directory.CreateDirectory(LocationSettings);
            AssetDatabase.Refresh();
            string path = LocationSettings + "TrainingGround.asset";
            var location = AssetDatabase.LoadAssetAtPath<TrainingLocation>(path);
            if (location == null)
            {
                location = ScriptableObject.CreateInstance<TrainingLocation>();
                AssetDatabase.CreateAsset(location, path);
            }
            location.description = "Загородный учебный перрон с операторской станцией, ангаром обслуживания, подъездной дорогой и площадкой осмотра.";
            location.preview = AssetDatabase.LoadAssetAtPath<Texture2D>(PreviewPath);
            EditorUtility.SetDirty(location);
        }
    }
}
