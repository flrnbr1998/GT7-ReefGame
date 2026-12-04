using System.Collections.Generic;
using UnityEngine;

// Behaviour of the compass bar at the top of the screen (CompassBarPresenter). Look and size come from
// InventoryTheme (compass*). Created by Riff → Setup Compass Bar; without an asset the defaults below apply.
[CreateAssetMenu(fileName = "CompassBarConfig", menuName = "Riff/Compass Bar Config")]
public class CompassBarConfig : ScriptableObject
{
    [Header("Bar")]
    [Tooltip("Degrees of the horizon shown across the whole bar (not 360°).")]
    [Range(60f, 300f)] public float fieldOfView = 160f;
    [Tooltip("Directions and markers fade out over this outer share of each half of the bar.")]
    [Range(0f, 1f)] public float edgeFadeFraction = 0.25f;
    [Tooltip("Degrees between fine ticks; every third (45° at 15) is a long one with a direction letter.")]
    public float tickSpacing = 15f;

    [Header("Markers")]
    [Tooltip("A reef or zone name appears under its marker within ± this many degrees of the centre.")]
    public float nameAngle = 10f;
    [Tooltip("The marker nearest the centre within ± this many degrees shows its distance (\"42 m\").")]
    public float distanceAngle = 8f;
    public bool showDistance = true;
    [Tooltip("Quest zones out of view stick to the bar end this many degrees inside it.")]
    public float edgeClampInset = 4f;
    [Range(0f, 1f)] public float clampedAlpha = 0.9f;
    [Tooltip("A target more than this many metres above/below the player gets a ▲/▼ hint.")]
    public float heightHintThreshold = 6f;
    [Tooltip("Markers closer than this many pixels overlap: the lower-priority one moves down a row or hides.")]
    public float overlapSpacing = 22f;
    [Tooltip("Rows a marker may move down to before it is hidden (1 = no moving down).")]
    [Range(1, 3)] public int overlapRows = 2;

    [Header("Trash")]
    public bool showTrash = true;
    [Tooltip("Only the nearest pieces are shown …")]
    [Min(0)] public int maxTrashMarkers = 6;
    // 250 m, not 50: trash is spread over the whole ~1 km reef (25 start pieces ≈ 0.2 per 50-m circle), so 50 m
    // almost never held a single piece and the bar showed no trash at all (play-test, revision 1).
    [Tooltip("… within this many metres.")]
    public float trashRange = DefaultTrashRange;
    [Tooltip("Pieces closer together than this many degrees become one marker with ×n.")]
    public float trashMergeAngle = 4f;
    [Tooltip("Alpha of a piece at the edge of the range; nearer pieces are more opaque.")]
    [Range(0f, 1f)] public float trashMinAlpha = 0.35f;
    [Tooltip("The nearest pieces are re-chosen after trash spawns/vanishes and additionally every this many seconds.")]
    public float trashRefreshSeconds = 0.5f;

    [Header("Quest givers and reefs")]
    [Tooltip("Givers and reefs are re-collected on quest/offer events and additionally every this many seconds " +
             "(animals that spawn or despawn raise no event).")]
    public float siteRefreshSeconds = 1f;

    [Header("Fade (unscaled time)")]
    public float fadeInSeconds = 0.25f;
    public float fadeOutSeconds = 0.15f;

    [Tooltip("Asset version; Riff → Setup Compass Bar upgrades older assets (see Upgrade).")]
    public int revision = CurrentRevision;

    public const int CurrentRevision = 1;
    public const float DefaultTrashRange = 250f;
    private const float Revision0TrashRange = 50f;

    // Only replaces values still on their old default — hand-tuned ones stay and are reported.
    public List<string> Upgrade()
    {
        var changes = new List<string>();
        if (revision >= CurrentRevision) return changes;
        if (Mathf.Approximately(trashRange, Revision0TrashRange))
        {
            trashRange = DefaultTrashRange;
            changes.Add($"trashRange {Revision0TrashRange} → {DefaultTrashRange} m");
        }
        else changes.Add($"trashRange {trashRange} m kept (hand-tuned; default is now {DefaultTrashRange} m)");
        revision = CurrentRevision;
        return changes;
    }

    public static CompassBarConfig OrDefault(CompassBarConfig config) =>
        config != null ? config : CreateInstance<CompassBarConfig>();
}
