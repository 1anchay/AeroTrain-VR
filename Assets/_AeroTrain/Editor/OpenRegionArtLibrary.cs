
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AeroTrain.Editor
{
    public static class OpenRegionArtLibrary
    {
        const string Art = "Assets/_AeroTrain/Art/Phase141";
        const string Output = "Assets/_AeroTrain/Settings/Resources/OpenRegion";

        public static void Build()
        {
            Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            foreach (string directory in Directory.GetDirectories(Art))
            {
                string id = Path.GetFileName(directory);
                if (Texture(id, "Mask.png") == null) continue;
                Configure(id, "Normal.jpg", TextureImporterType.NormalMap, false);
                Configure(id, "Mask.png", TextureImporterType.Default, false);
                bool alpha = Texture(id, "Base.png") != null;
                string baseFile = alpha ? "Base.png" : "Base.jpg";
                Configure(id, baseFile, TextureImporterType.Default, true);
                var material = CreateMaterial(id, "Universal Render Pipeline/Lit");
                material.SetTexture("_BaseMap", Texture(id, baseFile));
                material.SetTexture("_BumpMap", Texture(id, "Normal.jpg"));
                material.SetTexture("_MetallicGlossMap", Texture(id, "Mask.png"));
                material.SetTexture("_OcclusionMap", Texture(id, "Mask.png"));
                material.SetFloat("_Metallic", 1);
                material.SetFloat("_Smoothness", 1);
                material.EnableKeyword("_NORMALMAP");
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.EnableKeyword("_OCCLUSIONMAP");
                if (alpha)
                {
                    material.SetFloat("_AlphaClip", 1);
                    material.SetFloat("_Cutoff", .4f);
                    material.SetFloat("_Cull", 0);
                    material.SetOverrideTag("RenderType", "TransparentCutout");
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.renderQueue = (int)RenderQueue.AlphaTest;
                }
                EditorUtility.SetDirty(material);
                SaveModel(id, material, alpha);
            }

            var ground = CreateMaterial("Ground", "AeroTrain/Open Region Ground");
            const string earlier = "Assets/_AeroTrain/Art/Phase14";
            const string aerial = "Assets/_AeroTrain/Art/PolyHaven/aerial_grass_rock";
            ground.SetTexture("_Grass", AssetDatabase.LoadAssetAtPath<Texture2D>(aerial + "_diff_1k.jpg"));
            ground.SetTexture("_GrassNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(aerial + "_nor_gl_1k.jpg"));
            ground.SetTexture("_Earth", Texture("forrest_ground_03", "Base.jpg") ??
                AssetDatabase.LoadAssetAtPath<Texture2D>(earlier + "/forest_ground_04/Base.jpg"));
            ground.SetTexture("_EarthNormal", Texture("forrest_ground_03", "Normal.jpg") ??
                AssetDatabase.LoadAssetAtPath<Texture2D>(earlier + "/forest_ground_04/Normal.jpg"));
            ground.SetTexture("_EarthMask", Texture("forrest_ground_03", "Mask.png") ??
                AssetDatabase.LoadAssetAtPath<Texture2D>(earlier + "/forest_ground_04/Mask.png"));
            ground.SetTexture("_Bank", Texture("gravelly_sand", "Base.jpg") ?? Texture("forrest_ground_03", "Base.jpg"));
            ground.SetTexture("_BankNormal", Texture("gravelly_sand", "Normal.jpg") ?? Texture("forrest_ground_03", "Normal.jpg"));
            EditorUtility.SetDirty(ground);
            CreateMaterial("River", "AeroTrain/Open Region Water");
            SaveGrouped("tree_small_02", "Tree", new[] { "base", "branch", "leaves" }, true);
            foreach (string part in new[] { "pipe03", "pipe04", "pipe06" })
                SaveGrouped("modular_industrial_pipes_01", part, new[] { "group01", "group02" }, false);
            OpenRegionBirdLibrary.Build();
            AssetDatabase.SaveAssets();
        }

        static Texture2D Texture(string id, string file) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{id}/{file}");

        static Material CreateMaterial(string id, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException(shaderName);
            var path = $"{Output}/{id}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(shader) { name = id, enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Configure(string id, string file, TextureImporterType type, bool srgb)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath($"{Art}/{id}/{file}");
            importer.textureType = type;
            importer.sRGBTexture = srgb;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }

        static void SaveGrouped(string id, string part, string[] groups, bool tree)
        {
            var root = new GameObject(tree ? id : part);
            try
            {
                Transform high = AddDetail("High", out Renderer[] fine);
                if (fine.Length == 0) return;
                Transform low = AddDetail("Low", out Renderer[] far);
                Bounds bounds = fine[0].bounds;
                foreach (Renderer renderer in fine) bounds.Encapsulate(renderer.bounds);
                var pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                high.localPosition = low.localPosition = -pivot;
                var lod = root.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(tree ? .07f : .083f, fine), new LOD(tree ? .009f : .018f, far) });
                lod.RecalculateBounds();
                if (tree)
                {
                    var collider = root.AddComponent<CapsuleCollider>();
                    collider.height = bounds.size.y * .38f;
                    collider.radius = .19f;
                    collider.center = Vector3.up * (collider.height * .5f);
                }
                PrefabUtility.SaveAsPrefabAsset(root, $"{Output}/{root.name}.prefab");

                Transform AddDetail(string detail, out Renderer[] renderers)
                {
                    var pivotObject = new GameObject("LOD " + detail).transform;
                    pivotObject.SetParent(root.transform, false);
                    foreach (string group in groups)
                    {
                        string key = $"{id}_{group}";
                        var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}/{key}/{part}{detail}.obj");
                        if (model == null) continue;
                        var piece = (GameObject)PrefabUtility.InstantiatePrefab(model);
                        piece.transform.SetParent(pivotObject, false);
                        var material = AssetDatabase.LoadAssetAtPath<Material>($"{Output}/{key}.mat");
                        foreach (var renderer in piece.GetComponentsInChildren<Renderer>())
                            renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
                    }
                    renderers = pivotObject.GetComponentsInChildren<Renderer>();
                    return pivotObject;
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void SaveModel(string id, Material material, bool foliage)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}/{id}/Model.obj");
            if (source == null) return;
            var lower = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}/{id}/Lower.obj");
            var root = new GameObject(id);
            try
            {
                var fine = AddLod(source, "LOD 0", out Vector3 pivot, out Bounds bounds);
                var group = root.AddComponent<LODGroup>();
                var far = lower != null ? AddLod(lower, "LOD 1", out _, out _, pivot) : Array.Empty<Renderer>();
                group.SetLODs(far.Length > 0
                    ? new[] { new LOD(foliage ? .045f : .07f, fine), new LOD(foliage ? .012f : .009f, far) }
                    : new[] { new LOD(.012f, fine) });
                group.RecalculateBounds();
                if (id == "ceiling_fan")
                {
                    var rotor = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}/ceiling_fan/Rotor.obj");
                    if (rotor != null)
                    {
                        var part = (GameObject)PrefabUtility.InstantiatePrefab(rotor);
                        part.name = "Rotor";
                        part.transform.SetParent(root.transform, false);
                        part.transform.localPosition = -pivot;
                        var blades = part.GetComponentsInChildren<MeshRenderer>();
                        foreach (var renderer in blades) renderer.sharedMaterial = material;
                        var lods = group.GetLODs();
                        for (int i = 0; i < lods.Length; i++) lods[i].renderers = lods[i].renderers.Concat(blades).ToArray();
                        group.SetLODs(lods);
                        group.RecalculateBounds();
                    }
                }
                if (id is "plastic_crate_02" or "wooden_crate_01" or "metal_tool_chest" or "industrial_storage_cart" or "concrete_road_barrier")
                {
                    var collider = root.AddComponent<BoxCollider>();
                    collider.size = bounds.size;
                    collider.center = bounds.center - pivot;
                }
                PrefabUtility.SaveAsPrefabAsset(root, $"{Output}/{id}.prefab");

                Renderer[] AddLod(GameObject model, string name, out Vector3 origin, out Bounds size, Vector3? sharedPivot = null)
                {
                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
                    visual.name = name;
                    visual.transform.SetParent(root.transform, false);
                    var renderers = visual.GetComponentsInChildren<MeshRenderer>();
                    size = renderers[0].bounds;
                    foreach (var renderer in renderers)
                    {
                        size.Encapsulate(renderer.bounds);
                        renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
                    }
                    origin = sharedPivot ?? new Vector3(size.center.x, size.min.y, size.center.z);
                    visual.transform.localPosition -= origin;
                    return renderers;
                }
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
