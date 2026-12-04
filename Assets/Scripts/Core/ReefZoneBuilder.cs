using System;
using System.Collections.Generic;
using UnityEngine;

// Per-cell terrain features the zone bake works on, row-major (index = y * width + x), y = world +Z.
public sealed class ReefZoneBakeInput
{
    public readonly int width;
    public readonly int height;
    public readonly float cellSize;
    public readonly Vector2 origin;

    // 0 = deepest, 1 = highest point of the terrain.
    public readonly float[] relativeHeight;
    // World Y of the ground, averaged per zone.
    public readonly float[] floorHeight;
    public readonly float[] slopeDegrees;
    // Alphamap weight of the rock layer, 0..1.
    public readonly float[] rockWeight;
    // Meters to the nearest landmark reef footprint (0 inside it), +∞ without landmarks.
    public readonly float[] landmarkDistance;

    public ReefZoneBakeInput(int width, int height, float cellSize, Vector2 origin)
    {
        if (width <= 0 || height <= 0) throw new ArgumentException("Grid must not be empty.");
        this.width = width;
        this.height = height;
        this.cellSize = Mathf.Max(cellSize, 0.01f);
        this.origin = origin;

        int count = width * height;
        relativeHeight = new float[count];
        floorHeight = new float[count];
        slopeDegrees = new float[count];
        rockWeight = new float[count];
        landmarkDistance = new float[count];
        for (int i = 0; i < count; i++) landmarkDistance[i] = float.PositiveInfinity;
    }

    public int Count => width * height;

    public Vector2 CellCenter(int x, int y) => origin + new Vector2((x + 0.5f) * cellSize, (y + 0.5f) * cellSize);
}

public sealed class ReefZoneSeed
{
    public ReefGeology geology;
    public int cellCount;
    public float area;
    // World XZ.
    public Vector2 centroid;
    public Vector2 labelPoint;
    public float averageFloorHeight;
    public CompassDirection direction;
    public string zoneId;
    public string autoName;
}

public sealed class ReefZoneBakeResult
{
    public int width;
    public int height;
    // Zone index per cell, matching zones[index].
    public int[] cells;
    // Largest first.
    public List<ReefZoneSeed> zones;
    // Connected regions after smoothing, before small ones were absorbed — for the bake report.
    public int initialRegionCount;
}

// The zone bake as a pure function: classify cells → majority filter → connected regions → absorb small
// regions into their largest neighbour (and keep absorbing the smallest until maxZones) → merge touching
// regions of the same geology → names. Riff → Bake Reef Zones only samples the terrain into a ReefZoneBakeInput.
public static class ReefZoneBuilder
{
    private static readonly int GeologyCount = Enum.GetValues(typeof(ReefGeology)).Length;

    public static ReefGeology Classify(float relativeHeight, float slopeDegrees, float rockWeight,
        float landmarkDistance, ReefZoneRules rules)
    {
        if (landmarkDistance <= rules.fringeWidth) return ReefGeology.ReefFringe;
        if (slopeDegrees >= rules.escarpmentSlope) return ReefGeology.Escarpment;
        if (relativeHeight <= rules.channelHeight) return ReefGeology.DeepChannel;
        if (rockWeight >= rules.rockWeight)
            return slopeDegrees >= rules.rubbleSlope ? ReefGeology.RubbleField : ReefGeology.RockPlateau;
        return relativeHeight >= rules.sandbankHeight ? ReefGeology.Sandbank : ReefGeology.SandPlain;
    }

    public static ReefZoneBakeResult Build(ReefZoneBakeInput input, ReefZoneRules rules)
    {
        int width = input.width, height = input.height, count = input.Count;

        var classes = new int[count];
        for (int i = 0; i < count; i++)
            classes[i] = (int)Classify(input.relativeHeight[i], input.slopeDegrees[i], input.rockWeight[i],
                input.landmarkDistance[i], rules);

        for (int pass = 0; pass < rules.smoothingPasses; pass++)
            classes = MajorityFilter(classes, width, height);

        var labels = new int[count];
        List<int> regionClass = LabelRegions(classes, width, height, labels);

        float cellArea = input.cellSize * input.cellSize;
        int minCells = Mathf.CeilToInt(rules.minZoneArea / cellArea);
        int maxZones = Mathf.Clamp(rules.maxZones, 1, ReefZoneMap.MaxZoneCount);
        int[] root = MergeRegions(labels, regionClass, width, height, minCells, maxZones);

        return Finish(input, rules, labels, root, regionClass);
    }

    // 3×3 mode filter; on a tie the cell keeps its class, so it only removes fringes and never shifts borders.
    public static int[] MajorityFilter(int[] classes, int width, int height)
    {
        var result = new int[classes.Length];
        var votes = new int[GeologyCount];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            Array.Clear(votes, 0, votes.Length);
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int sx = x + dx, sy = y + dy;
                if (sx < 0 || sy < 0 || sx >= width || sy >= height) continue;
                votes[classes[sy * width + sx]]++;
            }

