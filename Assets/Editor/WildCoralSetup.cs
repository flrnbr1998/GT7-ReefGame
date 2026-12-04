using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class WildCoralSetup
{
    private const string Folder = "Assets/Art/Corals/RandomCoral";
    private const string MaterialPath = Folder + "/WildCoral.mat";
    private const string PreviewPath = Folder + "/WildCoralPreview.asset";
    private const string PrefabPath = Folder + "/RandomCoral.prefab";
    private const string ShaderPath = "Assets/Shaders/Corals/WildCoral.shader";
    private const int PreviewSeed = 1234;

    [MenuItem("Riff/Setup Wild Coral")]
    public static void Setup()
    {
        if (!ProceduralCoralPreview.TryLoadShader(ShaderPath, "WildCoralSetup", out Shader shader)) return;

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else if (material.shader != shader)
        {
            material.shader = shader;
            EditorUtility.SetDirty(material);
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var growth = root.GetComponent<WildCoralGrowth>();
            if (growth == null)
            {
                Debug.LogError("[WildCoralSetup] RandomCoral.prefab trägt kein WildCoralGrowth (Script-GUID prüfen). Nichts geändert.");
                return;
            }

            Mesh preview = BuildPreview(growth.Shape);

            root.GetComponent<MeshFilter>().sharedMesh = preview;
            root.GetComponent<MeshRenderer>().sharedMaterial = material;
            var box = root.GetComponent<BoxCollider>();
            if (box != null)
            {
                box.center = preview.bounds.center;
                box.size = preview.bounds.size;
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        CoralSurfaceTextureSetup.ApplyTo(material, "Wild");
        AssetDatabase.SaveAssets();
        Debug.Log("[WildCoralSetup] Fertig. Danach Riff → Setup Coral Catalog (Icon neu) und Szene speichern.");
    }

    private static Mesh BuildPreview(WildCoralShape shape)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        WildCoralMesh.Build(WildCoralSkeleton.Generate(shape, PreviewSeed), shape, 1f, vertices, normals, triangles);

        return ProceduralCoralPreview.WriteMesh(PreviewPath, "WildCoralPreview", vertices, normals, null, triangles);
    }
}
