using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AeroTrain.Editor
{
    public static partial class TrainingGroundBuilder
    {
        static void BuildStation()
        {
            const string path = Root + "Prefabs/OperatorStation.prefab";
            var station = new GameObject("Операторская станция").AddComponent<OperatorStation>();
            var table = StationModel("Стол оператора", "metal_office_desk", station.transform, Vector3.zero, 0);
            var collider = table.AddComponent<BoxCollider>();
            collider.size = new Vector3(2, .79f, .94f);
            collider.center = Vector3.up * .394f;
            StationModel("Кресло", "mid_century_lounge_chair", station.transform, new Vector3(-1.24f, 0, -.76f), 143, .8f);

            var right = StationModel("Терминал задания", "classic_laptop", station.transform, new Vector3(.64f, .79f, .08f), 174, .85f);
            var center = StationModel("Бортовое видео", "classic_laptop", station.transform, new Vector3(0, .79f, .08f), 180, .95f);
            var left = StationModel("Терминал телеметрии", "classic_laptop", station.transform, new Vector3(-.64f, .79f, .08f), 188, .85f);

            station.monitor = Screen<RawImage>(center.transform);
            station.battery = Screen<Text>(left.transform);
            station.task = Screen<Text>(right.transform);
            var asset = PrefabUtility.SaveAsPrefabAsset(station.gameObject, path);
            UnityEngine.Object.DestroyImmediate(station.gameObject);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.transform.position = new Vector3(-5.45f, .026f, -6.75f);
        }

        static GameObject StationModel(string label, string key, Transform station, Vector3 position, float yaw, float scale = 1)
        {
            string basePath = Art + "Workstation/" + key + "/";
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(basePath + "model.obj"));
            model.name = label;
            model.transform.SetParent(station, false);
            model.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            model.transform.localScale = Vector3.one * scale;
            var material = Material(key, Color.white, AssetDatabase.LoadAssetAtPath<Texture2D>(basePath + "albedo.jpg"), 1);
            var normal = (TextureImporter)AssetImporter.GetAtPath(basePath + "normal.jpg");
            if (normal.textureType != TextureImporterType.NormalMap)
            {
                normal.textureType = TextureImporterType.NormalMap;
                normal.SaveAndReimport();
            }
            var masks = (TextureImporter)AssetImporter.GetAtPath(basePath + "mask.png");
            if (masks.sRGBTexture)
            {
                masks.sRGBTexture = false;
                masks.SaveAndReimport();
            }
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal.assetPath));
            material.EnableKeyword("_NORMALMAP");
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(masks.assetPath);
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetTexture("_OcclusionMap", mask);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            var display = Material("StationDisplay", new Color(.015f, .035f, .056f), null, .38f);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => m.name.EndsWith("_screen") ? display : material).ToArray();
            return model;
        }

        static T Screen<T>(Transform laptop) where T : Graphic
        {
            var canvas = new GameObject("Экран", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.transform.SetParent(laptop, false);
            canvas.transform.SetLocalPositionAndRotation(new Vector3(0, .329f, -.201f), Quaternion.Euler(0, 180, 0));
            canvas.transform.localScale = Vector3.one * .001f;
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(438, 353);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            var backdrop = new GameObject("Фон", typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(canvas.transform, false);
            backdrop.GetComponent<RectTransform>().sizeDelta = new Vector2(438, 353);
            backdrop.GetComponent<Image>().color = new Color(.024f, .069f, .109f);
            backdrop.GetComponent<Image>().raycastTarget = false;
            var content = new GameObject("Данные", typeof(RectTransform), typeof(T));
            content.transform.SetParent(canvas.transform, false);
            content.GetComponent<RectTransform>().sizeDelta = typeof(T) == typeof(RawImage)
                ? new Vector2(420, 236) : new Vector2(410, 320);
            var graphic = content.GetComponent<T>();
            graphic.raycastTarget = false;
            if (graphic is Text text)
            {
                text.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
                text.fontSize = 43;
                text.color = new Color(.56f, .9f, .98f);
                text.fontStyle = FontStyle.Bold;
                text.alignment = TextAnchor.MiddleCenter;
            }
            return graphic;
        }
    }
}
