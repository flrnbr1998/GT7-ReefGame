using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class UnderwaterSetup
{
    private const string ConfigPath = "Assets/Settings/UnderwaterConfig.asset";
    private const string MenuConfigPath = "Assets/Settings/Menu/MenuUnderwaterConfig.asset";
    private const string ShaderPath = "Assets/Shaders/Underwater/Underwater.shader";
    private const string SnowShaderPath = "Assets/Shaders/Underwater/MarineSnow.shader";
    private const string SnowMaterialPath = "Assets/Shaders/Underwater/MarineSnow.mat";
    private const float SurfaceMarginAboveTerrain = 10f;

    [MenuItem("Riff/Setup Underwater")]
    public static void Setup()
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            Debug.LogError("[UnderwaterSetup] No camera tagged MainCamera — open Riff.unity first.");
            return;
        }

        UnderwaterConfig config = LoadOrCreateConfig();
        AssignCaustics(config);
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null) Debug.LogWarning($"[UnderwaterSetup] Shader not found at {ShaderPath}.");

        var effect = camera.GetComponent<UnderwaterCameraEffect>();
        if (effect == null) effect = Undo.AddComponent<UnderwaterCameraEffect>(camera.gameObject);

        var so = new SerializedObject(effect);
        so.FindProperty("_config").objectReferenceValue = config;
        so.FindProperty("_shader").objectReferenceValue = shader;
        so.ApplyModifiedProperties();

        SetupMarineSnow(camera);
        UpgradeMenuConfig();

        // The effect owns the distance fade; Unity's fog would darken opaque geometry a second time.
        RenderSettings.fog = false;

        int prefabs = DimCoralLightsInPrefabs();
        int instances = DimCoralLightsInScene();

        EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
        Selection.activeObject = config;
        Debug.Log($"[UnderwaterSetup] Done on '{camera.name}'. Surface height {config.surfaceHeight:0.#} m. " +
                  $"Coral lights dimmed: {prefabs} prefab(s), {instances} scene instance(s). Save the scene with Ctrl+S.");
    }

    // Each coral carries a point light at its own pivot (CoralGrowthBase tints it on bleach/recolor). At the
    // original intensity of 5–7 the coral's surface, less than 2 m away, was lit several times over and glared
    // through the water. Vertex mode keeps the many coral lights out of the 4 per-pixel slots, where they
    // swapped in and out with the camera position.
    private const float CoralLightIntensity = 1.5f;
    private const LightRenderMode CoralLightRenderMode = LightRenderMode.ForceVertex;
    private static readonly string[] CoralPrefabFolders = { "Assets/Art", "Assets/Prefabs", "Assets/GrowingCorals" };

    private static int DimCoralLightsInPrefabs()
    {
        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", CoralPrefabFolders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || !NeedsDimming(asset)) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (CoralGrowthBase coral in root.GetComponentsInChildren<CoralGrowthBase>(true))
                    if (coral.TryGetComponent(out Light light)) Dim(light);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                changed++;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        return changed;
    }

    private static int DimCoralLightsInScene()
    {
        int changed = 0;
        foreach (CoralGrowthBase coral in Object.FindObjectsOfType<CoralGrowthBase>(true))
        {
            if (!coral.TryGetComponent(out Light light) || IsDimmed(light)) continue;
            Undo.RecordObject(light, "Dim coral light");
            Dim(light);
            PrefabUtility.RecordPrefabInstancePropertyModifications(light);
            changed++;
        }
        return changed;
    }

    private static bool NeedsDimming(GameObject prefab)
    {
        foreach (CoralGrowthBase coral in prefab.GetComponentsInChildren<CoralGrowthBase>(true))
            if (coral.TryGetComponent(out Light light) && !IsDimmed(light)) return true;
        return false;
    }

    private static bool IsDimmed(Light light) =>
        Mathf.Approximately(light.intensity, CoralLightIntensity) && light.renderMode == CoralLightRenderMode;

    private static void Dim(Light light)
    {
        light.intensity = CoralLightIntensity;
        light.renderMode = CoralLightRenderMode;
    }

    private const string CausticsPath = "Assets/Shaders/Underwater/UnderwaterCaustics.png";
    private const int CausticsSize = 1024;
    private const int CausticsSeed = 11;
    // Grazing ground would otherwise smear the thin lines into a grey blur.
    private const int CausticsAnisoLevel = 16;

    private static void AssignCaustics(UnderwaterConfig config)
    {
        Undo.RecordObject(config, "Assign underwater caustics");
        config.causticsTexture = GenerateCausticsTexture(config.causticsCellsPerTile);
        ApplyDefaultsIfOutdated(config);
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
    }

    // One particle renderer on the main camera; a second one would draw the volume twice.
    private static void SetupMarineSnow(Camera camera)
    {
        Material material = LoadOrCreateSnowMaterial();
        var renderer = camera.GetComponent<MarineSnowRenderer>();
        if (renderer == null) renderer = Undo.AddComponent<MarineSnowRenderer>(camera.gameObject);
        Undo.RecordObject(renderer, "Assign marine snow material");
        renderer.SetMaterial(material);
        EditorUtility.SetDirty(renderer);
    }

    private static Material LoadOrCreateSnowMaterial()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(SnowShaderPath);
        if (shader == null)
        {
            Debug.LogWarning($"[UnderwaterSetup] Shader not found at {SnowShaderPath}.");
            return null;
        }
        var material = AssetDatabase.LoadAssetAtPath<Material>(SnowMaterialPath);
        if (material != null)
        {
            material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
        }
        material = new Material(shader) { name = "MarineSnow" };
        AssetDatabase.CreateAsset(material, SnowMaterialPath);
        return material;
    }

    // The main menu's copy (MainMenuSetup) has its own surface height and tuning; it only gets the new fields.
    private static void UpgradeMenuConfig()
    {
        var menu = AssetDatabase.LoadAssetAtPath<UnderwaterConfig>(MenuConfigPath);
        if (menu == null || !menu.LooksAreOutdated) return;
        Undo.RecordObject(menu, "Upgrade menu underwater presets");
        ApplyDefaultsIfOutdated(menu);
        EditorUtility.SetDirty(menu);
        AssetDatabase.SaveAssets();
    }

    // Older configs deserialize the newer WaterLook fields as 0, which would render the scene black, the
    // caustics invisible or the particles, god rays and surface missing. Revision 2 and later only get the fields
    // added after their revision; older ones get both presets and the settings that replaced older ones reset.
    private static void ApplyDefaultsIfOutdated(UnderwaterConfig config)
    {
        if (!config.LooksAreOutdated) return;
        if (config.lookRevision >= 2)
        {
            int from = config.lookRevision;
            config.UpgradeLooks();
            string added = from < 3 ? "particle, god ray and surface" : "surface";
            Debug.Log($"[UnderwaterSetup] {config.name}: {added} values added to both water presets " +
                      $"(revision {from} → {UnderwaterConfig.CurrentLookRevision}); the rest keeps its tuning.");
            return;
        }
        var defaults = ScriptableObject.CreateInstance<UnderwaterConfig>();
        try
        {
            config.ResetLooks();
            config.causticsDepthFade = defaults.causticsDepthFade;
            config.causticsChromaticSplit = defaults.causticsChromaticSplit;
            config.causticsFadeStart = defaults.causticsFadeStart;
            config.causticsFadeEnd = defaults.causticsFadeEnd;
        }
        finally
        {
            Object.DestroyImmediate(defaults);
        }
        Debug.Log("[UnderwaterSetup] Water presets reset to the current defaults (murky + reference look).");
    }

    private static Texture2D GenerateCausticsTexture(int cellsPerTile)
    {
        float[] values = CausticsPattern.DrawEdgeField(CausticsSize, cellsPerTile, CausticsSeed,
                                                       UnderwaterConfig.CausticsEdgeFieldRange);
        var pixels = new Color32[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            byte v = (byte)Mathf.RoundToInt(values[i] * 255f);
            pixels[i] = new Color32(v, v, v, 255);
        }

        var texture = new Texture2D(CausticsSize, CausticsSize, TextureFormat.RGBA32, false);
        try
        {
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(CausticsPath, texture.EncodeToPNG());
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }

        AssetDatabase.ImportAsset(CausticsPath, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(CausticsPath);
        // Default type + R8 keeps the red channel; SingleChannel would default to reading alpha.
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = false;
        // Mipmaps keep the pattern from sparkling on distant, grazing ground.
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = CausticsAnisoLevel;
        importer.maxTextureSize = CausticsSize;
        var settings = importer.GetDefaultPlatformTextureSettings();
        settings.format = TextureImporterFormat.R8;
        settings.maxTextureSize = CausticsSize;
        importer.SetPlatformTextureSettings(settings);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(CausticsPath);
    }

    private static UnderwaterConfig LoadOrCreateConfig()
    {
        var config = AssetDatabase.LoadAssetAtPath<UnderwaterConfig>(ConfigPath);
        if (config != null) return config;

        config = ScriptableObject.CreateInstance<UnderwaterConfig>();
        config.lookRevision = UnderwaterConfig.CurrentLookRevision;
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null)
            config.surfaceHeight = terrain.transform.position.y + terrain.terrainData.bounds.max.y + SurfaceMarginAboveTerrain;

        AssetDatabase.CreateAsset(config, ConfigPath);
        AssetDatabase.SaveAssets();
        return config;
    }
}
