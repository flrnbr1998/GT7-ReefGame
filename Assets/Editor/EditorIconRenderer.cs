using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EditorIconRenderer
{
    private static readonly Vector3 DefaultViewDirection = new Vector3(-1f, -0.6f, 1f).normalized;

    public static Sprite RenderToSprite(GameObject source, string assetPath, int resolution) =>
        RenderToSprite(source, assetPath, resolution, DefaultViewDirection);

    public static Sprite RenderToSprite(GameObject source, string assetPath, int resolution, Vector3 viewDirection)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
        Scene previewScene = EditorSceneManager.NewPreviewScene();
        RenderTexture renderTexture = RenderTexture.GetTemporary(resolution, resolution, 24, RenderTextureFormat.ARGB32);
        RenderTexture previousActive = RenderTexture.active;
        Texture2D texture = null;

        try
        {
            GameObject instance = Object.Instantiate(source);
            SceneManager.MoveGameObjectToScene(instance, previewScene);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            instance.SetActive(true);

            Bounds bounds = CalculateBounds(instance);
            float radius = Mathf.Max(bounds.extents.magnitude, 0.01f);
            viewDirection = viewDirection.normalized;

            var cameraObject = new GameObject("IconCamera");
            SceneManager.MoveGameObjectToScene(cameraObject, previewScene);
            var camera = cameraObject.AddComponent<Camera>();
            // Restricts rendering to the preview scene so nothing from the open scene leaks into the icon.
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
            texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
            texture.Apply();
            File.WriteAllBytes(assetPath, texture.EncodeToPNG());
            camera.targetTexture = null;
        }
        finally
        {
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(renderTexture);
            if (texture != null) Object.DestroyImmediate(texture);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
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
}
