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
                    UnityEngine.Object.DestroyImmediate(copy);
                }
            }
        }
    }
}
