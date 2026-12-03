using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Riff → Setup Trash Locator (Riff.unity open): the particle effect every lying trash piece gets at runtime.
//   • Assets/Art/VFX/TrashLocator/TrashLocator_Dot.png — soft round dot (TrashLocatorMath.SoftDot)
//   • Assets/Art/VFX/TrashLocator/TrashLocator_Additive.mat — Legacy Shaders/Particles/Additive
//   • Assets/Art/VFX/TrashLocator/TrashLocator.prefab — TrashLocatorEffect.BuildDefault (same look as the code fallback)
//   • Assets/Settings/TrashLocatorConfig.asset, assigned to GameLifetimeScope._trashLocatorConfig
// Texture and material are kept if present. The prefab is rebuilt only if it is the unchanged output of an older
// generator revision (hand-edited: kept + warning); an outdated config gets its size fields upgraded
// (TrashLocatorConfig.Upgrade: untuned fields → new defaults, tuned ones kept and reported). The trash prefabs are
// not touched: TrashPickupHandler attaches the effect at runtime, so icons and size normalisation never see it.
public static class TrashLocatorSetup
{
    private const string Folder = "Assets/Art/VFX/TrashLocator";
    private const string TexturePath = Folder + "/TrashLocator_Dot.png";
    private const string MaterialPath = Folder + "/TrashLocator_Additive.mat";
    private const string PrefabPath = Folder + "/TrashLocator.prefab";
    private const string ConfigPath = "Assets/Settings/TrashLocatorConfig.asset";
    private const int TextureResolution = 64;

    [MenuItem("Riff/Setup Trash Locator")]
    public static void Setup()
    {
        var report = new List<string>();
        EnsureFolder(Folder);
        Texture2D texture = SetupTexture(report);
        Material material = SetupMaterial(texture, report);
        GameObject prefab = SetupPrefab(material, report);
        TrashLocatorConfig config = SetupConfig(prefab, report);
        AssignConfig(config, report);
        AssetDatabase.SaveAssets();
        Debug.Log($"[TrashLocatorSetup]\n  {string.Join("\n  ", report)}\n  Save the scene with Ctrl+S.", config);
    }

    private static Texture2D SetupTexture(List<string> report)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (existing != null)
        {
            report.Add($"{TexturePath} kept");
            return existing;
        }

