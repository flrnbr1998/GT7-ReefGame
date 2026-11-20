using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EditorIconRenderer
{
    private static readonly Vector3 DefaultViewDirection = new Vector3(-1f, -0.6f, 1f).normalized;
    private const int Supersample = 2;
    private const float Margin = 0.08f;

    public static Sprite RenderToSprite(GameObject source, string assetPath, int resolution) =>
        RenderToSprite(source, assetPath, resolution, DefaultViewDirection);

    public static Sprite RenderToSprite(GameObject source, string assetPath, int resolution, Vector3 viewDirection) =>
        RenderToSprite(source, assetPath, resolution, viewDirection, null);

    public static Sprite RenderToSprite(GameObject source, string assetPath, int resolution, Color? tint) =>
        RenderToSprite(source, assetPath, resolution, DefaultViewDirection, tint);

    public static Sprite RenderToSprite(GameObject source, string assetPath, int resolution, Vector3 viewDirection, Color? tint)
    {
        var tintedMaterials = new List<Material>();
        Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
        Scene previewScene = EditorSceneManager.NewPreviewScene();
        int renderSize = resolution * Supersample;
        RenderTexture renderTexture = RenderTexture.GetTemporary(renderSize, renderSize, 24, RenderTextureFormat.ARGB32);
        RenderTexture previousActive = RenderTexture.active;
        Texture2D rendered = null;
        Texture2D icon = null;

        try
        {
            GameObject instance = Object.Instantiate(source);
            SceneManager.MoveGameObjectToScene(instance, previewScene);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            instance.SetActive(true);
            HideNonMeshParts(instance);
            if (tint.HasValue) Tint(instance, tint.Value, tintedMaterials);

            Bounds bounds = CalculateMeshBounds(instance);
            float radius = Mathf.Max(bounds.extents.magnitude, 0.01f);
            viewDirection = viewDirection.normalized;
            Quaternion rotation = Quaternion.LookRotation(viewDirection, Vector3.up);
            Rect projected = ProjectBounds(bounds, rotation);

            var cameraObject = new GameObject("IconCamera");
            SceneManager.MoveGameObjectToScene(cameraObject, previewScene);
            var camera = cameraObject.AddComponent<Camera>();
            // Restricts rendering to the preview scene so nothing from the open scene leaks into the icon.
            camera.scene = previewScene;
            camera.cameraType = CameraType.Preview;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(projected.width, projected.height) * 0.5f * 1.05f + 0.001f;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = radius * 4f + 1f;
            Vector3 framedCenter = bounds.center + rotation * new Vector3(projected.center.x, projected.center.y, 0f);
            camera.transform.position = framedCenter - viewDirection * (radius * 2f + 0.5f);
            camera.transform.rotation = rotation;
            camera.targetTexture = renderTexture;

            AddLight(previewScene, rotation, 1.2f);
            AddLight(previewScene, Quaternion.Euler(-30f, 160f, 0f), 0.5f);

            camera.Render();

            RenderTexture.active = renderTexture;
            rendered = new Texture2D(renderSize, renderSize, TextureFormat.RGBA32, false);
            rendered.ReadPixels(new Rect(0, 0, renderSize, renderSize), 0, 0);
            rendered.Apply();
            camera.targetTexture = null;

            // The bounds box is still loose for thin or diagonal shapes; the final crop uses the rendered pixels.
            Color32[] pixels = rendered.GetPixels32();
            Rect crop = IconFraming.TryFindAlphaBounds(pixels, renderSize, renderSize, IconFraming.DefaultAlphaThreshold, out RectInt content)
                ? IconFraming.SquareAround(content, Margin)
                : new Rect(0f, 0f, renderSize, renderSize);

            icon = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
            icon.SetPixels32(IconFraming.Resample(pixels, renderSize, renderSize, crop, resolution));
            icon.Apply();
            File.WriteAllBytes(assetPath, icon.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(renderTexture);
            if (rendered != null) Object.DestroyImmediate(rendered);
            if (icon != null) Object.DestroyImmediate(icon);
            foreach (Material material in tintedMaterials) Object.DestroyImmediate(material);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        // Shown at 30–64 px; without mips the downscaled sprite shimmers and loses thin parts.
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    // Trash prefabs carry particle systems (and corals point lights) whose bounds dwarf the object
    // and whose glow washes it out; only real meshes belong in the icon.
    private static void HideNonMeshParts(GameObject instance)
    {
        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            if (!IsVisibleMesh(renderer)) renderer.enabled = false;
        foreach (Light light in instance.GetComponentsInChildren<Light>(true))
            light.enabled = false;
    }

    // Copies, so the prefab's shared materials stay untouched.
    private static void Tint(GameObject instance, Color tint, List<Material> created)
    {
        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled) continue;
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null) continue;
                var copy = new Material(materials[i]) { color = tint };
                created.Add(copy);
                materials[i] = copy;
            }
            renderer.sharedMaterials = materials;
        }
    }

    private static bool IsVisibleMesh(Renderer renderer)
    {
        if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) return false;
        if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh != null && skinned.sharedMesh.vertexCount > 0;
        if (!(renderer is MeshRenderer)) return false;
        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        return filter != null && filter.sharedMesh != null && filter.sharedMesh.vertexCount > 0;
    }

    private static Bounds CalculateMeshBounds(GameObject instance)
    {
        bool found = false;
        var bounds = new Bounds(instance.transform.position, Vector3.one);
        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
        {
            if (!IsVisibleMesh(renderer)) continue;
            if (found) bounds.Encapsulate(renderer.bounds);
            else bounds = renderer.bounds;
            found = true;
        }
        return bounds;
    }

    // Extent of the bounds box on the camera plane, relative to bounds.center.
    private static Rect ProjectBounds(Bounds bounds, Quaternion rotation)
    {
        Vector3 right = rotation * Vector3.right;
        Vector3 up = rotation * Vector3.up;
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3(
                (i & 1) == 0 ? -bounds.extents.x : bounds.extents.x,
                (i & 2) == 0 ? -bounds.extents.y : bounds.extents.y,
                (i & 4) == 0 ? -bounds.extents.z : bounds.extents.z);
            float x = Vector3.Dot(corner, right);
            float y = Vector3.Dot(corner, up);
            minX = Mathf.Min(minX, x);
            maxX = Mathf.Max(maxX, x);
            minY = Mathf.Min(minY, y);
            maxY = Mathf.Max(maxY, y);
        }
        return Rect.MinMaxRect(minX, minY, maxX, maxY);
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
}
