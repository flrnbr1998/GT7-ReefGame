using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class TrashCollectionSetup
{
    private const string IconFolder = "Assets/Sprites/TrashIcons";
    private const string CatalogPath = "Assets/Settings/TrashCatalog.asset";
    private const string PanelName = "TrashCollectionPanel";
    private const int IconResolution = 256;

    private const string Barrels = "Assets/ThirdParty/Barrels";
    private const string Barrier = "Assets/ThirdParty/Concrete Barrier";
    private const string Chairs = "Assets/ThirdParty/SpaceZeta_PlasticChairTableSet/Prefabs";

    // The first prefab of each type is rendered as its icon.
    private static readonly (string trashId, string displayName, string[] prefabPaths)[] _trashTypes =
    {
        ("becher", "Becher", new[] { "Assets/Prefabs/Trash/becher.prefab" }),
        ("strohhalm", "Strohhalm", new[] { "Assets/Prefabs/Trash/strohhalm.prefab" }),
        ("random", "Sonstiger Müll", new[] { "Assets/Prefabs/Trash/random.prefab" }),
        ("fass", "Fass", new[]
        {
            $"{Barrels}/Set_2/Prefabs/2048/Dirt/Barrel_05.prefab",
            $"{Barrels}/Set_2/Prefabs/2048/Dirt/Barrel_06.prefab",
            $"{Barrels}/Set_2/Prefabs/2048/Dirt/Barrel_07.prefab",
            $"{Barrels}/Set_2/Prefabs/2048/Dirt/Barrel_08.prefab",
            $"{Barrels}/Set_1/Prefabs/1024/Dirt/Barrel_01.prefab",
            $"{Barrels}/Set_1/Prefabs/1024/Dirt/Barrel_02.prefab",
            $"{Barrels}/Set_1/Prefabs/1024/Dirt/Barrel_04.prefab",
        }),
        ("absperrung", "Absperrung", new[] { $"{Barrier}/barrier_plastic.prefab" }),
        ("pylon", "Pylon", new[] { $"{Barrier}/big_cone.prefab" }),
        ("stuhl", "Stuhl", new[]
        {
            $"{Chairs}/Old/ChairBlue.prefab",
            $"{Chairs}/Old/ChairRed.prefab",
            $"{Chairs}/Old/ChairWhite.prefab",
            $"{Chairs}/Clean/ChairBlue.prefab",
        }),
        ("tisch", "Tisch", new[]
        {
            $"{Chairs}/Old/TableBlue.prefab",
            $"{Chairs}/Old/TableRed.prefab",
            $"{Chairs}/Old/TableWhite.prefab",
        }),
    };

    // Picking these up as trash was never intended: corals got the handler with the old
    // DestroyObject migration, the buildings are only referenced by the disabled spawner in
    // the unused Player.prefab. TrashHighlight only acts through TrashPickupHandler, so it goes too.
    private static readonly string[] _notTrashPrefabs =
    {
        "Assets/Art/Corals/BubbleCoral/BubbleCoralPrefab.prefab",
        "Assets/Art/Corals/RandomCoral/CoralSeed.prefab",
        "Assets/Art/Corals/RandomCoral/RandomCoral.prefab",
        "Assets/Art/Corals/Stackhorn/StackhornCoralObject.prefab",
        "Assets/Art/Corals/TreeCoral/TreeCoralObject.prefab",
        "Assets/Art/CustomModels/Korallen_Element_NEW/RedCoral.prefab",
        "Assets/ThirdParty/russian_buildings/prefabs/buildings/rus_build_2et_01.prefab",
        "Assets/ThirdParty/russian_buildings/prefabs/buildings/rus_build_5et_04.prefab",
    };

    private static readonly List<string> _report = new List<string>();

    [MenuItem("Riff/Setup Trash Collection")]
    public static void Setup()
    {
        _report.Clear();
        Directory.CreateDirectory(IconFolder);
        Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
        AssetDatabase.Refresh();

        foreach (string prefabPath in _notTrashPrefabs)
            RemoveTrashComponents(prefabPath);
        RemoveTrashComponentsFromSceneInstances();

        var entries = new List<TrashCatalog.Entry>();
        foreach ((string trashId, string displayName, string[] prefabPaths) in _trashTypes)
        {
            GameObject iconPrefab = null;
            foreach (string prefabPath in prefabPaths)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null)
                {
                    Debug.LogWarning($"[TrashCollectionSetup] Prefab not found: {prefabPath}");
                    continue;
                }

                AssignTrashId(prefab, trashId);
                if (iconPrefab == null) iconPrefab = prefab;
            }
            if (iconPrefab == null) continue;

            entries.Add(new TrashCatalog.Entry
            {
                trashId = trashId,
                displayName = displayName,
                icon = RenderIcon(iconPrefab, trashId),
            });
        }

        TrashCatalog catalog = AssetDatabase.LoadAssetAtPath<TrashCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<TrashCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            _report.Add("catalog created");
        }
        else
        {
            _report.Add("catalog updated");
        }
        catalog.entries = entries.ToArray();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        AssignCatalogToScope(catalog);
        SetupPanel();
        WarnAboutUnidentifiedSpawnedTrash(catalog);

        Debug.Log($"[TrashCollectionSetup] {string.Join(", ", _report)}. Save the scene with Ctrl+S.");
    }

    private static void AssignTrashId(GameObject prefab, string trashId)
    {
        TrashPickupHandler[] handlers = prefab.GetComponentsInChildren<TrashPickupHandler>(true);
        if (handlers.Length == 0)
        {
            Debug.LogWarning($"[TrashCollectionSetup] {prefab.name} has no TrashPickupHandler — trashId not set.");
            return;
        }

        bool changed = false;
        foreach (TrashPickupHandler handler in handlers)
        {
            var serializedHandler = new SerializedObject(handler);
            SerializedProperty idProperty = serializedHandler.FindProperty("_trashId");
            if (idProperty.stringValue == trashId) continue;
            idProperty.stringValue = trashId;
            serializedHandler.ApplyModifiedPropertiesWithoutUndo();
            changed = true;
        }
        if (!changed) return;

        PrefabUtility.SavePrefabAsset(prefab);
        _report.Add($"{prefab.name} → trashId '{trashId}'");
    }

    private static void RemoveTrashComponents(string prefabPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogWarning($"[TrashCollectionSetup] Prefab not found: {prefabPath}");
            return;
        }
        if (prefab.GetComponentsInChildren<TrashPickupHandler>(true).Length == 0
            && prefab.GetComponentsInChildren<TrashHighlight>(true).Length == 0) return;

        using (var scope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
        {
            foreach (TrashPickupHandler handler in scope.prefabContentsRoot.GetComponentsInChildren<TrashPickupHandler>(true))
                Object.DestroyImmediate(handler);
            foreach (TrashHighlight highlight in scope.prefabContentsRoot.GetComponentsInChildren<TrashHighlight>(true))
                Object.DestroyImmediate(highlight);
        }
        _report.Add($"{prefab.name}: TrashPickupHandler removed");
    }

    // Catches handlers added as instance overrides in the scene, which the prefab edit above does not reach.
    private static void RemoveTrashComponentsFromSceneInstances()
    {
        var notTrash = new HashSet<string>(_notTrashPrefabs);
        foreach (TrashPickupHandler handler in Object.FindObjectsOfType<TrashPickupHandler>(true))
        {
            string sourcePath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(handler.gameObject);
            if (!notTrash.Contains(sourcePath) || !PrefabUtility.IsAddedComponentOverride(handler)) continue;

            GameObject owner = handler.gameObject;
            TrashHighlight highlight = owner.GetComponent<TrashHighlight>();
            if (highlight != null) Undo.DestroyObjectImmediate(highlight);
            Undo.DestroyObjectImmediate(handler);
            EditorSceneManager.MarkSceneDirty(owner.scene);
            _report.Add($"scene instance {owner.name}: TrashPickupHandler removed");
        }
    }

    private static void WarnAboutUnidentifiedSpawnedTrash(TrashCatalog catalog)
    {
        foreach (TrashSpawnerScript spawner in Object.FindObjectsOfType<TrashSpawnerScript>(true))
        {
            if (spawner.objectsToSpawn == null) continue;
            foreach (GameObject spawned in spawner.objectsToSpawn)
            {
                if (spawned == null) continue;
                foreach (TrashPickupHandler handler in spawned.GetComponentsInChildren<TrashPickupHandler>(true))
                {
                    string trashId = new SerializedObject(handler).FindProperty("_trashId").stringValue;
                    if (string.IsNullOrWhiteSpace(trashId))
                        Debug.LogWarning($"[TrashCollectionSetup] Spawned prefab {spawned.name} still has an empty trashId.", spawned);
                    else if (catalog.Find(trashId) == null)
                        Debug.LogWarning($"[TrashCollectionSetup] Spawned prefab {spawned.name} has trashId '{trashId}' with no TrashCatalog entry.", spawned);
                }
            }
        }
    }

    private static Sprite RenderIcon(GameObject prefab, string trashId)
    {
        Sprite icon = EditorIconRenderer.RenderToSprite(prefab, $"{IconFolder}/{trashId}.png", IconResolution);
        _report.Add($"icon {trashId}.png");
        return icon;
    }

    private static void AssignCatalogToScope(TrashCatalog catalog)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>();
        if (scope == null)
        {
            Debug.LogWarning("[TrashCollectionSetup] No GameLifetimeScope in the open scene — open Riff.unity and run again.");
            return;
        }

        var serializedScope = new SerializedObject(scope);
        serializedScope.FindProperty("_trashCatalog").objectReferenceValue = catalog;
        serializedScope.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scope.gameObject.scene);
        _report.Add("catalog assigned to GameLifetimeScope");
    }

    private static void SetupPanel()
    {
        TrashCollectionPanel panel = Object.FindObjectOfType<TrashCollectionPanel>(true);
        if (panel == null)
        {
            Canvas canvas = FindHudCanvas();
            var panelObject = new GameObject(PanelName, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(panelObject, "Create Trash Collection Panel");
            panelObject.transform.SetParent(canvas.transform, false);

            var rect = (RectTransform)panelObject.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(20f, 20f);

            var background = panelObject.AddComponent<Image>();
            background.color = new Color(0f, 0f, 0f, 0.4f);
            background.raycastTarget = false;

            var layout = panelObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 8, 8);
            layout.spacing = 18f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var fitter = panelObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            panel = panelObject.AddComponent<TrashCollectionPanel>();
            _report.Add("panel created");
        }
        else
        {
            _report.Add("panel reused");
        }

        var serializedPanel = new SerializedObject(panel);
        serializedPanel.FindProperty("_entryParent").objectReferenceValue = panel.transform;
        serializedPanel.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
    }

    private static Canvas FindHudCanvas()
    {
        HUDController hud = Object.FindObjectOfType<HUDController>();
        if (hud != null)
        {
            Canvas hudCanvas = hud.GetComponentInParent<Canvas>();
            if (hudCanvas == null) hudCanvas = hud.GetComponentInChildren<Canvas>();
            if (hudCanvas != null) return hudCanvas.rootCanvas;
        }

        foreach (Canvas candidate in Object.FindObjectsOfType<Canvas>())
            if (candidate.renderMode != RenderMode.WorldSpace) return candidate.rootCanvas;

        var canvasObject = new GameObject("TrashCollectionCanvas");
        Undo.RegisterCreatedObjectUndo(canvasObject, "Create Trash Collection Canvas");
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasObject.AddComponent<CanvasScaler>();
        _report.Add("canvas created");
        return canvas;
    }
}
