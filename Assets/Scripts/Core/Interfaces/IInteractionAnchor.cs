using UnityEngine;

// An interactable with a centre (a reef station): when two of the same rank are equally near, the one whose
// centre is horizontally nearer to the player wins — never the one that happened to register first.
public interface IInteractionAnchor
{
    Vector3 AnchorPosition { get; }
}
