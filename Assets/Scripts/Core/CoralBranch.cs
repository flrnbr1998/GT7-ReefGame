using UnityEngine;

// One straight tube piece of a procedural coral skeleton (wild coral: a whole branch, staghorn: one segment).
public readonly struct CoralBranch
{
    public readonly Vector3 Start;
    public readonly Vector3 Direction;
    public readonly float Length;
    public readonly float StartRadius;
    public readonly float EndRadius;
    public readonly int Level;
    public readonly int ParentIndex;
    public readonly bool IsTip;

    public CoralBranch(Vector3 start, Vector3 direction, float length, float startRadius, float endRadius,
        int level, int parentIndex, bool isTip)
    {
        Start = start;
        Direction = direction;
        Length = length;
        StartRadius = startRadius;
        EndRadius = endRadius;
        Level = level;
        ParentIndex = parentIndex;
        IsTip = isTip;
    }

    public Vector3 End => Start + Direction * Length;
}
