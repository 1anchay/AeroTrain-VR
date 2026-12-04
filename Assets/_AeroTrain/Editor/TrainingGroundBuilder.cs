using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AeroTrain.Editor
{
    public static partial class TrainingGroundBuilder
    {
        const string Root = "Assets/_AeroTrain/";
        const string Art = Root + "Art/";
        static readonly Vector3 Start = new(-5.1f, 1.8f, -8.6f);

        [MenuItem("AeroTrain/Собрать сцены AeroTrain")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scenario = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(Root + "Settings/Introduction.asset");
            if (scenario == null)
            {
                scenario = ScriptableObject.CreateInstance<ScenarioDefinition>();
                AssetDatabase.CreateAsset(scenario, Root + "Settings/Introduction.asset");
            }

            var menu = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var menuCamera = CameraAt("Камера меню", Vector3.zero, Vector3.forward, true);
            menuCamera.clearFlags = CameraClearFlags.SolidColor;
            menuCamera.backgroundColor = new Color(.032f, .055f, .08f);
            SetupInterface(scenario, menuCamera);
            string menuPath = Root + "Scenes/MainMenu.unity";
            EditorSceneManager.SaveScene(menu, menuPath);

            var ground = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            meshLibrary = null;
            BuildLandscape();
            BuildStructures();
            BuildWorldDetails();
            BuildStation();
            var drone = PlaceDrone();
            SetLighting();
            var observer = CameraAt("Обзор оператора", Start, new Vector3(2.8f, 1.0f, 9), true);
            var inspect = CameraAt("Осмотр квадрокоптера", new Vector3(-3.8f, .96f, -4.9f),
                drone.position + Vector3.up * .16f, false);
            AddColorGrading(observer);
            inspect.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            inspect.depth = 1;
            inspect.enabled = false;
            var feed = CameraAt("Бортовая камера", Vector3.zero, Vector3.forward, false);
            feed.transform.SetParent(drone.Find("CameraMount"), false);
            feed.transform.localRotation = Quaternion.Euler(-9, 19, 0);
            feed.fieldOfView = 65;
            feed.depth = -2;
            feed.enabled = false;
            var ui = SetupInterface(scenario, observer);
            ui.onboard = feed;
            ui.inspection = inspect;
            string groundPath = Root + "Scenes/TrainingGround.unity";
            EditorSceneManager.SaveScene(ground, groundPath);
            StaticOcclusionCulling.smallestOccluder = 4;
            StaticOcclusionCulling.smallestHole = .35f;
            StaticOcclusionCulling.Compute();
            EditorSceneManager.SaveScene(ground, groundPath);

            var phaseScenes = new[] { menuPath, groundPath }.Select(p => new EditorBuildSettingsScene(p, true));
            EditorBuildSettings.scenes = phaseScenes.Concat(EditorBuildSettings.scenes.Where(s =>
                s.path != menuPath && s.path != groundPath).Select(s => new EditorBuildSettingsScene(s.path, s.path == IndustrialScene))).ToArray();
            ConfigureLocation();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(menuPath);
        }

        static TrainingInterface SetupInterface(ScenarioDefinition scenario, Camera camera)
        {
            var ui = new GameObject("AeroTrain Interface").AddComponent<TrainingInterface>();
            ui.scenario = scenario;
            ui.observer = camera;
            ui.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
            return ui;
        }

        static Camera CameraAt(string name, Vector3 position, Vector3 target, bool main)
        {
            var rig = new GameObject(name);
            rig.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(rig.transform, false);
            camera.nearClipPlane = .035f;
            camera.farClipPlane = 145;
            camera.fieldOfView = 53;
            camera.GetUniversalAdditionalCameraData().allowXRRendering = main;
            if (main)
            {
                camera.tag = "MainCamera";
                camera.gameObject.AddComponent<AudioListener>();
            }
            return camera;
        }

        static float Elevation(float x, float z)
        {
            float margin = Mathf.Max(Mathf.Abs(x) - 15, Mathf.Abs(z - 3) - 19);
            float apron = Mathf.SmoothStep(0, 1, margin / 15);
            float road = Mathf.SmoothStep(0, 1, (Mathf.Abs(z - 7.5f) - 4) / 8);
            float hills = (Mathf.PerlinNoise(x * .043f + 56, z * .038f + 56) - .35f) * 8.4f;
            float serviceLot = Mathf.SmoothStep(0, 1,
                Mathf.Max(Mathf.Abs(x + 10.4f) - 11, Mathf.Abs(z - 27) - 11) / 7);
            return apron * road * serviceLot * hills;
        }

        static void BuildLandscape()
        {
            var grass = GroundMaterial("Meadow", "aerial_grass_rock", 12, new Color(.74f, .83f, .65f));
            var asphalt = GroundMaterial("Asphalt", "asphalt_track", 5, new Color(.94f, .93f, .9f));
            Surface("Луг", -75, -70, 75, 80, 100, 0, grass, true, true);
            var shoulder = GroundMaterial("RoadShoulder", "asphalt_track", 5, new Color(.67f, .64f, .57f));
            Surface("Дорожная обочина", -50, 4.68f, 51, 10.38f, 24, .011f, shoulder, true);
            Surface("Подъездная дорога", -50, 5, 51, 10, 24, .022f, asphalt);
            Surface("Учебный перрон", -10.5f, -8.5f, 13.5f, 5.02f, 1, .025f, asphalt);
            var paint = Material("PavementPaint", new Color(.81f, .75f, .49f), null, .23f);
            Surface("Кромка перрона у станции", -10.4f, -7, -8.17f, -6.92f, 1, .041f, paint);
            Surface("Кромка перрона", -4f, -7, 13.4f, -6.92f, 1, .041f, paint);
            for (int i = -6; i < 7; i++)
                Surface("Разметка дороги " + i, i * 6, 7.46f, i * 6 + 2.5f, 7.54f, 1, .037f, paint);

            Surface("Осевая ограждения", -47, 9.75f, 48, 9.79f, 1, .039f, paint);
            Surface("Краевая полоса", -47, 5.15f, 48, 5.19f, 1, .039f, paint);
            var pad = Material("LandingPaint", new Color(.82f, .88f, .88f), null, .24f);
            float x = -3.45f, z = -3.35f;
            Surface("Периметр площадки A", x - 1, z - 1, x - .93f, z + 1, 1, .043f, pad);
            Surface("Периметр площадки B", x + .93f, z - 1, x + 1, z + 1, 1, .043f, pad);
            Surface("Периметр площадки C", x - .93f, z - 1, x + .93f, z - .93f, 1, .043f, pad);
            Surface("Периметр площадки D", x - .93f, z + .93f, x + .93f, z + 1, 1, .043f, pad);
            Surface("Маркер H левая", x - .38f, z - .52f, x - .28f, z + .52f, 1, .043f, pad);
            Surface("Маркер H правая", x + .28f, z - .52f, x + .38f, z + .52f, 1, .043f, pad);
            Surface("Маркер H центр", x - .28f, z - .05f, x + .28f, z + .05f, 1, .043f, pad);
        }

        static void Surface(string name, float x0, float z0, float x1, float z1, int cells, float offset,
            Material material, bool relief = false, bool collider = false)
        {
            int row = cells + 1;
            var mesh = new Mesh { name = name };
            var vertices = new Vector3[row * row];
            var uv = new Vector2[vertices.Length];
            var tris = new int[cells * cells * 6];
            for (int z = 0; z < row; z++)
            for (int x = 0; x < row; x++)
            {
                float px = Mathf.Lerp(x0, x1, (float)x / cells);
                float pz = Mathf.Lerp(z0, z1, (float)z / cells);
                int i = z * row + x;
                vertices[i] = new Vector3(px, offset + (relief ? Elevation(px, pz) : 0), pz);
                uv[i] = new Vector2(px, pz);
                if (x == cells || z == cells) continue;
                int t = (z * cells + x) * 6;
                tris[t] = i; tris[t + 1] = i + row; tris[t + 2] = i + 1;
                tris[t + 3] = i + 1; tris[t + 4] = i + row; tris[t + 5] = i + row + 1;
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            var surface = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { isStatic = true };
            // Scene-local mesh assets are kept in a single persistent mesh asset.
            AssetDatabase.AddObjectToAsset(mesh, surfaceLibrary);
            surface.GetComponent<MeshFilter>().sharedMesh = mesh;
            surface.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (collider) surface.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static string landscapeAssetName = "LandscapeMeshes";
        static Mesh meshLibrary;
        static Mesh surfaceLibrary
        {
            get
            {
                if (meshLibrary != null) return meshLibrary;
                string path = Root + "Settings/" + landscapeAssetName + ".asset";
                meshLibrary = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (meshLibrary == null)
                {
                    meshLibrary = new Mesh { name = "Landscape meshes" };
                    AssetDatabase.CreateAsset(meshLibrary, path);
                }
                foreach (var old in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
                    UnityEngine.Object.DestroyImmediate(old, true);
                return meshLibrary;
            }
        }

        static void BuildStructures()
        {
            var house = Material("ServiceHouse", Color.white, GazeboTexture("house_1/House_1_Diffuse.png"), .24f);
            var vehicle = Material("SuvBody", Color.white, GazeboTexture("suv/suv.png"), .43f);
            var tires = Material("SuvWheels", Color.white, GazeboTexture("suv/wheels_01.png"), .18f);
            var barrel = Material("TrainingBarrel", Color.white, GazeboTexture("construction_barrel/Construction_Barrel_Diffuse.png"), .25f);
            var bark = Material("OakBark", new Color(.83f, .80f, .75f), GazeboTexture("oak_tree/bark_diffuse.png"), .17f);
            var leaf = Material("OakLeaves", new Color(.62f, .82f, .52f), GazeboTexture("oak_tree/branch_diffuse.png"), .16f);
            leaf.SetFloat("_AlphaClip", 1);
            leaf.SetFloat("_Cutoff", .42f);
            leaf.SetFloat("_Cull", 0);
            leaf.EnableKeyword("_ALPHATEST_ON");
            leaf.SetOverrideTag("RenderType", "TransparentCutout");
            leaf.renderQueue = (int)RenderQueue.AlphaTest;

            Place("Техническое здание", "house_1/house_1.dae", new Vector3(8, 0, 17), 180, 11, house, collision: true);
            Place("Служебный автомобиль", "suv/suv.obj", new Vector3(1.2f, .029f, 4.2f), -60, 4.55f,
                vehicle, tires, "wheel", true, -90);
            Place("Автомобиль обслуживания ангара", "suv/suv.obj", new Vector3(-16.7f, .028f, 13.9f), 180, 4.55f,
                vehicle, tires, "wheel", true, -90);
            Place("Ограждение 1", "construction_barrel/construction_barrel.dae", new Vector3(2.9f, .03f, 2.1f), -10, .52f, barrel, staticPlacement: false);
            Place("Ограждение 2", "construction_barrel/construction_barrel.dae", new Vector3(3.8f, .03f, 2.4f), 24, .52f, barrel, staticPlacement: false);

            var random = new System.Random(1304);
            for (int i = 0; i < 25; i++)
            {
                float x = i < 7 ? -17 - i * .7f : -35 + (i - 7) * 4.1f;
                float z = i < 7 ? -2 + i * 4.5f : 22 + (float)random.NextDouble() * 11;
                if (x > -21 && x < 0 && z is > 16 and < 38) z += 18;
                float width = 4.9f + (float)random.NextDouble() * 3.5f;
                var position = new Vector3(x, Elevation(x, z), z);
                var tree = Place("Дуб " + (i + 1), "oak_tree/oak_tree.dae", position,
                    random.Next(0, 360), width, bark, leaf, "branch");
                var treeRenderers = tree.GetComponentsInChildren<Renderer>();
                foreach (var renderer in treeRenderers)
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.OccludeeStatic);
                tree.AddComponent<LODGroup>().SetLODs(new[] { new LOD(.022f, treeRenderers) });
            }
        }

        static Transform PlaceDrone()
        {
            string objPath = Art + "Innerscene/Quadcopter.obj";
            string prefabPath = Root + "Prefabs/Quadcopter.prefab";
            var root = new GameObject("Гражданский квадрокоптер");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(objPath));
            visual.transform.SetParent(root.transform, false);
            var palette = JsonUtility.FromJson<Palette>(File.ReadAllText(Art + "Innerscene/Quadcopter.pbr.json"));
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var info = Array.Find(palette.materials, entry => entry.name == materials[i].name);
                    if (info == null) throw new InvalidOperationException("Unknown drone material: " + materials[i].name);
                    materials[i] = Material("Drone_" + info.name, new Color(info.rgb[0], info.rgb[1], info.rgb[2]),
                        null, 1 - info.roughness, info.metallic);
                }
                renderer.sharedMaterials = materials;
            }

            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, .15f, -.028f);
            collider.size = new Vector3(.685f, .316f, .57f);
            var mount = new GameObject("CameraMount").transform;
            mount.SetParent(root.transform, false);
            mount.localPosition = new Vector3(0, .13f, .31f);
            var asset = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.transform.position = new Vector3(-3.45f, .044f, -3.35f);
            return instance.transform;
        }

        static GameObject Place(string label, string path, Vector3 position, float yaw, float width,
            Material first, Material second = null, string secondToken = "", bool collision = false, float pitch = 0, bool staticPlacement = true)
        {
            var root = new GameObject(label) { isStatic = staticPlacement };
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Gazebo/" + path);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
            visual.transform.SetParent(root.transform, false);
            visual.transform.localRotation *= Quaternion.Euler(pitch, 0, 0);
            var renderers = visual.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => second != null
                    && (m.name.IndexOf(secondToken, StringComparison.OrdinalIgnoreCase) >= 0
                    || renderer.name.IndexOf(secondToken, StringComparison.OrdinalIgnoreCase) >= 0) ? second : first).ToArray();
                renderer.gameObject.isStatic = staticPlacement;
            }
            float scale = width / Mathf.Max(bounds.size.x, bounds.size.z);
            visual.transform.localScale *= scale;
            visual.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            if (collision)
            {
                var box = root.AddComponent<BoxCollider>();
                box.center = Vector3.up * (bounds.size.y * scale / 2);
                box.size = bounds.size * scale;
            }
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            return root;
        }

        static Texture2D GazeboTexture(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Gazebo/" + path);

        static Material GroundMaterial(string name, string key, float meters, Color tint)
        {
            string prefix = Art + "PolyHaven/" + key;
            string normalPath = prefix + "_nor_gl_1k.jpg";
            var importer = (TextureImporter)AssetImporter.GetAtPath(normalPath);
            if (importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            var material = Material(name, tint, AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_diff_1k.jpg"), .2f);
            material.mainTextureScale = Vector2.one / meters;
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            material.EnableKeyword("_NORMALMAP");
            string maskPath = prefix + "_unity_masks_1k.png";
            var maskImporter = (TextureImporter)AssetImporter.GetAtPath(maskPath);
            if (maskImporter.sRGBTexture)
            {
                maskImporter.sRGBTexture = false;
                maskImporter.SaveAndReimport();
            }
            var masks = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
            material.SetTexture("_MetallicGlossMap", masks);
            material.SetTexture("_OcclusionMap", masks);
            material.SetFloat("_Smoothness", 1);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            return material;
        }

        static Material Material(string name, Color color, Texture texture, float smoothness, float metal = 0,
            string shader = "Universal Render Pipeline/Lit")
        {
            string path = Root + "Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }
            if (material.HasProperty("_BaseColor"))
            {
                material.color = color;
                material.mainTexture = texture;
                material.SetFloat("_Smoothness", smoothness);
                material.SetFloat("_Metallic", metal);
                material.enableInstancing = true;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static void SetLighting()
        {
            var sky = Material("RuralSky", Color.white, null, 0, shader: "Skybox/Panoramic");
            sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "PolyHaven/kloofendal_48d_partly_cloudy_puresky_2k.hdr"));
            sky.SetFloat("_Rotation", 82);
            sky.SetFloat("_Exposure", .92f);
            RenderSettings.skybox = sky;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = .68f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.66f, .73f, .84f);
            RenderSettings.ambientEquatorColor = new Color(.40f, .45f, .49f);
            RenderSettings.ambientGroundColor = new Color(.27f, .30f, .25f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.63f, .70f, .74f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .010f;
            var sun = new GameObject("Дневное солнце").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.22f;
            sun.color = new Color(1f, .95f, .87f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(40, -43, 0);
            RenderSettings.sun = sun;
        }

        [Serializable] sealed class Palette { public Paint[] materials; }
        [Serializable] sealed class Paint { public string name; public float[] rgb; public float metallic, roughness; }
    }
}
