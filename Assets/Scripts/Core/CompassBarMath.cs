using System.Collections.Generic;
using UnityEngine;

// Pure maths of the compass bar. Headings are degrees clockwise from north, north = +Z, east = +X
// (as ReefZoneNaming); only the XZ plane counts for directions, distances are 3D (we are under water).
public static class CompassBarMath
{
    // Quest target > quest giver > reef > trash.
    public static int Priority(CompassMarkerKind kind)
    {
        switch (kind)
        {
            case CompassMarkerKind.QuestZone:  return 3;
            case CompassMarkerKind.QuestGiver: return 2;
            case CompassMarkerKind.Landmark:   return 1;
            default:                           return 0;
        }
    }

    public static float Normalize360(float degrees)
    {
        degrees %= 360f;
        return degrees < 0f ? degrees + 360f : degrees;
    }

    // False for a vector (nearly) straight up or down; the caller keeps its last heading.
    public static bool TryYaw(Vector3 forward, out float yaw)
    {
        if (forward.x * forward.x + forward.z * forward.z < 1e-8f)
        {
            yaw = 0f;
            return false;
        }
        yaw = Normalize360(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg);
        return true;
    }

    public static float Yaw(Vector3 forward) => TryYaw(forward, out float yaw) ? yaw : 0f;

    public static float Bearing(Vector3 from, Vector3 to) => Yaw(to - from);

    // −180..180, negative = target left of the heading.
    public static float DeltaAngle(float heading, float bearing) => Mathf.DeltaAngle(heading, bearing);

    public static float BarPosition(float delta, float fieldOfView, float halfWidth) =>
        fieldOfView <= 0f ? 0f : delta / (fieldOfView * 0.5f) * halfWidth;

    public static bool IsInView(float delta, float fieldOfView) => Mathf.Abs(delta) <= fieldOfView * 0.5f;

    // 1 in the middle, smooth falloff over the outer edgeFadeFraction of each half, 0 at the end and beyond.
    public static float EdgeFade(float delta, float fieldOfView, float edgeFadeFraction)
    {
        float half = fieldOfView * 0.5f;
        if (half <= 0f) return 0f;
        float t = Mathf.Abs(delta) / half;
        if (t >= 1f) return 0f;
        float start = 1f - Mathf.Clamp01(edgeFadeFraction);
        if (t <= start) return 1f;
        float u = (t - start) / (1f - start);
        return 1f - u * u * (3f - 2f * u);
    }

    // Keeps a target that is out of view at the nearer end of the bar, insetDegrees inside it.
    public static float ClampToEdge(float delta, float fieldOfView, float insetDegrees)
    {
        float limit = Mathf.Max(0f, fieldOfView * 0.5f - Mathf.Max(0f, insetDegrees));
        return Mathf.Clamp(delta, -limit, limit);
    }

    public static int HeightHint(float heightDifference, float threshold)
    {
        if (heightDifference > threshold) return 1;
        if (heightDifference < -threshold) return -1;
        return 0;
    }

    // Far trash fades out: 1 at the player, minAlpha at the edge of the range.
    public static float DistanceAlpha(float distance, float range, float minAlpha) =>
        range <= 0f ? 1f : Mathf.Lerp(1f, Mathf.Clamp01(minAlpha), Mathf.Clamp01(distance / range));

    // Indices of the up to `max` points nearest `origin` within `range` (3D), nearest first. No allocation.
    public static void SelectNearest(IReadOnlyList<Vector3> points, Vector3 origin, float range, int max, List<int> result)
    {
        result.Clear();
        if (points == null || max <= 0 || range <= 0f) return;
        float rangeSqr = range * range;
        for (int i = 0; i < points.Count; i++)
        {
            float distanceSqr = (points[i] - origin).sqrMagnitude;
            if (distanceSqr > rangeSqr) continue;
            if (result.Count == max && distanceSqr >= (points[result[max - 1]] - origin).sqrMagnitude) continue;

            int insert = result.Count;
            while (insert > 0 && (points[result[insert - 1]] - origin).sqrMagnitude > distanceSqr) insert--;
            result.Insert(insert, i);
            if (result.Count > max) result.RemoveAt(max);
        }
    }

