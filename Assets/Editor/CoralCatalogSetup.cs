using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CoralCatalogSetup
{
    private const string IconFolder = "Assets/Sprites/CoralIcons";
    private const string CatalogPath = "Assets/Settings/CoralCatalog.asset";
    private const int IconResolution = 256;

    private static readonly Dictionary<CoralType, string> _displayNames = new Dictionary<CoralType, string>
    {
        { CoralType.BubbleCoral,   "Blasenkoralle" },
        { CoralType.RandomCoral,   "Wildkoralle" },
        { CoralType.TreeCoral,     "Tischkoralle" },
        { CoralType.StaghornCoral, "Geweihkoralle" },
        { CoralType.RedCoral,      "Rote Koralle" },
    };

    private static readonly List<string> _report = new List<string>();

    [MenuItem("Riff/Setup Coral Catalog")]
    public static void Setup()
    {
        _report.Clear();
        Directory.CreateDirectory(IconFolder);
        Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
        AssetDatabase.Refresh();

        TerrainSpawner spawner = Object.FindObjectOfType<TerrainSpawner>(true);
        if (spawner == null || spawner.corals == null)
            Debug.LogWarning("[CoralCatalogSetup] No TerrainSpawner with corals in the open scene — open Riff.unity. Existing icons are kept.");

        CoralCatalog catalog = LoadOrCreateCatalog();
        Dictionary<CoralType, GameObject> prefabs = PickPrefabPerType(spawner);

        var entries = new List<CoralCatalog.Entry>();
        foreach (CoralType type in System.Enum.GetValues(typeof(CoralType)))
        {
            CoralCatalog.Entry previous = catalog.Find(type);
            var entry = new CoralCatalog.Entry
            {
                coralType = type,
                displayName = previous != null && !string.IsNullOrEmpty(previous.displayName)
                    ? previous.displayName
                    : _displayNames[type],
                icon = previous?.icon,
            };

            if (prefabs.TryGetValue(type, out GameObject prefab))
            {
                Sprite rendered = RenderIcon(prefab, type);
                if (rendered != null) entry.icon = rendered;
            }
            else
            {
                _report.Add($"no prefab for {type}");
            }
            entries.Add(entry);
        }

        catalog.entries = entries.ToArray();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        AssignCatalogToScope(catalog);
        Debug.Log($"[CoralCatalogSetup] {string.Join(", ", _report)}. Save the scene with Ctrl+S.");
    }

    private static CoralCatalog LoadOrCreateCatalog()
    {
        CoralCatalog catalog = AssetDatabase.LoadAssetAtPath<CoralCatalog>(CatalogPath);
        if (catalog != null)
        {
            _report.Add("catalog updated");
            return catalog;
        }

        catalog = ScriptableObject.CreateInstance<CoralCatalog>();
        AssetDatabase.CreateAsset(catalog, CatalogPath);
        _report.Add("catalog created");
        return catalog;
    }

    // CoralTypeResolver maps unknown names to BubbleCoral, so a prefab whose name actually
    // contains the type name wins over a fallback match.
    private static Dictionary<CoralType, GameObject> PickPrefabPerType(TerrainSpawner spawner)
    {
        var result = new Dictionary<CoralType, GameObject>();
        if (spawner == null || spawner.corals == null) return result;

        foreach (GameObject prefab in spawner.corals)
        {
            if (prefab == null) continue;
            CoralType type = CoralTypeResolver.FromPrefabName(prefab.name);
            if (!result.TryGetValue(type, out GameObject current) || (NameMatches(prefab, type) && !NameMatches(current, type)))
                result[type] = prefab;
        }
        return result;
    }

    private static bool NameMatches(GameObject prefab, CoralType type) =>
        prefab.name.Contains(type.ToString().Replace("Coral", ""));

    private static Sprite RenderIcon(GameObject prefab, CoralType type)
    {
        GameObject source = HasMesh(prefab) ? prefab : FindReferencedMeshPrefab(prefab);
        if (source == null)
        {
            _report.Add($"{type}: nothing renderable — assign the icon manually");
            return null;
        }

        Color? tint = source == prefab ? (Color?)null : GrowthColor(prefab);
        Sprite icon = EditorIconRenderer.RenderToSprite(source, $"{IconFolder}/{type}.png", IconResolution, tint);
        _report.Add(source == prefab ? $"icon {type}.png" : $"icon {type}.png (from {source.name})");
        return icon;
    }

    // L-system corals start with an empty mesh and build it at runtime, so the icon is rendered
    // from the building-block prefab their growth component references instead.
    private static GameObject FindReferencedMeshPrefab(GameObject prefab)
    {
        foreach (MonoBehaviour behaviour in prefab.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour == null) continue;
            SerializedProperty property = new SerializedObject(behaviour).GetIterator();
            while (property.NextVisible(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                if (property.objectReferenceValue is GameObject referenced
                    && referenced != prefab
                    && EditorUtility.IsPersistent(referenced)
                    && HasMesh(referenced))
                    return referenced;
            }
        }
        return null;
    }

    // Tree and red coral share the same building-block model; only the growth colour tells them apart.
    private static Color? GrowthColor(GameObject prefab)
    {
        CoralGrowthBase growth = prefab.GetComponentInChildren<CoralGrowthBase>(true);
        return growth != null ? growth.CommonColor : (Color?)null;
    }

    private static bool HasMesh(GameObject prefab)
    {
        foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            if (filter.sharedMesh != null && filter.sharedMesh.vertexCount > 0) return true;
        foreach (SkinnedMeshRenderer skinned in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (skinned.sharedMesh != null) return true;
        return false;
    }

    private static void AssignCatalogToScope(CoralCatalog catalog)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>();
        if (scope == null)
        {
            Debug.LogWarning("[CoralCatalogSetup] No GameLifetimeScope in the open scene — open Riff.unity and run again.");
            return;
        }

        var serializedScope = new SerializedObject(scope);
        serializedScope.FindProperty("_coralCatalog").objectReferenceValue = catalog;
        serializedScope.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scope.gameObject.scene);
        _report.Add("catalog assigned to GameLifetimeScope");
    }
}
