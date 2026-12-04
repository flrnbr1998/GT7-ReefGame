using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class TableCoralSetup
{
    private const string Folder = "Assets/Art/Corals/TreeCoral";
    private const string MaterialPath = Folder + "/TableCoral.mat";
    private const string PreviewPath = Folder + "/TableCoralPreview.asset";
    private const string PrefabPath = Folder + "/TreeCoralObject.prefab";
    private const string ShaderPath = "Assets/Shaders/Corals/TableCoral.shader";
    private const int PreviewSeed = 1234;

    [MenuItem("Riff/Setup Table Coral")]
    public static void Setup()
    {
        if (!ProceduralCoralPreview.TryLoadShader(ShaderPath, "TableCoralSetup", out Shader shader)) return;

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
            var growth = root.GetComponent<TableCoralGrowth>();
            if (growth == null)
            {
                Debug.LogError("[TableCoralSetup] TreeCoralObject.prefab trägt kein TableCoralGrowth (Script-GUID prüfen). Nichts geändert.");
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
        Debug.Log("[TableCoralSetup] Fertig. Danach Riff → Setup Coral Catalog (Icon + Name „Tischkoralle“) und Szene speichern.");
    }

    private static Mesh BuildPreview(TableCoralShape shape)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Color>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        TableCoralMesh.Build(TableCoralLayout.Generate(shape, PreviewSeed), shape, 1f, vertices, normals, colors, uvs, triangles);

        return ProceduralCoralPreview.WriteMesh(PreviewPath, "TableCoralPreview", vertices, normals, colors, triangles, uvs);
    }
}
