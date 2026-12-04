using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Riff → Setup Decor Corals: craftable decor corals from the coral models of the project.
//   • Sources live in gitignored folders (Assets/Art/CustomModels/, Assets/ThirdParty/soft-coral-set/), so the menu
//     copies each model, its materials and textures into the versioned Assets/Art/DecorCorals/<id>/ (new GUIDs).
//   • One prefab per decor coral: pivot at the bottom centre, normalised size, renderers only, one trigger
//     BoxCollider (decor blocks neither player, camera, animals nor trash, but F can still find it).
//   • Icons → Assets/Sprites/DecorIcons/, catalog → Assets/Settings/DecorCoralCatalog.asset → GameLifetimeScope.
// Idempotent: an existing prefab, icon or catalog entry is kept (names and scale limits may be tuned by hand);
// delete a prefab to have it rebuilt. Not used: Korallen_Element_* and RedCoral (L-system parts), the stone base.
public static class DecorCoralSetup
{
    public const string CatalogPath = "Assets/Settings/DecorCoralCatalog.asset";
    private const string DecorFolder = "Assets/Art/DecorCorals";
    private const string SharedFolder = DecorFolder + "/_Shared";
    private const string IconFolder = "Assets/Sprites/DecorIcons";
    private const string SoftCoralSet = "Assets/ThirdParty/soft-coral-set";
    private const int IconResolution = 256;

    private sealed class Source
    {
        public string id;
        public string displayName;
        // A model (.fbx) or a prefab using meshes of another model (soft-coral-set).
        public string path;
        // Largest side after normalising, in metres (decor scale 1×).
        public float size;
        // Group in the build mode's strip; set on catalog entries whose category is still empty.
        public string category;
    }

    private const string Stony = DecorCoralCatalog.StonyCorals;
    private const string Soft = DecorCoralCatalog.SoftCorals;
    private const string Sponges = DecorCoralCatalog.SpongesAndFans;

    private static readonly Source[] _sources =
    {
        new Source { id = "pilzkoralle", category = Stony, displayName = "Pilzkoralle", size = 0.9f, path = "Assets/Art/CustomModels/Korallen/Pilzkoralle/Pilz_Koralle.fbx" },
        new Source { id = "euphyllia_klein", category = Stony, displayName = "Kleine Euphyllia", size = 0.7f, path = "Assets/Art/CustomModels/Korallen/Euphylia_small/Euphylia_small_new.fbx" },
        new Source { id = "euphyllia_spitze", category = Stony, displayName = "Euphyllia-Spitze", size = 0.9f, path = "Assets/Art/CustomModels/Korallen/Euphylia_tip/Euphylia_tip.fbx" },
        new Source { id = "schwamm_lang", category = Sponges, displayName = "Langer Schwamm", size = 1.5f, path = "Assets/Art/CustomModels/Korallen/Long_Sponge/Long_Sponge.fbx" },
        new Source { id = "schwamm_kurz", category = Sponges, displayName = "Kurzer Schwamm", size = 0.9f, path = "Assets/Art/CustomModels/Korallen/Short_Sponge/Short_sponge.fbx" },
        new Source { id = "seefaecher", category = Sponges, displayName = "Seefächer", size = 1.6f, path = "Assets/Art/CustomModels/Korallen/Seefächer/Seefächer.fbx" },
        new Source { id = "gehirnkoralle", category = Stony, displayName = "Gehirnkoralle", size = 1.0f, path = "Assets/Art/CustomModels/Korallen/gehirnkoralle/gehirnkoralle.fbx" },
        new Source { id = "plattenkoralle", category = Stony, displayName = "Plattenkoralle", size = 1.4f, path = "Assets/Art/CustomModels/Plattenkoralle/Plattenkoralle.fbx" },
        new Source { id = "elfenbeinbusch", category = Stony, displayName = "Elfenbeinbusch", size = 1.2f, path = "Assets/Art/CustomModels/Korallen/Sketchfab/reed-coral/source/coral Ivory Bush.fbx" },
        new Source { id = "weichkoralle_1", category = Soft, displayName = "Weichkoralle I", size = 1.1f, path = SoftCoralSet + "/textures/coral01.prefab" },
        new Source { id = "weichkoralle_2", category = Soft, displayName = "Weichkoralle II", size = 1.2f, path = SoftCoralSet + "/textures/coral10.prefab" },
        new Source { id = "weichkoralle_3", category = Soft, displayName = "Weichkoralle III", size = 1.0f, path = SoftCoralSet + "/textures/coral14.prefab" },
        new Source { id = "weichkoralle_4", category = Soft, displayName = "Weichkoralle IV", size = 1.2f, path = SoftCoralSet + "/textures/coral20.prefab" },
        new Source { id = "weichkoralle_5", category = Soft, displayName = "Weichkoralle V", size = 1.3f, path = SoftCoralSet + "/textures/coral25.prefab" },
        new Source { id = "weichkoralle_6", category = Soft, displayName = "Weichkoralle VI", size = 1.1f, path = SoftCoralSet + "/textures/coral28.prefab" },
    };