        var pixels = new Texture2D(TextureResolution, TextureResolution, TextureFormat.RGBA32, false);
        for (int y = 0; y < TextureResolution; y++)
            for (int x = 0; x < TextureResolution; x++)
                pixels.SetPixel(x, y, new Color(1f, 1f, 1f, TrashLocatorMath.SoftDot(
                    (x + 0.5f) / TextureResolution, (y + 0.5f) / TextureResolution)));
        pixels.Apply();
        File.WriteAllBytes(TexturePath, pixels.EncodeToPNG());
        Object.DestroyImmediate(pixels);
        AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceSynchronousImport);

        if (AssetImporter.GetAtPath(TexturePath) is TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
        }
        report.Add($"{TexturePath} created");
        return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
    }

    private static Material SetupMaterial(Texture2D texture, List<string> report)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null)
        {
            report.Add($"{MaterialPath} kept");
            return material;
        }

        Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
        if (shader == null)
        {
            shader = Shader.Find("Particles/Standard Unlit");
            report.Add("Legacy Shaders/Particles/Additive not found — using Particles/Standard Unlit (set it to Additive by hand)");
        }
        material = new Material(shader) { mainTexture = texture };
        if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        AssetDatabase.CreateAsset(material, MaterialPath);
        report.Add($"{MaterialPath} created");
        return material;
    }

    // An existing prefab is rebuilt only when it is exactly what an earlier generator revision made (its
    // signature); one edited by hand is kept and reported.
    private static GameObject SetupPrefab(Material material, List<string> report)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject root = TrashLocatorEffect.BuildDefault(material);
        try
        {
            if (prefab == null)
            {
                prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                report.Add($"{PrefabPath} created (root = sparkles, child \"{TrashLocatorEffect.GroundChildName}\" = floor pulse)");
                return prefab;
            }

            float[] current = Signature(prefab);
            if (Matches(current, Signature(root)))
            {
                report.Add($"{PrefabPath} kept (already the current default look)");
                return prefab;
            }
            if (current == null || !Matches(current, Revision1Signature))
            {
                Debug.LogWarning($"[TrashLocatorSetup] {PrefabPath} was edited by hand and is NOT rebuilt. The new " +
                                 "default look (sparkles 0.15–0.3 m, 9/s, rising 1–2.7 m; floor glow 1.5 m) is only " +
                                 "applied if you delete the prefab and run Riff → Setup Trash Locator again.", prefab);
                report.Add($"{PrefabPath} kept (edited by hand, see warning)");
                return prefab;
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            report.Add($"{PrefabPath} rebuilt with the new default look (was the unchanged revision-1 prefab)");
            return prefab;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static TrashLocatorConfig SetupConfig(GameObject prefab, List<string> report)
    {
        var config = AssetDatabase.LoadAssetAtPath<TrashLocatorConfig>(ConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<TrashLocatorConfig>();
            config.revision = TrashLocatorConfig.CurrentRevision;
            config.effectPrefab = prefab;
            AssetDatabase.CreateAsset(config, ConfigPath);
            report.Add($"{ConfigPath} created");
            return config;
        }

        if (config.IsOutdated)
        {
            foreach (string line in config.Upgrade()) report.Add($"{ConfigPath} upgraded: {line}");
            EditorUtility.SetDirty(config);
        }

        string prefabPath = config.effectPrefab != null ? AssetDatabase.GetAssetPath(config.effectPrefab) : null;
        if (config.effectPrefab == null || prefabPath == PrefabPath)
        {
            // Also re-points the field after a rebuild of the generated prefab.
            if (config.effectPrefab != prefab)
            {
                config.effectPrefab = prefab;
                EditorUtility.SetDirty(config);
                report.Add($"{ConfigPath}: effect prefab assigned");
            }
            else
            {
                report.Add($"{ConfigPath} kept (effect prefab {prefab.name})");
            }
        }
        else
        {
            report.Add($"{ConfigPath} kept (own effect prefab {config.effectPrefab.name} at {prefabPath})");
        }
        return config;
    }

    // Values of TrashLocatorEffect.BuildDefault as of TrashLocatorConfig revision 1, in the order of Signature.
    private static readonly float[] Revision1Signature =
    {
        2.5f, 4f, 0.07f, 0.16f, 6f, 0.35f, 0.2f, 0.45f, 32f,
        3f, 3f, 1.2f, 1.2f, 0.5f, 0.3f, 4f,
    };

    // Sparkles: lifetime min/max, size min/max, rate, shape radius, rise speed min/max, max particles;
    // ground: lifetime min/max, size min/max, rate, colour alpha, max particles. Null if the structure differs.
    private static float[] Signature(GameObject root)
    {
        ParticleSystem sparkles = root != null ? root.GetComponent<ParticleSystem>() : null;
        Transform groundTransform = root != null ? root.transform.Find(TrashLocatorEffect.GroundChildName) : null;
        ParticleSystem ground = groundTransform != null ? groundTransform.GetComponent<ParticleSystem>() : null;
        if (sparkles == null || ground == null) return null;

        var values = new List<float>();
        ParticleSystem.MainModule main = sparkles.main;
        AddRange(values, main.startLifetime);
        AddRange(values, main.startSize);
        values.Add(sparkles.emission.rateOverTime.constant);
        values.Add(sparkles.shape.radius);
        AddRange(values, sparkles.velocityOverLifetime.y);
        values.Add(main.maxParticles);

        ParticleSystem.MainModule groundMain = ground.main;
        AddRange(values, groundMain.startLifetime);
        AddRange(values, groundMain.startSize);
        values.Add(ground.emission.rateOverTime.constant);
        values.Add(groundMain.startColor.color.a);
        values.Add(groundMain.maxParticles);
        return values.ToArray();
    }

    private static void AddRange(List<float> values, ParticleSystem.MinMaxCurve curve)
    {
        if (curve.mode == ParticleSystemCurveMode.TwoConstants)
        {
            values.Add(curve.constantMin);
            values.Add(curve.constantMax);
        }
        else
        {
            float value = curve.mode == ParticleSystemCurveMode.Constant ? curve.constant : curve.curveMultiplier;
            values.Add(value);
            values.Add(value);
        }
    }

    private static bool Matches(float[] a, float[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
            if (Mathf.Abs(a[i] - b[i]) > 1e-3f) return false;
        return true;
    }

    private static void AssignConfig(TrashLocatorConfig config, List<string> report)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        if (scope == null)
        {
            report.Add("no GameLifetimeScope in the open scene — config NOT assigned (open Riff.unity)");
            return;
        }
        var serialized = new SerializedObject(scope);
        SerializedProperty property = serialized.FindProperty("_trashLocatorConfig");
        if (property.objectReferenceValue != null && property.objectReferenceValue != config)
        {
            report.Add($"GameLifetimeScope keeps its config {property.objectReferenceValue.name}");
            return;
        }
        property.objectReferenceValue = config;
        serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scope.gameObject.scene);
        report.Add("config assigned to the GameLifetimeScope");
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
