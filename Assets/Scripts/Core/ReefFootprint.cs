using System.Collections.Generic;
using UnityEngine;

// Top-down shape of a reef as one XZ rectangle per silhouette renderer, instead of one box around all of them.
// The reef groups are spread out and overlap each other: one box around a whole group swallows its neighbour,
// and inside a box every point measures 0 m, so two stations tie everywhere in the overlap.
public sealed class ReefFootprint
{
    private readonly struct Part
    {
        public readonly float MinX, MinZ, MaxX, MaxZ, CenterX, CenterZ;

        public Part(Bounds bounds)
        {
            MinX = bounds.min.x; MinZ = bounds.min.z;
            MaxX = bounds.max.x; MaxZ = bounds.max.z;
            CenterX = bounds.center.x; CenterZ = bounds.center.z;
        }
    }

    private readonly Part[] _parts;

    public float Bottom { get; }
    public float Top { get; }
    public int PartCount => _parts.Length;

    // No parts → a single point at fallback, so a reef without renderers still has a reach.
    public ReefFootprint(IEnumerable<Bounds> parts, Vector3 fallback)
    {
        var list = new List<Part>();
        float bottom = float.MaxValue, top = float.MinValue;
        if (parts != null)
        {
            foreach (Bounds bounds in parts)
            {
                list.Add(new Part(bounds));
                bottom = Mathf.Min(bottom, bounds.min.y);
                top = Mathf.Max(top, bounds.max.y);
            }
        }
        if (list.Count == 0)
        {
            list.Add(new Part(new Bounds(fallback, Vector3.zero)));
            bottom = top = fallback.y;
        }
        _parts = list.ToArray();
        Bottom = bottom;
        Top = top;
    }

    // Horizontal metres from the position to the nearest part; 0 on (inside) the reef. Decides the reach.
    public float Gap(Vector3 position)
    {
        float best = float.MaxValue;
        foreach (Part part in _parts) best = Mathf.Min(best, Gap(part, position.x, position.z));
        return best;
    }

    // What the player is nearest to, for ranking stations: the gap outside every part; inside a part the
    // distance to that part's centre, so two overlapping reefs never both measure 0 and a small coral right
    // under the player outranks the far end of a big rock that happens to reach that far.
    public float Distance(Vector3 position)
    {
        float best = float.MaxValue;
        foreach (Part part in _parts) best = Mathf.Min(best, PartDistance(part, position.x, position.z));
        return best;
    }

    // Point on the part Distance picked, at the position's height; inside that part it is the position itself.
    public Vector3 ClosestPoint(Vector3 position)
    {
        float best = float.MaxValue;
        Part nearest = _parts[0];
        foreach (Part part in _parts)
        {
            float distance = PartDistance(part, position.x, position.z);
            if (distance < best) { best = distance; nearest = part; }
        }
        return new Vector3(Mathf.Clamp(position.x, nearest.MinX, nearest.MaxX), position.y,
                           Mathf.Clamp(position.z, nearest.MinZ, nearest.MaxZ));
    }

    private static float PartDistance(Part part, float x, float z)
    {
        float gap = Gap(part, x, z);
        if (gap > 0f) return gap;
        float dx = x - part.CenterX, dz = z - part.CenterZ;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static float Gap(Part part, float x, float z)
    {
        float dx = Mathf.Max(part.MinX - x, 0f, x - part.MaxX);
        float dz = Mathf.Max(part.MinZ - z, 0f, z - part.MaxZ);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
