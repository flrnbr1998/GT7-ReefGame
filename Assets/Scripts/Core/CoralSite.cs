using UnityEngine;

// A living coral as the map sees it: where it was spawned or planted, and which type it is.
public readonly struct CoralSite
{
    public Vector3 Position { get; }
    public CoralType Type { get; }

    public CoralSite(Vector3 position, CoralType type)
    {
        Position = position;
        Type = type;
    }
}
