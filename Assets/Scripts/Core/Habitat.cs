using System.Collections.Generic;
using UnityEngine;

// One decor garden a species lives in (or is about to move into). Identity = species + anchor handle; the object
// stays the same while the anchor is moved, so views can key their residents by it (or by Id).
public sealed class Habitat
{
    private static readonly int[] NoHandles = new int[0];

    // Unique for this session, never reused (decor handles are reassigned when a save is loaded).
    public int Id { get; }
    public HabitatSpecies Species { get; }
    public int AnchorHandle { get; private set; }
    public Vector3 AnchorPosition { get; private set; }
    // Mean position of the contributing decor; residents swim around it.
    public Vector3 Center { get; private set; }
    public float Radius { get; private set; }
    public IReadOnlyList<int> ContributingHandles { get; private set; } = NoHandles;
    public float WellnessBonus { get; private set; }
    // Group size planned for the residents cap (HabitatSpeciesCatalog.groupSizeMax, 1 without catalog).
    public int Residents { get; private set; }

    public bool IsInhabited { get; internal set; }
    // Inhabited, but the recipe no longer holds: the residents leave when MoveOutRemaining reaches 0.
    public bool IsLeaving { get; internal set; }
    public float MoveInSeconds { get; }
    public float MoveInRemaining { get; internal set; }
    public float MoveOutRemaining { get; internal set; }

    internal bool Matched;

    public Habitat(int id, HabitatCandidate candidate, float moveInSeconds)
    {
        Id = id;
        Species = candidate.Species;
        MoveInSeconds = Mathf.Max(0f, moveInSeconds);
        MoveInRemaining = MoveInSeconds;
        Apply(candidate);
    }

    // True when anything a view shows changed (anchor, centre, radius or the contributing decor).
    internal bool Apply(HabitatCandidate candidate)
    {
        bool changed = AnchorHandle != candidate.AnchorHandle || AnchorPosition != candidate.AnchorPosition ||
                       Center != candidate.Center || !Mathf.Approximately(Radius, candidate.Radius) ||
                       !SameHandles(ContributingHandles, candidate.ContributingHandles);
        AnchorHandle = candidate.AnchorHandle;
        AnchorPosition = candidate.AnchorPosition;
        Center = candidate.Center;
        Radius = candidate.Radius;
        ContributingHandles = candidate.ContributingHandles;
        WellnessBonus = candidate.WellnessBonus;
        Residents = candidate.Residents;
        return changed;
    }

    private static bool SameHandles(IReadOnlyList<int> a, IReadOnlyList<int> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
            if (a[i] != b[i]) return false;
        return true;
    }

    public override string ToString() => $"{Species}#{Id} (anchor {AnchorHandle})";
}
