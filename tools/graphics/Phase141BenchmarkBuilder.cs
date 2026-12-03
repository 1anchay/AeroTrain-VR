
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class Phase141BenchmarkBuilder
{
    const string Generated = "Assets/ComparisonGenerated";
    const string Assets = "Assets/ComparisonSources";

    public static void Build()
    {
        string pipelineName = GraphicsSettings.defaultRenderPipeline.GetType().Name;
        bool hdrp = pipelineName == "HDRenderPipelineAsset";
        string pipeline = hdrp ? "HDRP" : "URP";
        Directory.CreateDirectory(Generated);
        AssetDatabase.Refresh();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var floor = Surface("Asphalt", "asphalt_track", hdrp, 15);
        var pavement = Surface("Concrete", "concrete_floor_02", hdrp, 8);
        var steel = Surface("Seamed shell", "rusty_metal_04", hdrp, 2);
        var exterior = GameObject.CreatePrimitive(PrimitiveType.Plane);
        exterior.name = "Apron";
        exterior.transform.localScale = new Vector3(6, 1, 6);
        exterior.GetComponent<MeshRenderer>().sharedMaterial = floor;
        exterior.isStatic = true;
        GameObject hall = Shape("Aircraft Hangar", Load<Mesh>("open-hangar-shell.asset"), steel, new Vector3(0, .01f, 2.8f));
        hall.transform.localScale *= .938f;
        var interiorFloor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        interiorFloor.name = "Concrete floor";
        interiorFloor.transform.SetPositionAndRotation(new Vector3(0, .018f, 2.8f), Quaternion.identity);
        interiorFloor.transform.localScale = new Vector3(1.64f, 1, 1.65f);
        interiorFloor.GetComponent<MeshRenderer>().sharedMaterial = pavement;
        interiorFloor.isStatic = true;
        Imported("metal_tool_chest", new Vector3(2.4f, 0, -2.3f), 26, hdrp);
        Imported("industrial_storage_cart", new Vector3(-2.2f, 0, -.2f), 92, hdrp);
        Imported("concrete_road_barrier", new Vector3(3.65f, 0, -6.7f), 6, hdrp);
        Imported("wooden_crate_01", new Vector3(-2.4f, .02f, -5.3f), 35, hdrp);
        Imported("plastic_crate_02", new Vector3(1.4f, .03f, -3.4f), -70, hdrp);

        Light sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(34, 153, 0);
        sun.color = new Color(1, .91f, .78f);
        sun.shadows = LightShadows.Soft;
        sun.lightmapBakeType = LightmapBakeType.Mixed;
        sun.useColorTemperature = false;
        if (hdrp) ConfigureHDRPLight(sun);
        else sun.intensity = 1.45f;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.42f, .51f, .65f);
        RenderSettings.ambientEquatorColor = new Color(.28f, .32f, .37f);
        RenderSettings.ambientGroundColor = new Color(.18f, .16f, .13f);

        ConfigureSky(hdrp);

        var observer = new GameObject("Review Camera").AddComponent<Camera>();
        observer.transform.SetPositionAndRotation(new Vector3(7.5f, 3.2f, -13.1f), Quaternion.LookRotation(new Vector3(-8.1f, -1.8f, 14f)));
        observer.nearClipPlane = .08f;
        observer.farClipPlane = 140;
        observer.fieldOfView = 65;
        observer.allowHDR = true;
        var rt = new RenderTexture(720, 405, 24) { name = "Operator Feed", antiAliasing = 1 };
        AssetDatabase.CreateAsset(rt, $"{Generated}/Operator Feed.renderTexture");
        var fpv = new GameObject("FPV Camera").AddComponent<Camera>();
        fpv.transform.SetPositionAndRotation(new Vector3(-3.2f, 1.46f, -3.2f), Quaternion.LookRotation(new Vector3(2, -.5f, 4.9f)));
        fpv.nearClipPlane = .08f;
        fpv.farClipPlane = 140;
        fpv.fieldOfView = 72;
        fpv.targetTexture = rt;
        var canvas = new GameObject("Operator Display", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var panel = new GameObject("FPV Render Texture", typeof(RectTransform)).AddComponent<RawImage>();
        panel.transform.SetParent(canvas.transform, false);
        panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(1, 0);
        panel.rectTransform.pivot = new Vector2(1, 0);
        panel.rectTransform.anchoredPosition = new Vector2(-24, 24);
        panel.rectTransform.sizeDelta = new Vector2(320, 180);
        panel.texture = rt;
        var run = new GameObject("Benchmark").AddComponent<Phase141BenchmarkRuntime>();
        run.pipeline = pipeline;
        run.mainView = observer;
        run.feedView = fpv;
        run.feed = rt;
        run.panel = panel;

        PlayerSettings.productName = "AeroTrain Bench " + pipeline;
        PlayerSettings.companyName = "AeroTrain";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.runInBackground = true;
        PlayerSettings.enableFrameTimingStats = true;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
        if (hdrp) QualitySettings.SetQualityLevel(1, true);
        else QualitySettings.SetQualityLevel(5, true);

        var xrPackage = FindType("UnityEditor.XR.OpenXR.OpenXRPackageSettings");
        if (xrPackage != null)
        {
            var package = xrPackage.GetMethod("GetOrCreateInstance").Invoke(null, null);
            var standalone = xrPackage.GetMethod("GetSettingsForBuildTargetGroup").Invoke(package, new object[] { BuildTargetGroup.Standalone });
            Debug.Log("OpenXR Standalone settings loaded " + (standalone != null));
            AssetDatabase.SaveAssets();
        }
        string scenePath = $"{Generated}/{pipeline} Photorealistic Benchmark.unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        var build = BuildPipeline.BuildPlayer(new[] { scenePath }, Environment.GetEnvironmentVariable("AEROTRAIN_BENCH_EXE"), BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (build.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new InvalidOperationException(build.summary.result.ToString());
    }

    static void ConfigureHDRPLight(Light light)
    {
        Type data = FindType("UnityEngine.Rendering.HighDefinition.HDAdditionalLightData");
        light.gameObject.AddComponent(data);
        light.intensity = 65000;
    }

    static Type FindType(string fullName) =>
        AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(fullName)).FirstOrDefault(type => type != null);

    static void ConfigureSky(bool hdrp)
    {
        const string hdri = "kloofendal_48d_partly_cloudy_puresky_2k.hdr";
        var importer = (TextureImporter)AssetImporter.GetAtPath($"{Assets}/{hdri}");
        if (importer.textureShape != TextureImporterShape.TextureCube)
        {
            importer.textureShape = TextureImporterShape.TextureCube;
            importer.SaveAndReimport();
        }
        var sky = Load<Cubemap>(hdri);
        if (!hdrp)
        {
            var material = new Material(Shader.Find("Skybox/Cubemap"));
            material.SetTexture("_Tex", sky);
            material.SetFloat("_Rotation", 82);
            AssetDatabase.CreateAsset(material, $"{Generated}/Comparison Sky.mat");
            RenderSettings.skybox = material;
            return;
        }

        const string ns = "UnityEngine.Rendering.HighDefinition.";
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, $"{Generated}/Comparison Sky.asset");
        var environment = profile.Add(FindType(ns + "VisualEnvironment"));
        Set(environment, "skyType", 1);
        var hdriSky = profile.Add(FindType(ns + "HDRISky"));
        Set(hdriSky, "hdriSky", sky);
        Set(hdriSky, "rotation", 82f);
        var exposure = profile.Add(FindType(ns + "Exposure"));
        Set(exposure, "fixedExposure", 12.8f);
        var tone = profile.Add(FindType(ns + "Tonemapping"));
        var parameter = tone.GetType().GetField("mode").GetValue(tone);
        var type = parameter.GetType().GetProperty("value").PropertyType;
        Set(tone, "mode", Enum.Parse(type, "ACES"));
        foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        var volume = new GameObject("HDRP Sky and Exposure").AddComponent<Volume>();
        volume.sharedProfile = profile;
        volume.isGlobal = true;

        static void Set(VolumeComponent component, string field, object value)
        {
            var parameter = (VolumeParameter)component.GetType().GetField(field).GetValue(component);
            parameter.overrideState = true;
            parameter.GetType().GetProperty("value").SetValue(parameter, value);
        }
    }

    static T Load<T>(string file) where T : Object => AssetDatabase.LoadAssetAtPath<T>($"{Assets}/{file}");

    static GameObject Shape(string name, Mesh mesh, Material material, Vector3 position)
    {
        var item = new GameObject(name);
        item.transform.position = position;
        item.AddComponent<MeshFilter>().sharedMesh = mesh;
        item.AddComponent<MeshRenderer>().sharedMaterials = Enumerable.Repeat(material, mesh.subMeshCount).ToArray();
        item.isStatic = true;
        return item;
    }

    static void Imported(string id, Vector3 position, float angle, bool hdrp)
    {
        var source = Load<GameObject>($"{id}/Model.obj");
        if (source == null) throw new InvalidOperationException(id);
        var item = (GameObject)PrefabUtility.InstantiatePrefab(source);
        var renderers = item.GetComponentsInChildren<MeshRenderer>();
        Bounds bounds = renderers[0].bounds;
        var material = Surface(id, id, hdrp, 1);
        foreach (var renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
            renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
            renderer.gameObject.isStatic = true;
        }
        Vector3 pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        var yaw = Quaternion.Euler(0, angle, 0);
        item.transform.SetPositionAndRotation(position - yaw * pivot, yaw);
    }

    static Material Surface(string name, string id, bool hdrp, float factor)
    {
        var shader = Shader.Find(hdrp ? "HDRP/Lit" : "Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("Lit shader missing");
        var material = new Material(shader);
        var scale = Vector2.one * factor;
        var albedo = Load<Texture2D>($"{id}/Base.jpg");
        var normal = Load<Texture2D>($"{id}/Normal.jpg");
        var mask = Load<Texture2D>($"{id}/Mask.png");
        string baseName = hdrp ? "_BaseColorMap" : "_BaseMap";
        material.SetTexture(baseName, albedo);
        material.SetTextureScale(baseName, scale);
        material.SetTexture(hdrp ? "_NormalMap" : "_BumpMap", normal);
        material.SetTexture(hdrp ? "_MaskMap" : "_MetallicGlossMap", mask);
        material.SetFloat("_Metallic", 1);
        material.SetFloat("_Smoothness", 1);
        if (hdrp)
        {
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
            material.EnableKeyword("_MASKMAP");
        }
        else
        {
            material.SetTexture("_OcclusionMap", mask);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
        }
        AssetDatabase.CreateAsset(material, $"{Generated}/{name}.mat");
        return material;
    }
}
