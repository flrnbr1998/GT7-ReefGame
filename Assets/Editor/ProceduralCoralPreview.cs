using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Shared by the Setup Wild / Bubble / Staghorn Coral setup menus.
internal static class ProceduralCoralPreview
{
    // Writes into the existing asset (GUID stays), so prefab references survive a re-run.
    internal static Mesh WriteMesh(string path, string name, List<Vector3> vertices, List<Vector3> normals,
        List<Color> colors, List<int> triangles, List<Vector2> uvs = null)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh { name = name };
        mesh.Clear();
        if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        var tangents = new List<Vector4>();
        ProceduralCoralMath.Tangents(normals, tangents);
        mesh.SetTangents(tangents);
        if (colors != null && colors.Count == vertices.Count) mesh.SetColors(colors);
        if (uvs != null && uvs.Count == vertices.Count) mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    internal static bool TryLoadShader(string path, string tag, out Shader shader)
    {
        shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
        if (shader != null && !ShaderUtil.ShaderHasError(shader)) return true;
        Debug.LogError($"[{tag}] Shader {path} fehlt oder hat Compile-Fehler. Nichts geändert.");
        return false;
    }
}
