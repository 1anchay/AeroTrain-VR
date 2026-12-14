using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AeroTrain.Editor
{
    public static class Phase13WorldKit
    {
        public static void Create()
        {
            const string folder = "Assets/_AeroTrain/Settings/Resources/WorldKit";
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            const string terrain = folder + "/TerrainSurface.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(terrain) == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                if (shader == null) throw new InvalidOperationException("URP terrain shader missing.");
                AssetDatabase.CreateAsset(new Material(shader), terrain);
            }
            Capture("TrainingGround", ("hangar", "Ангар обслуживания"), ("house", "Техническое здание"),
                ("tree", "Дуб 3"), ("rail", "Стальное ограждение 1"), ("lamp", "Опора освещения перрона"),
                ("suv", "Служебный автомобиль"));
            Capture("IndustrialLogistics", ("warehouse", "Склад приёмки"), ("container", "Учебный контейнер"),
                ("forklift", "Погрузчик у перрона"));

            void Capture(string scene, params (string id, string sceneName)[] models)
            {
                EditorSceneManager.OpenScene("Assets/_AeroTrain/Scenes/" + scene + ".unity", OpenSceneMode.Single);
                foreach (var model in models)
                {
                    var source = GameObject.Find(model.sceneName);
                    if (source == null) throw new InvalidOperationException(model.sceneName);
                    var copy = UnityEngine.Object.Instantiate(source, Vector3.zero, Quaternion.identity);
                    copy.name = model.id;
                    if (PrefabUtility.IsOutermostPrefabInstanceRoot(copy))
                        PrefabUtility.UnpackPrefabInstance(copy, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    PrefabUtility.SaveAsPrefabAsset(copy, folder + "/" + model.id + ".prefab");
                    if (model.id == "hangar") SaveOpenHangar(copy, folder);
                    UnityEngine.Object.DestroyImmediate(copy);
                }
            }
        }
        static void SaveOpenHangar(GameObject copy, string folder)
        {
            var filter = copy.GetComponentInChildren<MeshFilter>();
            var palette = filter.GetComponent<MeshRenderer>().sharedMaterials;
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            int removed = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                if (!palette[i].name.Contains("_door_", StringComparison.Ordinal)) continue;
                mesh.SetIndices(Array.Empty<int>(), MeshTopology.Triangles, i, false);
                removed++;
            }
            if (removed == 0) throw new InvalidOperationException("No authored hangar door submeshes.");
            mesh.name = "Hangar with clear entrances";
            const string asset = "/open-hangar-shell.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(folder + asset);
            if (saved == null)
            {
                AssetDatabase.CreateAsset(mesh, folder + asset);
                saved = mesh;
            }
            else
            {
                EditorUtility.CopySerialized(mesh, saved);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            foreach (var collider in copy.GetComponentsInChildren<Collider>())
                UnityEngine.Object.DestroyImmediate(collider);
            filter.sharedMesh = saved;
            filter.gameObject.AddComponent<MeshCollider>().sharedMesh = saved;
            copy.name = "open-hangar";
            PrefabUtility.SaveAsPrefabAsset(copy, folder + "/open-hangar.prefab");
            AssetDatabase.SaveAssets();
        }
    }
}
