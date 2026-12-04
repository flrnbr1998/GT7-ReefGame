using UnityEngine;

// What the compass bar can point at. Declaration order is NOT the priority; see CompassBarMath.Priority.
public enum CompassMarkerKind { Trash, Landmark, QuestGiver, QuestZone }

// Ordered by importance: a combined giver (story NPC + courier on one animal) shows the higher state.
public enum QuestGiverMarkerState { None, Active, Available }

// A place in the world the compass (and the parchment map, for quest givers) points at. Moving places (animals)
// carry their transform so the position is read fresh every frame; static ones (reefs, zones) only a position.
public struct CompassMarker
{
    public CompassMarkerKind kind;
    public Transform anchor;
    public Vector3 position;
    public string label;
    public Color color;
    public QuestGiverMarkerState giverState;
    // Story NPC (QuestNpcHandler) rather than a courier animal; the map draws story NPCs even without a quest.
    public bool storyGiver;
    // Out of the shown arc it sticks to the nearer end of the bar ("turn this way") instead of disappearing.
    public bool clampToEdge;

    public Vector3 WorldPosition => anchor != null ? anchor.position : position;
    public int Priority => CompassBarMath.Priority(kind);

    public static CompassMarker QuestGiver(Transform anchor, QuestGiverMarkerState state, bool story) =>
        new CompassMarker { kind = CompassMarkerKind.QuestGiver, anchor = anchor, position = anchor != null ? anchor.position : Vector3.zero,
                            giverState = state, storyGiver = story, color = Color.white };

    public static CompassMarker Landmark(Vector3 position, string name, Color color) =>
        new CompassMarker { kind = CompassMarkerKind.Landmark, position = position, label = name, color = color };

    public static CompassMarker QuestZone(Vector3 position, string name) =>
        new CompassMarker { kind = CompassMarkerKind.QuestZone, position = position, label = name, color = Color.white, clampToEdge = true };
}

// One drawn marker on the bar (view model, built every frame without allocations by CompassBarPresenter).
public struct CompassMarkerLine
{
    public CompassMarkerKind kind;
    public QuestGiverMarkerState giverState;
    // Degrees from the view heading, −180..180 (negative = left); clamped markers sit at the bar end.
    public float delta;
    // Pixels from the bar centre.
    public float x;
    public float alpha;
    public Color color;
    public float distance;
    public float heightDifference;
    // −1 below, 0 roughly level, +1 above (CompassBarMath.HeightHint).
    public int heightHint;
    public int count;
    // Name under the marker (reefs, quest zones), only while it is near the centre; null otherwise.
    public string label;
    // "×3" for merged trash; null for single markers.
    public string countLabel;
    // "42 m" for the marker nearest the centre; null otherwise.
    public string distanceLabel;
    // 0 = on the bar, 1.. = pushed down to avoid an overlap, −1 = hidden by the overlap rule.
    public int row;
    public bool clamped;

    public int Priority => CompassBarMath.Priority(kind);
    public bool Visible => row >= 0 && alpha > 0f;
}