            int own = classes[y * width + x];
            int best = own;
            for (int c = 0; c < votes.Length; c++)
                if (votes[c] > votes[best]) best = c;
            result[y * width + x] = best;
        }
        return result;
    }

    // 4-connected flood fill; returns the class of every region, labels receives the region per cell.
    private static List<int> LabelRegions(int[] classes, int width, int height, int[] labels)
    {
        for (int i = 0; i < labels.Length; i++) labels[i] = -1;
        var regionClass = new List<int>();
        var stack = new Stack<int>();

        for (int start = 0; start < labels.Length; start++)
        {
            if (labels[start] >= 0) continue;
            int region = regionClass.Count;
            int cls = classes[start];
            regionClass.Add(cls);
            labels[start] = region;
            stack.Push(start);

            while (stack.Count > 0)
            {
                int cell = stack.Pop();
                int x = cell % width, y = cell / width;
                if (x > 0) Visit(cell - 1);
                if (x < width - 1) Visit(cell + 1);
                if (y > 0) Visit(cell - width);
                if (y < height - 1) Visit(cell + width);
            }

            void Visit(int neighbour)
            {
                if (labels[neighbour] >= 0 || classes[neighbour] != cls) return;
                labels[neighbour] = region;
                stack.Push(neighbour);
            }
        }
        return regionClass;
    }

    // Union of regions with incrementally maintained adjacency (shared edge counts). Returns the root of every
    // initial region; a merged region keeps the geology of the one that absorbed it.
    private static int[] MergeRegions(int[] labels, List<int> regionClass, int width, int height, int minCells, int maxZones)
    {
        int regionCount = regionClass.Count;
        var parent = new int[regionCount];
        var area = new int[regionCount];
        var alive = new bool[regionCount];
        var borders = new Dictionary<int, int>[regionCount];
        for (int r = 0; r < regionCount; r++)
        {
            parent[r] = r;
            alive[r] = true;
            borders[r] = new Dictionary<int, int>();
        }

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int a = labels[y * width + x];
            area[a]++;
            if (x < width - 1) AddBorder(a, labels[y * width + x + 1]);
            if (y < height - 1) AddBorder(a, labels[(y + 1) * width + x]);
        }

        int aliveCount = regionCount;
        while (aliveCount > 1)
        {
            int smallest = -1;
            for (int r = 0; r < regionCount; r++)
                if (alive[r] && (smallest < 0 || area[r] < area[smallest])) smallest = r;

            if (area[smallest] >= minCells && aliveCount <= maxZones) break;
            int into = LargestNeighbour(smallest);
            if (into < 0) break; // only on a disconnected grid, which a terrain never is
            Merge(smallest, into);
        }

        // Absorbing a separator can leave two regions of the same geology touching.
        bool merged = true;
        while (merged)
        {
            merged = false;
            for (int r = 0; r < regionCount && !merged; r++)
            {
                if (!alive[r]) continue;
                foreach (int neighbour in borders[r].Keys)
                {
                    if (regionClass[neighbour] != regionClass[r]) continue;
                    if (area[neighbour] > area[r]) Merge(r, neighbour);
                    else Merge(neighbour, r);
                    merged = true;
                    break;
                }
            }
        }

        var roots = new int[regionCount];
        for (int r = 0; r < regionCount; r++) roots[r] = Find(r);
        return roots;

        void AddBorder(int a, int b)
        {
            if (a == b) return;
            borders[a][b] = borders[a].TryGetValue(b, out int ab) ? ab + 1 : 1;
            borders[b][a] = borders[b].TryGetValue(a, out int ba) ? ba + 1 : 1;
        }

        int LargestNeighbour(int region)
        {
            int best = -1;
            foreach (KeyValuePair<int, int> pair in borders[region])
            {
                if (best < 0 || area[pair.Key] > area[best] ||
                    (area[pair.Key] == area[best] && pair.Value > borders[region][best]))
                    best = pair.Key;
            }
            return best;
        }

        void Merge(int from, int into)
        {
            parent[from] = into;
            area[into] += area[from];
            foreach (KeyValuePair<int, int> pair in borders[from])
            {
                int neighbour = pair.Key;
                borders[neighbour].Remove(from);
                if (neighbour == into) continue;
                borders[into][neighbour] = borders[into].TryGetValue(neighbour, out int a) ? a + pair.Value : pair.Value;
                borders[neighbour][into] = borders[neighbour].TryGetValue(into, out int b) ? b + pair.Value : pair.Value;
            }
            borders[into].Remove(from);
            borders[from].Clear();
            alive[from] = false;
            aliveCount--;
        }

        int Find(int region)
        {
            while (parent[region] != region)
            {
                parent[region] = parent[parent[region]];
                region = parent[region];
            }
            return region;
        }
    }

    private static ReefZoneBakeResult Finish(ReefZoneBakeInput input, ReefZoneRules rules, int[] labels, int[] roots,
        List<int> regionClass)
    {
        int width = input.width, height = input.height, count = input.Count;

        var rootArea = new Dictionary<int, int>();
        for (int i = 0; i < count; i++)
        {
            int root = roots[labels[i]];
            rootArea[root] = rootArea.TryGetValue(root, out int a) ? a + 1 : 1;
        }

        // Largest first, ties by root id, so indices and id ordinals are deterministic.
        var ordered = new List<int>(rootArea.Keys);
        ordered.Sort((a, b) => rootArea[a] != rootArea[b] ? rootArea[b].CompareTo(rootArea[a]) : a.CompareTo(b));
        var zoneOfRoot = new Dictionary<int, int>();
        for (int z = 0; z < ordered.Count; z++) zoneOfRoot[ordered[z]] = z;

        var cells = new int[count];
        for (int i = 0; i < count; i++) cells[i] = zoneOfRoot[roots[labels[i]]];

        int zoneCount = ordered.Count;
        var sumPosition = new Vector2[zoneCount];
        var sumFloor = new float[zoneCount];
        var cellCount = new int[zoneCount];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            int zone = cells[i];
            sumPosition[zone] += input.CellCenter(x, y);
            sumFloor[zone] += input.floorHeight[i];
            cellCount[zone]++;
        }

        int[] labelCells = DeepestCells(cells, width, height, zoneCount);
        var zones = new List<ReefZoneSeed>(zoneCount);
        float cellArea = input.cellSize * input.cellSize;
        for (int z = 0; z < zoneCount; z++)
        {
            int labelCell = labelCells[z];
            zones.Add(new ReefZoneSeed
            {
                geology = (ReefGeology)regionClass[ordered[z]],
                cellCount = cellCount[z],
                area = cellCount[z] * cellArea,
                centroid = sumPosition[z] / cellCount[z],
                labelPoint = input.CellCenter(labelCell % width, labelCell / width),
                averageFloorHeight = sumFloor[z] / cellCount[z],
            });
        }

        Vector2 halfExtent = new Vector2(width, height) * (input.cellSize * 0.5f);
        ReefZoneNaming.Assign(zones, input.origin + halfExtent, halfExtent, rules.centerFraction);

        return new ReefZoneBakeResult
        {
            width = width,
            height = height,
            cells = cells,
            zones = zones,
            initialRegionCount = regionClass.Count,
        };
    }

    // Per zone the cell farthest from its border (and the grid edge): a label there always lies inside the
    // zone, unlike the centroid of a crescent-shaped one.
    private static int[] DeepestCells(int[] cells, int width, int height, int zoneCount)
    {
        const float Diagonal = 1.4142f;
        var distance = new float[cells.Length];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            int zone = cells[i];
            bool border = x == 0 || y == 0 || x == width - 1 || y == height - 1 ||
                          cells[i - 1] != zone || cells[i + 1] != zone ||
                          cells[i - width] != zone || cells[i + width] != zone;
            distance[i] = border ? 0f : float.MaxValue;
        }

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            float d = distance[i];
            if (x > 0) d = Mathf.Min(d, distance[i - 1] + 1f);
            if (y > 0) d = Mathf.Min(d, distance[i - width] + 1f);
            if (x > 0 && y > 0) d = Mathf.Min(d, distance[i - width - 1] + Diagonal);
            if (x < width - 1 && y > 0) d = Mathf.Min(d, distance[i - width + 1] + Diagonal);
            distance[i] = d;
        }

        for (int y = height - 1; y >= 0; y--)
        for (int x = width - 1; x >= 0; x--)
        {
            int i = y * width + x;
            float d = distance[i];
            if (x < width - 1) d = Mathf.Min(d, distance[i + 1] + 1f);
            if (y < height - 1) d = Mathf.Min(d, distance[i + width] + 1f);
            if (x < width - 1 && y < height - 1) d = Mathf.Min(d, distance[i + width + 1] + Diagonal);
            if (x > 0 && y < height - 1) d = Mathf.Min(d, distance[i + width - 1] + Diagonal);
            distance[i] = d;
        }

        var best = new int[zoneCount];
        var bestDistance = new float[zoneCount];
        for (int z = 0; z < zoneCount; z++) { best[z] = -1; bestDistance[z] = -1f; }
        for (int i = 0; i < cells.Length; i++)
        {
            int zone = cells[i];
            if (distance[i] > bestDistance[zone]) { bestDistance[zone] = distance[i]; best[zone] = i; }
        }
        return best;
    }
}
