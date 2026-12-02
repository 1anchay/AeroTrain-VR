using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AeroTrain.Editor
{
    public static class Phase14ArtLibrary
    {
        const string Art = "Assets/_AeroTrain/Art/Phase14";
        const string Output = "Assets/_AeroTrain/Settings/Resources/Visual14";

        public static void Build()
        {
            Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var id in new[] { "namaqualand_boulder_05", "utility_box_02", "dandelion_01", "old_tyre",
                    "forest_ground_04", "concrete_floor_02", "asphalt_track" })
                {
                    Configure(id, "Normal.jpg", TextureImporterType.NormalMap, false);
                    Configure(id, "Mask.png", TextureImporterType.Default, false);
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            foreach (var id in new[] { "namaqualand_boulder_05", "utility_box_02", "dandelion_01", "old_tyre",
                "concrete_floor_02", "asphalt_track", "forest_ground_04" })
            {
                bool foliage = id == "dandelion_01";
                var material = NewMaterial(id, "Universal Render Pipeline/Lit");
                material.SetTexture("_BaseMap", Texture(id, foliage ? "Base.png" : "Base.jpg"));
                material.SetTexture("_BumpMap", Texture(id, "Normal.jpg"));
                material.SetTexture("_MetallicGlossMap", Texture(id, "Mask.png"));
                material.SetTexture("_OcclusionMap", Texture(id, "Mask.png"));
                material.SetFloat("_Metallic", 1);
                material.SetFloat("_Smoothness", 1);
                material.EnableKeyword("_NORMALMAP");
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.EnableKeyword("_OCCLUSIONMAP");
                if (foliage)
                {
                    material.SetFloat("_AlphaClip", 1);
                    material.SetFloat("_Cutoff", .37f);
                    material.SetFloat("_Cull", 0);
                    material.SetOverrideTag("RenderType", "TransparentCutout");
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.renderQueue = (int)RenderQueue.AlphaTest;
                }
                EditorUtility.SetDirty(material);
                BakePrefab(id, material);
            }

            var ground = NewMaterial("Relief", "AeroTrain/Relief Surface");
            ground.SetTexture("_Grass", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_AeroTrain/Art/PolyHaven/aerial_grass_rock_diff_1k.jpg"));
            ground.SetTexture("_GrassNormal", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_AeroTrain/Art/PolyHaven/aerial_grass_rock_nor_gl_1k.jpg"));
            ground.SetTexture("_Earth", Texture("forest_ground_04", "Base.jpg"));
            ground.SetTexture("_EarthNormal", Texture("forest_ground_04", "Normal.jpg"));
            ground.SetTexture("_EarthMask", Texture("forest_ground_04", "Mask.png"));
            EditorUtility.SetDirty(ground);
            NewMaterial("River", "AeroTrain/River Water");
            NewMaterial("Wear", "AeroTrain/Surface Wear");
            AssetDatabase.SaveAssets();
        }

        static Texture2D Texture(string id, string file)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{id}/{file}");
            if (texture == null) throw new InvalidOperationException($"Missing source {id}/{file}");
            return texture;
        }

        static Material NewMaterial(string id, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException(shaderName);
            var path = $"{Output}/{id}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) { material.shader = shader; return material; }
            material = new Material(shader) { name = id, enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Configure(string id, string file, TextureImporterType type, bool srgb)
        {
            if (AssetImporter.GetAtPath($"{Art}/{id}/{file}") is not TextureImporter importer)
                throw new InvalidOperationException(id + "/" + file);
            importer.textureType = type;
            importer.sRGBTexture = srgb;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }

        static void BakePrefab(string id, Material material)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}/{id}/Model.obj");
            if (source == null) return;
            var root = new GameObject(id);
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(source);
                visual.transform.SetParent(root.transform, false);
                var renderers = visual.GetComponentsInChildren<MeshRenderer>();
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
                }
                visual.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                var lod = root.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(id == "dandelion_01" ? .019f : .008f, renderers) });
                lod.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(root, $"{Output}/{id}.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
