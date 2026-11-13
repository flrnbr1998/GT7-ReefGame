using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TrashCollectionSetup
{
    private const string IconFolder = "Assets/Sprites/TrashIcons";
    private const string CatalogPath = "Assets/Settings/TrashCatalog.asset";
    private const string PanelName = "TrashCollectionPanel";
    private const int IconResolution = 256;

    private static readonly (string trashId, string displayName, string prefabPath)[] _trashTypes =
    {
        ("becher", "Becher", "Assets/Prefabs/Trash/becher.prefab"),
        ("strohhalm", "Strohhalm", "Assets/Prefabs/Trash/strohhalm.prefab"),
        ("random", "Sonstiger Müll", "Assets/Prefabs/Trash/random.prefab"),
    };

    private static readonly List<string> _report = new List<string>();

    [MenuItem("Riff/Setup Trash Collection")]
    public static void Setup()
    {
        _report.Clear();
        Directory.CreateDirectory(IconFolder);
        Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
        AssetDatabase.Refresh();

        var entries = new List<TrashCatalog.Entry>();
        foreach ((string trashId, string displayName, string prefabPath) in _trashTypes)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[TrashCollectionSetup] Prefab not found: {prefabPath}");
                continue;
            }

            AssignTrashId(prefab, trashId);
            entries.Add(new TrashCatalog.Entry
            {
                trashId = trashId,
                displayName = displayName,
                icon = RenderIcon(prefab, trashId),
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

        Debug.Log($"[TrashCollectionSetup] {string.Join(", ", _report)}. Save the scene with Ctrl+S.");
    }

    private static void AssignTrashId(GameObject prefab, string trashId)
    {
        TrashPickupHandler handler = prefab.GetComponentInChildren<TrashPickupHandler>(true);
        if (handler == null)
        {
            Debug.LogWarning($"[TrashCollectionSetup] {prefab.name} has no TrashPickupHandler — trashId not set.");
            return;
        }

        var serializedHandler = new SerializedObject(handler);
        serializedHandler.FindProperty("_trashId").stringValue = trashId;
        serializedHandler.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SavePrefabAsset(prefab);
        _report.Add($"{prefab.name} → trashId '{trashId}'");
    }

    private static Sprite RenderIcon(GameObject prefab, string trashId)
    {
        string path = $"{IconFolder}/{trashId}.png";
        Scene previewScene = EditorSceneManager.NewPreviewScene();
        RenderTexture renderTexture = RenderTexture.GetTemporary(IconResolution, IconResolution, 24, RenderTextureFormat.ARGB32);
        RenderTexture previousActive = RenderTexture.active;
        Texture2D texture = null;

        try
        {
            GameObject instance = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(instance, previewScene);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            Bounds bounds = CalculateBounds(instance);
            float radius = Mathf.Max(bounds.extents.magnitude, 0.01f);
            Vector3 viewDirection = new Vector3(-1f, -0.6f, 1f).normalized;

            var cameraObject = new GameObject("IconCamera");
            SceneManager.MoveGameObjectToScene(cameraObject, previewScene);
            var camera = cameraObject.AddComponent<Camera>();
            // Restricts rendering to the preview scene so nothing from Riff.unity leaks into the icon.
            camera.scene = previewScene;
            camera.cameraType = CameraType.Preview;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camera.orthographic = true;
            camera.orthographicSize = radius * 1.1f;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = radius * 4f + 1f;
            camera.transform.position = bounds.center - viewDirection * (radius * 2f + 0.5f);
            camera.transform.rotation = Quaternion.LookRotation(viewDirection, Vector3.up);
            camera.targetTexture = renderTexture;

            AddLight(previewScene, camera.transform.rotation, 1.2f);
            AddLight(previewScene, Quaternion.Euler(-30f, 160f, 0f), 0.5f);

            camera.Render();

            RenderTexture.active = renderTexture;
            texture = new Texture2D(IconResolution, IconResolution, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, IconResolution, IconResolution), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            camera.targetTexture = null;
        }
        finally
        {
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(renderTexture);
            if (texture != null) Object.DestroyImmediate(texture);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();

        _report.Add($"icon {trashId}.png");
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Bounds CalculateBounds(GameObject instance)
    {
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(instance.transform.position, Vector3.one);

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers)
            bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    private static void AddLight(Scene scene, Quaternion rotation, float intensity)
    {
        var lightObject = new GameObject("IconLight");
        SceneManager.MoveGameObjectToScene(lightObject, scene);
        lightObject.transform.rotation = rotation;
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = intensity;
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
