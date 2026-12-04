using System;
using System.Collections.Generic;
using UnityEngine;

// A thin ring lying on the terrain (LineRenderer through points from CoralPlanning.RingPoints), solid or dashed.
// Layer "Ignore Raycast", no collider: the pickup and plant rays never see it. Built at runtime, no prefab.
public sealed class GroundRingView
{
    private static Material _solidMaterial;
    private static Material _dashedMaterial;

    private readonly GameObject _object;
    private readonly LineRenderer _line;
    private readonly List<Vector3> _points = new List<Vector3>();

    public bool Visible => _object != null && _object.activeSelf;

    public GroundRingView(string name, Transform parent = null)
    {
        _object = new GameObject(name) { layer = 2 };
        if (parent != null) _object.transform.SetParent(parent, false);
        _line = _object.AddComponent<LineRenderer>();
        _line.useWorldSpace = true;
        _line.loop = false;
        _line.numCornerVertices = 0;
        _line.numCapVertices = 0;
        _line.alignment = LineAlignment.View;
        _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _line.receiveShadows = false;
        _line.allowOcclusionWhenDynamic = false;
        _object.SetActive(false);
    }

    // Rebuilds the points (sampling the ground) and the look.
    public void Show(Vector3 center, float radius, int segments, Func<float, float, float> ground, float offset,
                     Color color, float width, bool dashed, float dashLength)
    {
        if (_object == null) return;
        CoralPlanning.RingPoints(center, radius, segments, ground, offset, _points);
        _line.positionCount = _points.Count;
        for (int i = 0; i < _points.Count; i++) _line.SetPosition(i, _points[i]);
        SetStyle(color, width, dashed, dashLength);
        if (!_object.activeSelf) _object.SetActive(true);
    }

    public void SetStyle(Color color, float width, bool dashed, float dashLength)
    {
        if (_object == null) return;
        _line.startColor = _line.endColor = color;
        _line.startWidth = _line.endWidth = Mathf.Max(0.01f, width);
        _line.textureMode = dashed ? LineTextureMode.Tile : LineTextureMode.Stretch;
        _line.sharedMaterial = dashed ? DashedMaterial(dashLength) : SolidMaterial();
    }

    public void Hide()
    {
        if (_object != null && _object.activeSelf) _object.SetActive(false);
    }

    public void Destroy()
    {
        if (_object != null) UnityEngine.Object.Destroy(_object);
    }

    // Floor height of the active terrain at (x, z); null without terrain (the ring then stays at the centre's height).
    public static Func<float, float, float> TerrainGround()
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null) return null;
        float originY = terrain.GetPosition().y;
        return (x, z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + originY;
    }

    private static Material SolidMaterial()
    {
        if (_solidMaterial == null) _solidMaterial = CreateMaterial("GroundRing_Solid", null);
        return _solidMaterial;
    }

    private static Material DashedMaterial(float dashLength)
    {
        if (_dashedMaterial == null) _dashedMaterial = CreateMaterial("GroundRing_Dashed", DashTexture());
        // Tile mode repeats the texture once per world unit; one texture = one dash + gap.
        _dashedMaterial.mainTextureScale = new Vector2(1f / Mathf.Max(0.1f, dashLength), 1f);
        return _dashedMaterial;
    }

    private static Material CreateMaterial(string name, Texture texture)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        var material = new Material(shader) { name = name, renderQueue = 3000, hideFlags = HideFlags.DontSave };
        if (texture != null) material.mainTexture = texture;
        return material;
    }

    private static Texture2D DashTexture()
    {
        const int width = 16;
        var texture = new Texture2D(width, 1, TextureFormat.RGBA32, false)
        {
            name = "GroundRing_Dash",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave,
        };
        for (int x = 0; x < width; x++)
            texture.SetPixel(x, 0, new Color(1f, 1f, 1f, x < width * 0.6f ? 1f : 0f));
        texture.Apply();
        return texture;
    }
}
