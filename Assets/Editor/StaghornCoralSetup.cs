using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class StaghornCoralSetup
{
    private const string Folder = "Assets/Art/Corals/Stackhorn";
    private const string MaterialPath = Folder + "/StaghornCoral.mat";
    private const string PreviewPath = Folder + "/StaghornCoralPreview.asset";
    private const string PrefabPath = Folder + "/StackhornCoralObject.prefab";
    private const string ShaderPath = "Assets/Shaders/Corals/StaghornCoral.shader";
    private const int PreviewSeed = 1234;

    [MenuItem("Riff/Setup Staghorn Coral")]
    public static void Setup()
    {
        if (!ProceduralCoralPreview.TryLoadShader(ShaderPath, "StaghornCoralSetup", out Shader shader)) return;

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
            var growth = root.GetComponent<StaghornCoralGrowth>();
            if (growth == null)
            {
                Debug.LogError("[StaghornCoralSetup] StackhornCoralObject.prefab trägt kein StaghornCoralGrowth (Script-GUID prüfen). Nichts geändert.");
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

        CoralSurfaceTextureSetup.ApplyTo(material, "Staghorn");
        AssetDatabase.SaveAssets();
        Debug.Log("[StaghornCoralSetup] Fertig. Danach Riff → Setup Coral Catalog (Icon neu) und Szene speichern.");
    }

    private static Mesh BuildPreview(StaghornCoralShape shape)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Color>();
        var triangles = new List<int>();
        StaghornMesh.Build(StaghornSkeleton.Generate(shape, PreviewSeed), shape, 1f, vertices, normals, colors, triangles);

        return ProceduralCoralPreview.WriteMesh(PreviewPath, "StaghornCoralPreview", vertices, normals, colors, triangles);
    }
}
