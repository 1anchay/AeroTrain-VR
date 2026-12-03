
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AeroTrain.Editor
{
    internal static class OpenRegionBirdLibrary
    {
        const string Source = "Assets/_AeroTrain/Art/Phase141/animated_pigeon";
        const string Destination = "Assets/_AeroTrain/Settings/Resources/OpenRegion";

        public static void Build()
        {
            foreach (string pose in new[] { "Flight", "Idle" })
            {
                string path = $"{Source}/{pose}.fbx";
                if (!File.Exists(path)) continue;
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.animationType = ModelImporterAnimationType.Legacy;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                var animations = importer.defaultClipAnimations;
                foreach (var clip in animations) clip.wrapMode = WrapMode.Loop;
                importer.clipAnimations = animations;
                importer.SaveAndReimport();

                var rig = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var motion = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .FirstOrDefault(clip => !clip.name.StartsWith("__", StringComparison.Ordinal));
                if (rig == null || motion == null) throw new InvalidOperationException("No baked animation in " + path);
                var root = (GameObject)PrefabUtility.InstantiatePrefab(rig);
                try
                {
                    var renderer = root.GetComponentInChildren<SkinnedMeshRenderer>();
                    renderer.sharedMaterial = Feathers();
                    if (!root.TryGetComponent(out Animation animation)) animation = root.AddComponent<Animation>();
                    animation.AddClip(motion, motion.name);
                    animation.clip = motion;
                    animation.playAutomatically = true;
                    animation.wrapMode = WrapMode.Loop;
                    animation.cullingType = AnimationCullingType.BasedOnRenderers;
                    PrefabUtility.SaveAsPrefabAsset(root, $"{Destination}/Pigeon{pose}.prefab");
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        static Material Feathers()
        {
            string path = $"{Destination}/PigeonFeathers.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Source}/Feathers.jpg"));
            material.SetFloat("_Smoothness", .29f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
