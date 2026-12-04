using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// Riff → Setup Main Menu (run Riff → Setup Underwater and Riff → Setup Save System first; best with Riff.unity
// open, so the fish flock prefab can be copied from it). Rebuilds MainMenu.unity reproducibly:
//   • a small static reef diorama (sand floor from the terrain's sand layer, coral elements, soft light) —
//     decided over loading Riff.unity in the background, which would start every game service
//   • MenuCamera with UnderwaterCameraEffect fixed to the clear look, marine snow and a slow drift
//   • a preview stage (plinth, corals, AnimalModelPreview, PreviewCamera) for character creation
//   • one fish flock (FlockManager) if the game scene has one to copy
//   • MainMenuUI with MainMenuView (the UI itself is built from code at runtime), EventSystem, MainMenuLifetimeScope
//   • Assets/Settings/Menu/MenuUnderwaterConfig.asset (copy of the game's, shallow surface) — never overwritten
//   • build settings: MainMenu first, then Riff
// Everything it generated before (named Menu*/Preview*/MainMenuUI) is replaced; other objects in the scene stay.
public static class MainMenuSetup
{
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string MenuFolder = "Assets/Settings/Menu";
    private const string MenuUnderwaterPath = MenuFolder + "/MenuUnderwaterConfig.asset";
    private const string SandMaterialPath = MenuFolder + "/MenuSand.mat";
    private const string GameUnderwaterPath = "Assets/Settings/UnderwaterConfig.asset";
    private const string UnderwaterShaderPath = "Assets/Shaders/Underwater/Underwater.shader";
    private const string SnowMaterialPath = "Assets/Shaders/Underwater/MarineSnow.mat";
    private const string ThemePath = "Assets/Settings/InventoryTheme.asset";
    private const string SandLayerPath = "Assets/Terrain/SandLayer.terrainlayer";
    private const string CoralElementPath = "Assets/Art/CustomModels/Korallen_Element_NEW/Korallen_element_NEW.fbx";
    private const float MenuSurfaceHeight = 14f;
    private const int CoralCount = 16;
    private const int Seed = 7;
    private static readonly Vector3 PreviewStage = new Vector3(60f, 0f, 0f);
    private static readonly string[] Generated = { "MenuSet", "MenuCamera", "PreviewStage", "PreviewCamera", "MainMenuUI", "MenuFlock", "Main Camera" };

    [MenuItem("Riff/Setup Main Menu")]
    public static void Setup()
    {
        var report = new List<string>();
        GameObject fishPrefab = FindFishPrefab(report);

        Scene previous = SceneManager.GetActiveScene();
        string previousPath = previous.path;
        if (previous.isDirty && !EditorSceneManager.SaveModifiedScenesIfUserWantsTo(new[] { previous }))
        {
            Debug.Log("[MainMenuSetup] Cancelled.");
            return;
        }

        EnsureFolder(MenuFolder);
        UnderwaterConfig underwater = MenuUnderwaterConfig(report);
        Material sand = SandMaterial();

        Scene menu = File.Exists(MainMenuScenePath)
            ? EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single)
            : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        foreach (GameObject root in menu.GetRootGameObjects())
            if (System.Array.IndexOf(Generated, root.name) >= 0) Object.DestroyImmediate(root);

