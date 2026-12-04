using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class BubbleCoralSetup
{
    private const string Folder = "Assets/Art/Corals/BubbleCoral";
    private const string MaterialPath = Folder + "/BubbleCoral.mat";
    private const string PreviewPath = Folder + "/BubbleCoralPreview.asset";
    private const string PrefabPath = Folder + "/BubbleCoralPrefab.prefab";
    private const string ShaderPath = "Assets/Shaders/Corals/BubbleCoral.shader";
    private const int PreviewSeed = 1234;

    [MenuItem("Riff/Setup Bubble Coral")]
    public static void Setup()
    {
        if (!ProceduralCoralPreview.TryLoadShader(ShaderPath, "BubbleCoralSetup", out Shader shader)) return;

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
            var growth = root.GetComponent<BubbleCoralGrowth>();
            if (growth == null)
            {
                Debug.LogError("[BubbleCoralSetup] BubbleCoralPrefab.prefab trägt kein BubbleCoralGrowth (Script-GUID prüfen). Nichts geändert.");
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

        AssetDatabase.SaveAssets();
        Debug.Log("[BubbleCoralSetup] Fertig. Danach Riff → Setup Coral Catalog (Icon neu) und Szene speichern.");
    }

    private static Mesh BuildPreview(BubbleCoralShape shape)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Color>();
        var triangles = new List<int>();
        BubbleCoralMesh.Build(BubbleCoralLayout.Generate(shape, PreviewSeed), shape, 1f, vertices, normals, colors, triangles);

        return ProceduralCoralPreview.WriteMesh(PreviewPath, "BubbleCoralPreview", vertices, normals, colors, triangles);
    }
}
