using System.Collections.Generic;
using UnityEngine;

// Marks a static scene group (a reef) as a named place on the parchment map. Riff → Bake Reef Map paints
// its top-down silhouette as a watercolour wash; at runtime only the name label is placed, so it stays
// sharp at any zoom. Moving the group or changing its colour needs a re-bake.
public class MapLandmark : MonoBehaviour
{
    [SerializeField] private string _displayName = "Riff";
    [Tooltip("Muted watercolour tone — ochre rather than yellow, faded blue, rust red. The parchment has no neon.")]
    [SerializeField] private Color _mapColor = new Color32(0xB0, 0x8A, 0x3E, 0xFF);
    [Tooltip("Meters. 0 = footprint from the child renderers' silhouette; > 0 = a hand-drawn circle around the centre.")]
    [SerializeField, Min(0f)] private float _outlineRadius;

    private static readonly List<MapLandmark> _active = new List<MapLandmark>();
    public static IReadOnlyList<MapLandmark> Active => _active;

    private bool _hasCenter;
    private Vector3 _center;

    public string DisplayName => _displayName;
    public Color MapColor => _mapColor;
    public float OutlineRadius => _outlineRadius;

    // The group is static, so the label anchor is measured once.
    public Vector3 LabelPosition
    {
        get
        {
            if (!_hasCenter)
            {
                _center = CalculateBounds().center;
                _hasCenter = true;
            }
            return _center;
        }
    }

    private void OnEnable() => _active.Add(this);

    private void OnDisable() => _active.Remove(this);

    public Bounds CalculateBounds()
    {
        bool any = false;
        var bounds = new Bounds(transform.position, Vector3.zero);
        foreach (Bounds part in CalculateRendererBounds())
        {
            if (any) bounds.Encapsulate(part);
            else { bounds = part; any = true; }
        }
        return bounds;
    }

    // One world-space box per silhouette renderer — the reef's real footprint (ReefFootprint), not the box around it.
    public List<Bounds> CalculateRendererBounds()
    {
        var parts = new List<Bounds>();
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
            if (IsPartOfSilhouette(renderer)) parts.Add(renderer.bounds);
        return parts;
    }

    // The reef groups also hold large primitive cubes (colliders/blockers buried in the rock) and particle
    // effects; both would draw boxes or haze instead of the reef shape.
    public static bool IsPartOfSilhouette(Renderer renderer)
    {
        if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) return false;
        if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer) return false;

        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        Mesh mesh = filter != null ? filter.sharedMesh : null;
        return mesh == null || !IsBuiltinPrimitive(mesh.name);
    }

    private static bool IsBuiltinPrimitive(string meshName) =>
        meshName == "Cube" || meshName == "Sphere" || meshName == "Capsule" || meshName == "Cylinder" ||
        meshName == "Plane" || meshName == "Quad";

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = _mapColor;
        Bounds bounds = CalculateBounds();
        if (_outlineRadius > 0f)
        {
            const int Segments = 48;
            Vector3 previous = bounds.center + new Vector3(_outlineRadius, 0f, 0f);
            for (int i = 1; i <= Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                Vector3 next = bounds.center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * _outlineRadius;
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }
        else
        {
            Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
    }
}