    // Lines[start..] (trash) that lie within mergeAngle of the first one of a run become one marker with a count:
    // mean direction, nearest member's distance and height, strongest alpha. Sorted by delta afterwards.
    public static void MergeByAngle(List<CompassMarkerLine> lines, int start, float mergeAngle)
    {
        SortByDelta(lines, start);
        int write = start;
        int read = start;
        while (read < lines.Count)
        {
            CompassMarkerLine group = lines[read];
            float anchor = group.delta;
            float sum = group.delta;
            int members = 1;
            int count = Mathf.Max(1, group.count);
            int next = read + 1;
            while (next < lines.Count && lines[next].delta - anchor < mergeAngle)
            {
                CompassMarkerLine other = lines[next];
                sum += other.delta;
                members++;
                count += Mathf.Max(1, other.count);
                if (other.distance < group.distance)
                {
                    group.distance = other.distance;
                    group.heightDifference = other.heightDifference;
                    group.heightHint = other.heightHint;
                }
                group.alpha = Mathf.Max(group.alpha, other.alpha);
                next++;
            }
            group.delta = sum / members;
            group.count = count;
            lines[write++] = group;
            read = next;
        }
        lines.RemoveRange(write, lines.Count - write);
    }

    // Higher priority first, then the one nearer the centre. Each takes the first row where no already placed
    // marker is closer than minSpacing pixels; with all rows taken it is hidden (row −1).
    public static void ResolveOverlaps(List<CompassMarkerLine> lines, float minSpacing, int rows)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            CompassMarkerLine line = lines[i];
            line.row = int.MinValue;
            lines[i] = line;
        }

        for (int placed = 0; placed < lines.Count; placed++)
        {
            int best = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].row != int.MinValue) continue;
                if (best < 0 || Before(lines[i], lines[best])) best = i;
            }

            CompassMarkerLine line = lines[best];
            line.row = -1;
            for (int row = 0; row < Mathf.Max(1, rows); row++)
            {
                if (IsFree(lines, row, line.x, minSpacing))
                {
                    line.row = row;
                    break;
                }
            }
            lines[best] = line;
        }
    }

    // The visible, unclamped marker nearest the centre within ±maxAngle; −1 if none.
    public static int CenterMostIndex(List<CompassMarkerLine> lines, float maxAngle)
    {
        int best = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            CompassMarkerLine line = lines[i];
            if (!line.Visible || line.clamped || Mathf.Abs(line.delta) > maxAngle) continue;
            if (best < 0 || Mathf.Abs(line.delta) < Mathf.Abs(lines[best].delta)) best = i;
        }
        return best;
    }

    private static bool Before(CompassMarkerLine a, CompassMarkerLine b)
    {
        if (a.Priority != b.Priority) return a.Priority > b.Priority;
        return Mathf.Abs(a.delta) < Mathf.Abs(b.delta);
    }

    private static bool IsFree(List<CompassMarkerLine> lines, int row, float x, float minSpacing)
    {
        foreach (CompassMarkerLine other in lines)
            if (other.row == row && Mathf.Abs(other.x - x) < minSpacing) return false;
        return true;
    }

    // Insertion sort: at most a handful of trash lines, and List.Sort(Comparison) would allocate a comparer.
    private static void SortByDelta(List<CompassMarkerLine> lines, int start)
    {
        for (int i = start + 1; i < lines.Count; i++)
        {
            CompassMarkerLine current = lines[i];
            int j = i - 1;
            while (j >= start && lines[j].delta > current.delta)
            {
                lines[j + 1] = lines[j];
                j--;
            }
            lines[j + 1] = current;
        }
    }
}
