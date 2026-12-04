using System.Collections.Generic;
using UnityEngine;

// One hit of the edit crosshair's ray: which placed decor it belongs to (NoDecor = none) and whether it blocks the
// view (the terrain).
public readonly struct DecorRayHit
{
    public readonly float distance;
    public readonly int decorHandle;
    public readonly bool blocks;

    public DecorRayHit(float distance, int decorHandle, bool blocks)
    {
        this.distance = distance;
        this.decorHandle = decorHandle;
        this.blocks = blocks;
    }
}

// Which placed decor the edit crosshair aims at.
public static class DecorPick
{
    public const int NoDecor = -1;
    // Further than the build camera's widest orbit (40 m × 2,5 zoom).
    public const float MaxDistance = 150f;

    // The nearest decor hit, unless something that blocks lies in front of it. Every other hit (the player, trash,
    // trigger volumes) is ignored. Hits need not be sorted (Physics.RaycastNonAlloc does not sort).
    public static int Select(IReadOnlyList<DecorRayHit> hits, int count)
    {
        if (hits == null) return NoDecor;
        count = Mathf.Min(count, hits.Count);
        float nearestDecor = float.PositiveInfinity;
        float nearestBlock = float.PositiveInfinity;
        int handle = NoDecor;
        for (int i = 0; i < count; i++)
        {
            DecorRayHit hit = hits[i];
            if (hit.blocks) nearestBlock = Mathf.Min(nearestBlock, hit.distance);
            else if (hit.decorHandle != NoDecor && hit.distance < nearestDecor)
            {
                nearestDecor = hit.distance;
                handle = hit.decorHandle;
            }
        }
        // A decor sunk into the ground is hit at the same distance as the terrain: it still counts.
        return nearestDecor <= nearestBlock ? handle : NoDecor;
    }
}

// Picking a placed decor up and setting it down elsewhere. While carried the record stays in IDecorCoralService
// at its old place (a save in between keeps it there, the stock is untouched); Commit moves it, Cancel leaves it.
public sealed class DecorCarry
{
    private readonly IDecorCoralService _decor;

    public DecorPlacement Carried { get; private set; }
    public bool IsCarrying => Carried != null;

    public DecorCarry(IDecorCoralService decor)
    {
        _decor = decor;
    }

    public bool Begin(DecorPlacement placement)
    {
        if (IsCarrying || placement == null || _decor == null) return false;
        if (!ReferenceEquals(_decor.Find(placement.Handle), placement)) return false;
        Carried = placement;
        return true;
    }

    // The moved record (same handle), or null when the carried one is gone (e.g. a save game was loaded) — the
    // carry ends either way.
    public DecorPlacement Commit(Vector3 position, Quaternion rotation, float scale)
    {
        if (!IsCarrying) return null;
        DecorPlacement carried = Carried;
        Carried = null;
        return _decor.Move(carried, position, rotation, scale);
    }

    // The record as it still stands in the service.
    public DecorPlacement Cancel()
    {
        DecorPlacement carried = Carried;
        Carried = null;
        return carried;
    }
}
