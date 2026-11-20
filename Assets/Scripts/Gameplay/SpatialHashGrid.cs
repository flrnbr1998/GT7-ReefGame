using UnityEngine;

// Allocation-free neighbour lookup for one flock: indices are counting-sorted into hashed cell buckets once per frame.
public sealed class SpatialHashGrid
{
    private readonly int _bucketMask;
    private readonly int[] _bucketStart;
    private readonly int[] _bucketFill;
    private readonly int[] _visitedBuckets = new int[27];
    private int[] _bucketOf;
    private int[] _sorted;
    private Vector3[] _positions;
    private int _count;
    private float _cellSize;
    private float _inverseCellSize;

    public SpatialHashGrid(int capacity, float cellSize, int bucketCount = 1024)
    {
        int buckets = 16;
        while (buckets < bucketCount) buckets <<= 1;
        _bucketMask = buckets - 1;
        _bucketStart = new int[buckets + 1];
        _bucketFill = new int[buckets];
        _bucketOf = new int[Mathf.Max(1, capacity)];
        _sorted = new int[Mathf.Max(1, capacity)];
        CellSize = cellSize;
    }

    public float CellSize
    {
        get => _cellSize;
        set
        {
            _cellSize = Mathf.Max(0.01f, value);
            _inverseCellSize = 1f / _cellSize;
        }
    }

    public void Build(Vector3[] positions, int count)
    {
        if (_bucketOf.Length < count)
        {
            _bucketOf = new int[count];
            _sorted = new int[count];
        }
        _positions = positions;
        _count = count;

        System.Array.Clear(_bucketStart, 0, _bucketStart.Length);
        for (int i = 0; i < count; i++)
        {
            int bucket = BucketOf(Cell(positions[i]));
            _bucketOf[i] = bucket;
            _bucketStart[bucket + 1]++;
        }
        for (int b = 1; b < _bucketStart.Length; b++)
            _bucketStart[b] += _bucketStart[b - 1];

        System.Array.Copy(_bucketStart, _bucketFill, _bucketFill.Length);
        for (int i = 0; i < count; i++)
            _sorted[_bucketFill[_bucketOf[i]]++] = i;
    }

    // Radius must not exceed CellSize, otherwise neighbours two cells away are missed.
    public int Query(Vector3 position, float radius, int[] results)
    {
        if (_positions == null || results.Length == 0) return 0;
        Vector3Int center = Cell(position);
        float radiusSqr = radius * radius;
        int visitedCount = 0;
        int found = 0;

        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        for (int z = -1; z <= 1; z++)
        {
            int bucket = BucketOf(new Vector3Int(center.x + x, center.y + y, center.z + z));
            if (Contains(_visitedBuckets, visitedCount, bucket)) continue;
            _visitedBuckets[visitedCount++] = bucket;

            for (int s = _bucketStart[bucket]; s < _bucketStart[bucket + 1]; s++)
            {
                int index = _sorted[s];
                if ((_positions[index] - position).sqrMagnitude > radiusSqr) continue;
                results[found++] = index;
                if (found == results.Length) return found;
            }
        }
        return found;
    }

    public int Count => _count;

    private Vector3Int Cell(Vector3 position) => new Vector3Int(
        Mathf.FloorToInt(position.x * _inverseCellSize),
        Mathf.FloorToInt(position.y * _inverseCellSize),
        Mathf.FloorToInt(position.z * _inverseCellSize));

    private int BucketOf(Vector3Int cell)
    {
        unchecked
        {
            int hash = cell.x * 73856093 ^ cell.y * 19349663 ^ cell.z * 83492791;
            return hash & _bucketMask;
        }
    }

    private static bool Contains(int[] values, int count, int value)
    {
        for (int i = 0; i < count; i++)
            if (values[i] == value) return true;
        return false;
    }
}
