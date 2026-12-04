using System.Collections.Generic;
using UnityEngine;

public struct MapCluster
{
    public Vector2 position;
    public int count;
}

// Greedy grid clustering in map pixels: a point joins the nearest cluster whose centre lies within the radius,
// otherwise it starts a new one. Points come in normalized map space (ReefMapProjection); mapSize is the
// on-screen size of the map, so zooming in splits clusters apart. Buffers are reused between calls.
public sealed class MapMarkerClusterer
{
    private readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
    private readonly Stack<List<int>> _spareCellLists = new Stack<List<int>>();
    private readonly List<Vector2> _sums = new List<Vector2>();
    private readonly List<Vector2> _centers = new List<Vector2>();
    private readonly List<int> _counts = new List<int>();

    public void Cluster(IReadOnlyList<Vector2> points, Vector2 mapSize, float radius, List<MapCluster> result)
    {
        result.Clear();
        if (points == null || points.Count == 0) return;

        Reset();
        mapSize = Vector2.Max(mapSize, Vector2.one);
        float cellSize = Mathf.Max(radius, 0.0001f);
        float radiusSqr = radius * radius;

        for (int i = 0; i < points.Count; i++)
        {
            Vector2 pixel = Vector2.Scale(points[i], mapSize);
            int cx = Mathf.FloorToInt(pixel.x / cellSize);
            int cy = Mathf.FloorToInt(pixel.y / cellSize);

            int nearest = FindNearest(pixel, cx, cy, radiusSqr);
            if (nearest >= 0)
            {
                _sums[nearest] += pixel;
                _counts[nearest]++;
                _centers[nearest] = _sums[nearest] / _counts[nearest];
                continue;
            }

            int index = _centers.Count;
            _sums.Add(pixel);
            _centers.Add(pixel);
            _counts.Add(1);
            CellList(Key(cx, cy)).Add(index);
        }

        for (int i = 0; i < _centers.Count; i++)
            result.Add(new MapCluster { position = new Vector2(_centers[i].x / mapSize.x, _centers[i].y / mapSize.y), count = _counts[i] });
    }

    // Clusters are indexed by their seed cell and their centre stays close to it, so the 3×3 neighbourhood
    // finds them; a centre that drifted further only costs an extra cluster, never a lost point.
    private int FindNearest(Vector2 pixel, int cx, int cy, float radiusSqr)
    {
        int nearest = -1;
        float best = radiusSqr;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if (!_cells.TryGetValue(Key(cx + dx, cy + dy), out List<int> members)) continue;
            foreach (int member in members)
            {
                float distance = (_centers[member] - pixel).sqrMagnitude;
                if (distance > best) continue;
                best = distance;
                nearest = member;
            }
        }
        return nearest;
    }

    private void Reset()
    {
        foreach (List<int> list in _cells.Values)
        {
            list.Clear();
            _spareCellLists.Push(list);
        }
        _cells.Clear();
        _sums.Clear();
        _centers.Clear();
        _counts.Clear();
    }

    private List<int> CellList(long key)
    {
        if (_cells.TryGetValue(key, out List<int> list)) return list;
        list = _spareCellLists.Count > 0 ? _spareCellLists.Pop() : new List<int>();
        _cells.Add(key, list);
        return list;
    }

    private static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;
}
