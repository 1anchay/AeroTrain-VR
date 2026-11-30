using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AeroTrain.Editor
{
    public static partial class TrainingGroundBuilder
    {
        const string IndustrialScene = Root + "Scenes/IndustrialLogistics.unity";
        const string IndustrialSite = LocationSettings + "IndustrialLogistics";

        [MenuItem("AeroTrain/Собрать логистический комплекс и профили среды")]
        public static void BuildIndustrial()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildEnvironmentProfiles();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            meshLibrary = null;
            landscapeAssetName = "IndustrialMeshes";
            try
            {
                var grass = GroundMaterial("Meadow", "aerial_grass_rock", 12, new Color(.74f, .83f, .65f));
                var asphalt = GroundMaterial("Asphalt", "asphalt_track", 5, new Color(.94f, .93f, .9f));
                var concrete = WorldMaterial("ApronConcrete", WorldArt + "concrete/", "body.jpg", Color.white, .3f, 0);
                concrete.mainTextureScale = Vector2.one / 3.7f;
                Surface("Основание комплекса", -60, -38, 60, 64, 1, 0, grass, collider: true);
                Surface("Подъезд и двор погрузки", -29, -12, 31, 31, 1, .022f, asphalt);
                Surface("Погрузочный перрон", -23, 16, 26, 28, 1, .036f, concrete);
                Surface("Площадка оператора", -8.5f, -8.6f, -4.1f, -5.2f, 1, .037f, concrete);
                var markings = Material("PavementPaint", new Color(.81f, .75f, .49f), null, .23f);
                for (int i = 0; i < 7; i++)
                    Surface("Линия места погрузки " + i, -21 + 6 * i, 17, -20.93f + 6 * i, 23, 1, .046f, markings);
                var pad = Material("LandingPaint", new Color(.82f, .88f, .88f), null, .24f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = -3.45f + side, z = -3.35f + side;
                    Surface("Кромка стартовой площадки", x - .04f, -4.35f, x + .04f, -2.35f, 1, .046f, pad);
                    Surface("Кромка стартовой площадки", -4.45f, z - .04f, -2.45f, z + .04f, 1, .046f, pad);
                }
                Structure("Склад приёмки", "warehouse", 6, 31, 180, 29);
                Structure("Склад выдачи", "warehouse", -27, 34, 165, 22);
                Structure("Учебный контейнер", "shipping-container-proz", -8.0f, 6.8f, 90, 6.06f);
                Structure("Складской контейнер", "shipping-container-proz", -18, 17, 12, 6.06f);
                Structure("Погрузчик у перрона", "forklift", 0.8f, 6.3f, -35, 3.5f);
                Structure("Грузовой автомобиль", "semi-truck", 11, 11.8f, -72, 13);
                for (int i = 0; i < 4; i++)
                    Structure("Ограждение комплекса " + i, "guard-rail", 13 + 4 * i, -3, 0, 4);
                WorldModel("Знак STOP у въезда", "stop-sign", new Vector3(9, .03f, -.4f), 205, .8f);
                WorldModel("Опора освещения двора", "street-light", new Vector3(14, .03f, 5), 95, 1.65f);
                WorldModel("Опора освещения склада", "street-light", new Vector3(-13, .03f, 12), -95, 1.65f);
                PlantIndustrialEdge();
                var station = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/OperatorStation.prefab"));
                station.transform.position = new Vector3(-5.45f, .037f, -6.75f);
                var drone = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Quadcopter.prefab"));
                drone.transform.position = new Vector3(-3.45f, .046f, -3.35f);
                SetLighting();
                var observer = CameraAt("Обзор оператора", Start, new Vector3(.7f, 1.4f, 12), true);
                AddColorGrading(observer);
                var inspect = CameraAt("Осмотр квадрокоптера", new Vector3(-3.8f, .96f, -4.9f), drone.transform.position + Vector3.up * .16f, false);
                inspect.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                inspect.depth = 1;
                inspect.enabled = false;
                var feed = CameraAt("Бортовая камера", Vector3.zero, Vector3.forward, false);
                feed.transform.SetParent(drone.transform.Find("CameraMount"), false);
                feed.transform.localRotation = Quaternion.Euler(-9, 19, 0);
                feed.fieldOfView = 65;
                feed.depth = -2;
                feed.enabled = false;
                var ui = SetupInterface(AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(Root + "Settings/Introduction.asset"), observer);
                ui.inspection = inspect;
                ui.onboard = feed;
                EditorSceneManager.SaveScene(scene, IndustrialScene);
                StaticOcclusionCulling.smallestOccluder = 4;
                StaticOcclusionCulling.smallestHole = .35f;
                StaticOcclusionCulling.Compute();
                EditorSceneManager.SaveScene(scene, IndustrialScene);
            }
            finally { meshLibrary = null; landscapeAssetName = "LandscapeMeshes"; }
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => s.path != IndustrialScene)
                .Append(new EditorBuildSettingsScene(IndustrialScene, true)).ToArray();

            Directory.CreateDirectory(LocationSettings);
            AssetDatabase.Refresh();
            var location = AssetDatabase.LoadAssetAtPath<TrainingLocation>(IndustrialSite + ".asset");
            if (location == null)
            {
                location = ScriptableObject.CreateInstance<TrainingLocation>();
                AssetDatabase.CreateAsset(location, IndustrialSite + ".asset");
            }
            location.locationId = "industrial-logistics";
            location.sceneName = "IndustrialLogistics";
            location.title = "Промышленно-логистический комплекс";
            location.description = "Складской двор с погрузочным перроном, контейнерами, грузовым транспортом и операторской станцией.";
            location.preview = AssetDatabase.LoadAssetAtPath<Texture2D>(IndustrialSite + ".jpg");
            EditorUtility.SetDirty(location);
            AssetDatabase.SaveAssets();
        }

        static void Structure(string title, string slug, float x, float z, float yaw, float width) =>
            AddStructureCollider(WorldModel(title, slug, new Vector3(x, .037f, z), yaw, width));

        static void PlantIndustrialEdge()
        {
            var bark = AssetDatabase.LoadAssetAtPath<Material>(Root + "Materials/OakBark.mat");
            var leaf = AssetDatabase.LoadAssetAtPath<Material>(Root + "Materials/OakLeaves.mat");
            var random = new System.Random(714);
            for (int i = 0; i < 17; i++)
            {
                float x = i < 6 ? -32 + (float)random.NextDouble() * 3 : 33 + (float)random.NextDouble() * 5;
                float z = i < 6 ? 4 * i : -9 + (i - 6) * 4.1f;
                var oak = Place("Дуб у складской площадки", "oak_tree/oak_tree.dae", new Vector3(x, 0, z),
                    random.Next(0, 360), 4.8f + (float)random.NextDouble() * 3, bark, leaf, "branch", staticPlacement: false);
                var lod = oak.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(.022f, oak.GetComponentsInChildren<Renderer>()) });
                lod.RecalculateBounds();
            }
        }

        static void BuildEnvironmentProfiles()
        {
            const string folder = Root + "Settings/Resources/Environments/";
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            Profile(0, EnvironmentProfile.Clear, "Ясный день", "13:00", 1.22f, 5700, 40, -43, .18f,
                .01f, 145, .92f, null, new Color(.63f, .70f, .74f), new Color(.66f, .73f, .84f), Color.white, 1, .19f, .09f, .5f);
            Profile(1, "overcast", "Пасмурная погода", "14:00", .43f, 6800, 47, -45, .98f,
                .013f, 110, .95f, "overcast_soil_puresky", new Color(.65f, .69f, .72f), new Color(.63f, .68f, .75f),
                new Color(.92f, .96f, 1), .74f, .27f, .06f, .95f);
            Profile(2, "morning-fog", "Утренний туман", "07:15", .48f, 5300, 22, 110, .85f,
                .041f, 31, 1.04f, "overcast_soil_puresky", new Color(.72f, .76f, .77f), new Color(.63f, .73f, .78f),
                new Color(.87f, .93f, .96f), .64f, .10f, .07f, .26f);
            Profile(3, "evening-dusk", "Вечерние сумерки", "19:45", .72f, 3300, 8, -92, .46f,
                .016f, 92, .87f, "industrial_sunset_puresky", new Color(.49f, .51f, .65f), new Color(.52f, .60f, .76f),
                new Color(.87f, .89f, .98f), .88f, .14f, .04f, .55f);

            static void Profile(int order, string id, string name, string time, float sun, float kelvin, float elevation,
                float bearing, float cloud, float fog, float distance, float exposure, string sky, Color atmosphere,
                Color ambient, Color pavement, float gloss, float wind, float birds, float sway)
            {
                string path = folder + id + ".asset";
                var p = AssetDatabase.LoadAssetAtPath<EnvironmentProfile>(path);
                if (p == null)
                {
                    p = ScriptableObject.CreateInstance<EnvironmentProfile>();
                    AssetDatabase.CreateAsset(p, path);
                }
                p.id = id;
                p.title = name;
                p.timeOfDay = time;
                p.order = order;
                p.sunlight = sun;
                p.kelvin = kelvin;
                p.sunElevation = elevation;
                p.sunBearing = bearing;
                p.cloudCover = cloud;
                p.fogDensity = fog;
                p.visualRange = distance;
                p.skyExposure = exposure;
                p.sky = sky == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Skies/" + sky + ".hdr");
                p.skyRotation = id == "evening-dusk" ? 120 : 82;
                p.fogColor = atmosphere;
                p.ambientSky = ambient;
                p.ambientEquator = Color.Lerp(ambient, new Color(.4f, .45f, .49f), .74f);
                p.ambientGround = new Color(.27f, .30f, .25f);
                p.pavementTint = pavement;
                p.pavementGloss = gloss;
                p.wind = wind;
                p.birds = birds;
                p.swayDegrees = sway;
                EditorUtility.SetDirty(p);
            }
        }
    }
}