    public static IEnumerable<string> DefaultIds
    {
        get { foreach (Source source in _sources) yield return source.id; }
    }

    [MenuItem("Riff/Setup Decor Corals")]
    public static void Setup()
    {
        var report = new List<string>();
        EnsureFolder(DecorFolder);
        EnsureFolder(SharedFolder);
        EnsureFolder(IconFolder);
        EnsureFolder(Path.GetDirectoryName(CatalogPath).Replace('\\', '/'));

        var catalog = AssetDatabase.LoadAssetAtPath<DecorCoralCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<DecorCoralCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            report.Add($"{CatalogPath} created");
        }

        int ready = 0;
        foreach (Source source in _sources)
        {
            GameObject prefab = LoadOrBuildPrefab(source, report);
            if (prefab == null) continue;
            Sprite icon = LoadOrRenderIcon(source, prefab, report);
            Upsert(catalog, source, prefab, icon, report);
            ready++;
        }
        // Entries whose source is missing on this machine still get their category.
        foreach (Source source in _sources) AssignCategory(catalog.Find(source.id), source, report);
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        report.Add(AssignToScope(catalog));
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[DecorCoralSetup] {ready}/{_sources.Length} decor corals ready. Next: Riff → Setup Reef Trade " +
                  "(Riff → Reset Reef Trade Recipes… for the decor recipes), Riff → Setup Inventory Panel, save the scene.\n  " +
                  string.Join("\n  ", report));
    }

    // ── Prefabs ───────────────────────────────────────────────────────────────

    private static GameObject LoadOrBuildPrefab(Source source, List<string> report)
    {
        string folder = $"{DecorFolder}/{source.id}";
        string prefabPath = $"{folder}/{source.id}.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (existing != null) return existing;

        var original = AssetDatabase.LoadAssetAtPath<GameObject>(source.path);
        if (original == null)
        {
            report.Add($"{source.id}: source {source.path} missing (gitignored folder not on this machine?) — skipped");
            return null;
        }
        EnsureFolder(folder);

        GameObject model = CopyModel(source, original, folder, report);
        if (model == null) return null;

        var root = new GameObject(source.id);
        try
        {
            model.transform.SetParent(root.transform, false);
            StripToRenderers(model);
            if (!DecorGardenView.TryVisibleBounds(root, out Bounds bounds) || bounds.size.sqrMagnitude < 1e-8f)
            {
                report.Add($"{source.id}: no visible mesh in {source.path} — skipped");
                return null;
            }

            float largest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            model.transform.localScale *= source.size / largest;
            DecorGardenView.TryVisibleBounds(root, out bounds);
            model.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            DecorGardenView.TryVisibleBounds(root, out bounds);
            var box = root.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = bounds.center;
            box.size = bounds.size;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            report.Add($"{prefabPath} built from {source.path}");
            return prefab;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // A copy of the source's meshes and materials that only references assets under Assets/Art/DecorCorals.
    private static GameObject CopyModel(Source source, GameObject original, string folder, List<string> report)
    {
        bool isPrefab = source.path.EndsWith(".prefab");
        var meshMap = new Dictionary<Mesh, Mesh>();
        var materialMap = new Dictionary<Material, Material>();

        GameObject instance = Object.Instantiate(original);
        instance.name = "Model";
        instance.transform.SetPositionAndRotation(Vector3.zero, isPrefab ? Quaternion.identity : original.transform.rotation);

        foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>(true))
            filter.sharedMesh = CopiedMesh(filter.sharedMesh, isPrefab ? SharedFolder : folder, meshMap, report);
        foreach (SkinnedMeshRenderer skinned in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            skinned.sharedMesh = CopiedMesh(skinned.sharedMesh, isPrefab ? SharedFolder : folder, meshMap, report);
        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                materials[i] = CopiedMaterial(materials[i], folder, materialMap);
            renderer.sharedMaterials = materials;
        }
        return instance;
    }

    // The mesh's model file is copied once (with its import settings) and the mesh of the same name used from the copy.
    private static Mesh CopiedMesh(Mesh mesh, string folder, Dictionary<Mesh, Mesh> map, List<string> report)
    {
        if (mesh == null) return null;
        if (map.TryGetValue(mesh, out Mesh copied)) return copied;
        string sourcePath = AssetDatabase.GetAssetPath(mesh);
        if (string.IsNullOrEmpty(sourcePath) || sourcePath.StartsWith(DecorFolder)) return map[mesh] = mesh;

        string targetPath = $"{folder}/{Path.GetFileName(sourcePath)}";
        if (AssetDatabase.LoadMainAssetAtPath(targetPath) == null && !AssetDatabase.CopyAsset(sourcePath, targetPath))
        {
            report.Add($"could not copy {sourcePath} — the prefab keeps referencing the original");
            return map[mesh] = mesh;
        }
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(targetPath))
            if (asset is Mesh candidate && candidate.name == mesh.name) return map[mesh] = candidate;
        report.Add($"mesh {mesh.name} not found in {targetPath} — the prefab keeps referencing the original");
        return map[mesh] = mesh;
    }

    private static Material CopiedMaterial(Material material, string folder, Dictionary<Material, Material> map)
    {
        if (material == null) return null;
        if (map.TryGetValue(material, out Material copied)) return copied;
        string sourcePath = AssetDatabase.GetAssetPath(material);
        if (!string.IsNullOrEmpty(sourcePath) && sourcePath.StartsWith(DecorFolder)) return map[material] = material;

        string materialFolder = folder + "/Materials";
        EnsureFolder(materialFolder);
        string targetPath = $"{materialFolder}/{Sanitize(material.name)}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(targetPath);
        if (existing != null) return map[material] = existing;

        var copy = new Material(material) { name = material.name };
        foreach (string property in material.GetTexturePropertyNames())
        {
            Texture texture = material.GetTexture(property);
            if (texture != null) copy.SetTexture(property, CopiedTexture(texture, folder + "/Textures"));
        }
        AssetDatabase.CreateAsset(copy, targetPath);
        return map[material] = copy;
    }

    private static Texture CopiedTexture(Texture texture, string folder)
    {
        string sourcePath = AssetDatabase.GetAssetPath(texture);
        if (string.IsNullOrEmpty(sourcePath) || sourcePath.StartsWith(DecorFolder) || !File.Exists(sourcePath)) return texture;
        EnsureFolder(folder);
        string targetPath = $"{folder}/{Path.GetFileName(sourcePath)}";
        if (AssetDatabase.LoadMainAssetAtPath(targetPath) == null && !AssetDatabase.CopyAsset(sourcePath, targetPath)) return texture;
        return AssetDatabase.LoadAssetAtPath<Texture>(targetPath) ?? texture;
    }

    // Decor is pure look: no scripts, colliders, bodies, lights or particles from the source.
    private static void StripToRenderers(GameObject model)
    {
        foreach (Component component in model.GetComponentsInChildren<Component>(true))
        {
            if (component == null || component is Transform || component is MeshFilter ||
                component is MeshRenderer || component is SkinnedMeshRenderer) continue;
            Object.DestroyImmediate(component);
        }
    }

    // ── Icons + catalog ───────────────────────────────────────────────────────

    private static Sprite LoadOrRenderIcon(Source source, GameObject prefab, List<string> report)
    {
        string iconPath = $"{IconFolder}/Decor_{source.id}.png";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
        if (existing != null) return existing;
        Sprite icon = EditorIconRenderer.RenderToSprite(prefab, iconPath, IconResolution);
        report.Add(icon != null ? $"{iconPath} rendered" : $"{iconPath} could not be rendered");
        return icon;
    }

    private static void Upsert(DecorCoralCatalog catalog, Source source, GameObject prefab, Sprite icon, List<string> report)
    {
        if (catalog.entries == null) catalog.entries = new List<DecorCoralCatalog.Entry>();
        DecorCoralCatalog.Entry entry = catalog.Find(source.id);
        if (entry == null)
        {
            entry = new DecorCoralCatalog.Entry { id = source.id, displayName = source.displayName };
            catalog.entries.Add(entry);
            report.Add($"catalog: {source.id} added");
        }
        if (string.IsNullOrEmpty(entry.displayName)) entry.displayName = source.displayName;
        AssignCategory(entry, source, report);
        entry.prefab = prefab;
        if (entry.icon == null) entry.icon = icon;
        if (Mathf.Approximately(entry.maxScale, DecorPlacementMath.LegacyMaxScale))
        {
            entry.maxScale = DecorPlacementMath.DefaultMaxScale;
            report.Add($"catalog: {source.id} max size {DecorPlacementMath.LegacyMaxScale}× → {DecorPlacementMath.DefaultMaxScale}×");
        }
    }

    private static void AssignCategory(DecorCoralCatalog.Entry entry, Source source, List<string> report)
    {
        if (entry == null || !string.IsNullOrWhiteSpace(entry.category) || string.IsNullOrEmpty(source.category)) return;
        entry.category = source.category;
        report.Add($"catalog: {source.id} → category {source.category}");
    }

    private static string AssignToScope(DecorCoralCatalog catalog)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        if (scope == null) return "no GameLifetimeScope in the scene — catalog not assigned (open Riff.unity)";
        var serialized = new SerializedObject(scope);
        serialized.FindProperty("_decorCatalog").objectReferenceValue = catalog;
        serialized.ApplyModifiedProperties();
        return "catalog assigned to GameLifetimeScope._decorCatalog";
    }

    private static string Sanitize(string name)
    {
        foreach (char invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
        return string.IsNullOrWhiteSpace(name) ? "Material" : name;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
