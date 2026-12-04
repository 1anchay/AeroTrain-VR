
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AeroTrain.Editor
{
    public static class OpenRegionPolishLibrary
    {
        const string Source = "Assets/_AeroTrain/Art/Phase142";
        const string Destination = "Assets/_AeroTrain/Settings/Resources/OpenRegion/Polish";

        [Serializable] sealed class Palette { public Entry[] materials; }
        [Serializable] sealed class Entry
        {
            public string name, texture, normal, mask;
            public float r, g, b, roughness, metallic;
        }

        public static void Build()
        {
            Directory.CreateDirectory(Destination);
            AssetDatabase.Refresh();
            foreach (string directory in Directory.GetDirectories(Source))
            {
                string name = Path.GetFileName(directory);
                if (!File.Exists(directory + "/Model.obj")) continue;
                var palette = new Dictionary<string, Material>();
                string palettePath = directory + "/palette.json";
                if (File.Exists(palettePath))
                {
                    foreach (var source in JsonUtility.FromJson<Palette>(File.ReadAllText(palettePath)).materials)
                        palette.Add(source.name, BuildMaterial(name + "-" + source.name, directory, source,
                            source.texture != null && source.texture.EndsWith(".png", StringComparison.Ordinal)));
                }
                else
                {
                    string color = File.Exists(directory + "/Base.png") ? "Base.png" : "Base.jpg";
                    var entry = new Entry { r = 1, g = 1, b = 1, texture = color, normal = "Normal.jpg", mask = "Mask.png" };
                    palette.Add("", BuildMaterial(name, directory, entry, color.EndsWith(".png", StringComparison.Ordinal)));
                }

                bool building = name is "ranch-house" or "cottage-house" or "barn" or "farm-stand";
                var root = new GameObject(name);
                try
                {
                    var detail = AddModel("Model.obj", out Bounds size);
                    if (detail.Length == 0) continue;
                    Vector3 origin = new(size.center.x, size.min.y, size.center.z);
                    root.transform.GetChild(0).localPosition = -origin;
                    var low = AddModel("Lower.obj", out _);
                    if (low.Length > 0) root.transform.GetChild(1).localPosition = -origin;
                    var lod = root.AddComponent<LODGroup>();
                    lod.SetLODs(low.Length > 0
                        ? new[] { new LOD(.073f, detail), new LOD(.012f, low) }
                        : new[] { new LOD(building ? .005f : .012f, detail) });
                    lod.RecalculateBounds();
                    if (building)
                    {
                        foreach (var render in detail)
                        {
                            var filter = render.GetComponent<MeshFilter>();
                            if (filter != null) render.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                        }
                    }
                    if (name == "fir_sapling_medium")
                    {
                        var trunk = root.AddComponent<CapsuleCollider>();
                        trunk.height = size.size.y * .56f;
                        trunk.radius = Mathf.Clamp(size.size.x * .07f, .14f, .48f);
                        trunk.center = Vector3.up * (trunk.height * .5f);
                    }
                    if (name is "traffic-cone" or "cardboard_box_01" or "plastic_container" or "wooden-pallet")
                    {
                        var hull = root.AddComponent<BoxCollider>();
                        hull.size = size.size;
                        hull.center = size.center - origin;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, $"{Destination}/{name}.prefab");

                    Renderer[] AddModel(string filename, out Bounds bounds)
                    {
                        string path = directory + "/" + filename;
                        if (building && AssetImporter.GetAtPath(path) is ModelImporter importer && !importer.isReadable)
                        {
                            importer.isReadable = true;
                            importer.SaveAndReimport();
                        }
                        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                        bounds = default;
                        if (source == null) return Array.Empty<Renderer>();
                        var asset = (GameObject)PrefabUtility.InstantiatePrefab(source);
                        asset.transform.SetParent(root.transform, false);
                        var renderers = asset.GetComponentsInChildren<MeshRenderer>();
                        if (renderers.Length == 0) return Array.Empty<Renderer>();
                        bounds = renderers[0].bounds;
                        foreach (var render in renderers)
                        {
                            bounds.Encapsulate(render.bounds);
                            render.sharedMaterials = render.sharedMaterials.Select(m =>
                                palette.TryGetValue(m == null ? "" : m.name, out Material match) ? match : palette.Values.First()).ToArray();
                        }
                        return renderers;
                    }
                }
                finally { Object.DestroyImmediate(root); }
            }

            AssetDatabase.SaveAssets();
        }

        static Material BuildMaterial(string id, string source, Entry entry, bool clear = false)
        {
            var path = $"{Destination}/{id}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
                AssetDatabase.CreateAsset(mat, path);
            }

            var albedo = Import(entry.texture, TextureImporterType.Default, true);
            mat.SetColor("_BaseColor", albedo != null ? Color.white : new Color(entry.r, entry.g, entry.b));
            mat.SetTexture("_BaseMap", albedo);
            mat.SetFloat("_Metallic", entry.metallic);
            mat.SetFloat("_Smoothness", 1 - entry.roughness);
            var normals = Import(entry.normal, TextureImporterType.NormalMap, false);
            if (normals != null)
            {
                mat.SetTexture("_BumpMap", normals);
                mat.EnableKeyword("_NORMALMAP");
            }
            var packed = Import(entry.mask, TextureImporterType.Default, false);
            if (packed != null)
            {
                mat.SetTexture("_MetallicGlossMap", packed);
                mat.SetTexture("_OcclusionMap", packed);
                mat.SetFloat("_Metallic", 1);
                mat.SetFloat("_Smoothness", 1);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            if (clear)
            {
                mat.SetFloat("_AlphaClip", 1);
                mat.SetFloat("_Cutoff", .4f);
                mat.SetFloat("_Cull", 0);
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            EditorUtility.SetDirty(mat);
            return mat;

            Texture2D Import(string filename, TextureImporterType type, bool srgb)
            {
                if (string.IsNullOrEmpty(filename)) return null;
                string path = source + "/" + filename;
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return null;
                importer.textureType = type;
                importer.sRGBTexture = srgb;
                importer.mipmapEnabled = true;
                importer.streamingMipmaps = true;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
        }
    }
}