        RenderSettings.fog = false;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.36f, 0.42f);

        var random = new System.Random(Seed);
        BuildDiorama(sand, random);
        Camera menuCamera = BuildCamera("MenuCamera", new Vector3(-2f, 2.6f, -13f), new Vector3(3f, 1.6f, 4f), underwater, drift: true);
        menuCamera.tag = "MainCamera";
        (Camera previewCamera, AnimalModelPreview preview) = BuildPreviewStage(sand, underwater, random);
        if (fishPrefab != null) BuildFlock(fishPrefab);

        Ensure<EventSystem>("EventSystem", typeof(StandaloneInputModule));
        Ensure<MainMenuLifetimeScope>("MainMenuLifetimeScope");
        BuildUi(menuCamera, previewCamera, preview);

        EditorSceneManager.SaveScene(menu, MainMenuScenePath);
        SaveSystemSetup.UpdateBuildSettings(report);
        report.Add($"{MainMenuScenePath} rebuilt" + (fishPrefab != null ? " with a fish flock" : " (no flock — open Riff.unity before running this to copy it)"));

        if (!string.IsNullOrEmpty(previousPath) && previousPath != MainMenuScenePath)
            EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
        Debug.Log("[MainMenuSetup]\n  " + string.Join("\n  ", report));
    }

    private static GameObject FindFishPrefab(List<string> report)
    {
        foreach (FlockManager flock in Object.FindObjectsOfType<FlockManager>(true))
        {
            var serialized = new SerializedObject(flock);
            var prefab = serialized.FindProperty("_fishPrefab")?.objectReferenceValue as GameObject;
            if (prefab != null) return prefab;
        }
        return null;
    }

    private static UnderwaterConfig MenuUnderwaterConfig(List<string> report)
    {
        var config = AssetDatabase.LoadAssetAtPath<UnderwaterConfig>(MenuUnderwaterPath);
        if (config != null)
        {
            if (config.LooksAreOutdated)
            {
                config.UpgradeLooks();
                EditorUtility.SetDirty(config);
                report.Add($"{MenuUnderwaterPath} kept, presets upgraded to revision {UnderwaterConfig.CurrentLookRevision}");
            }
            else report.Add($"{MenuUnderwaterPath} kept");
            return config;
        }
        var game = AssetDatabase.LoadAssetAtPath<UnderwaterConfig>(GameUnderwaterPath);
        config = game != null ? Object.Instantiate(game) : ScriptableObject.CreateInstance<UnderwaterConfig>();
        config.UpgradeLooks();
        // The diorama sits at y = 0: a shallow surface keeps it bright and lets the god rays reach it.
        config.surfaceHeight = MenuSurfaceHeight;
        config.lookRevision = UnderwaterConfig.CurrentLookRevision;
        AssetDatabase.CreateAsset(config, MenuUnderwaterPath);
        report.Add($"{MenuUnderwaterPath} created (surface {MenuSurfaceHeight} m)");
        return config;
    }

    private static Material SandMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(SandMaterialPath);
        if (material != null) return material;
        material = new Material(Shader.Find("Standard"));
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(SandLayerPath);
        if (layer != null)
        {
            material.mainTexture = layer.diffuseTexture;
            material.mainTextureScale = new Vector2(12f, 12f);
        }
        material.SetFloat("_Glossiness", 0.1f);
        AssetDatabase.CreateAsset(material, SandMaterialPath);
        return material;
    }

    private static void BuildDiorama(Material sand, System.Random random)
    {
        var set = new GameObject("MenuSet");
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "SandFloor";
        floor.transform.SetParent(set.transform);
        floor.transform.localScale = new Vector3(14f, 1f, 14f);
        floor.GetComponent<Renderer>().sharedMaterial = sand;
        Object.DestroyImmediate(floor.GetComponent<Collider>());

        var sun = new GameObject("MenuSun", typeof(Light));
        sun.transform.SetParent(set.transform);
        sun.transform.rotation = Quaternion.Euler(62f, 35f, 0f);
        Light light = sun.GetComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(0.75f, 0.9f, 1f);
        light.intensity = 0.9f;
        light.shadows = LightShadows.Soft;

        var coral = AssetDatabase.LoadAssetAtPath<GameObject>(CoralElementPath);
        if (coral == null) return;
        // A loose arc in front of the camera, nearer ones smaller, so the title side (left) stays calm.
        for (int i = 0; i < CoralCount; i++)
        {
            float angle = Mathf.Lerp(-20f, 120f, (float)random.NextDouble()) * Mathf.Deg2Rad;
            float distance = Mathf.Lerp(5f, 22f, (float)random.NextDouble());
            var position = new Vector3(Mathf.Sin(angle) * distance, 0f, Mathf.Cos(angle) * distance);
            Place(coral, set.transform, "Coral", position, Mathf.Lerp(0.6f, 2.2f, distance / 22f), random);
        }
    }

    private static (Camera, AnimalModelPreview) BuildPreviewStage(Material sand, UnderwaterConfig underwater, System.Random random)
    {
        var stage = new GameObject("PreviewStage");
        stage.transform.position = PreviewStage;
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "StageFloor";
        floor.transform.SetParent(stage.transform, false);
        floor.transform.localScale = new Vector3(4f, 1f, 4f);
        floor.GetComponent<Renderer>().sharedMaterial = sand;
        Object.DestroyImmediate(floor.GetComponent<Collider>());
        GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        plinth.name = "Plinth";
        plinth.transform.SetParent(stage.transform, false);
        plinth.transform.localScale = new Vector3(2.2f, 0.15f, 2.2f);
        plinth.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        plinth.GetComponent<Renderer>().sharedMaterial = sand;
        Object.DestroyImmediate(plinth.GetComponent<Collider>());

        var coral = AssetDatabase.LoadAssetAtPath<GameObject>(CoralElementPath);
        if (coral != null)
            for (int i = 0; i < 7; i++)
            {
                float x = Mathf.Lerp(-5f, 5f, i / 6f);
                Place(coral, stage.transform, "BackdropCoral", new Vector3(x, 0f, 4f + (float)random.NextDouble() * 3f),
                      Mathf.Lerp(1.2f, 2.4f, (float)random.NextDouble()), random);
            }

        var pivotRoot = new GameObject("PreviewPivot");
        pivotRoot.transform.SetParent(stage.transform, false);
        pivotRoot.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        var model = new GameObject("Model");
        model.transform.SetParent(pivotRoot.transform, false);
        var preview = pivotRoot.AddComponent<AnimalModelPreview>();

        Vector3 pivotWorld = pivotRoot.transform.position;
        Camera camera = BuildCamera("PreviewCamera", pivotWorld + new Vector3(-0.9f, 0.5f, -3f), pivotWorld, underwater, drift: false);
        camera.gameObject.SetActive(false);
        // The panel covers the left third, so the model is framed right of centre.
        camera.transform.position += camera.transform.right * -0.9f;

        var serialized = new SerializedObject(preview);
        serialized.FindProperty("_pivot").objectReferenceValue = model.transform;
        serialized.FindProperty("_camera").objectReferenceValue = camera;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return (camera, preview);
    }

    private static Camera BuildCamera(string name, Vector3 position, Vector3 lookAt, UnderwaterConfig underwater, bool drift)
    {
        var go = new GameObject(name, typeof(Camera), typeof(AudioListener));
        go.transform.position = position;
        go.transform.LookAt(lookAt);
        Camera camera = go.GetComponent<Camera>();
        camera.farClipPlane = 70f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.03f, 0.1f, 0.13f);

        var effect = go.AddComponent<UnderwaterCameraEffect>();
        var serialized = new SerializedObject(effect);
        serialized.FindProperty("_config").objectReferenceValue = underwater;
        serialized.FindProperty("_shader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>(UnderwaterShaderPath);
        serialized.FindProperty("_fixedClarity").floatValue = 1f;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        var snow = AssetDatabase.LoadAssetAtPath<Material>(SnowMaterialPath);
        if (snow != null) go.AddComponent<MarineSnowRenderer>().SetMaterial(snow);
        if (drift) go.AddComponent<MenuCameraDrift>();
        return camera;
    }

    private static void BuildFlock(GameObject fishPrefab)
    {
        var go = new GameObject("MenuFlock", typeof(FlockManager));
        go.transform.position = new Vector3(4f, 3f, 8f);
        var serialized = new SerializedObject(go.GetComponent<FlockManager>());
        serialized.FindProperty("_fishPrefab").objectReferenceValue = fishPrefab;
        serialized.FindProperty("_fishCount").intValue = 40;
        serialized.FindProperty("_boundsHalfExtents").vector3Value = new Vector3(14f, 3f, 10f);
        serialized.FindProperty("_minHeightAboveGround").floatValue = 1f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildUi(Camera menuCamera, Camera previewCamera, AnimalModelPreview preview)
    {
        var ui = new GameObject("MainMenuUI", typeof(RectTransform), typeof(MainMenuView));
        var serialized = new SerializedObject(ui.GetComponent<MainMenuView>());
        serialized.FindProperty("_theme").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InventoryTheme>(ThemePath);
        serialized.FindProperty("_menuCamera").objectReferenceValue = menuCamera.gameObject;
        serialized.FindProperty("_previewCamera").objectReferenceValue = previewCamera.gameObject;
        serialized.FindProperty("_preview").objectReferenceValue = preview;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Place(GameObject model, Transform parent, string name, Vector3 position, float scale, System.Random random)
    {
        // A plain copy, not a prefab instance: its colliders can be removed without overrides.
        GameObject instance = Object.Instantiate(model, parent);
        instance.name = name;
        instance.transform.localPosition = position;
        instance.transform.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
        instance.transform.localScale = Vector3.one * scale;
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
    }

    private static void Ensure<T>(string name, params System.Type[] extra) where T : Component
    {
        if (Object.FindObjectOfType<T>(true) != null) return;
        var types = new List<System.Type> { typeof(T) };
        types.AddRange(extra);
        new GameObject(name, types.ToArray());
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
    }
}
