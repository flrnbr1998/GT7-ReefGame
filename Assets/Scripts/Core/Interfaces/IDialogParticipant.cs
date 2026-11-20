using UnityEngine;

// An animal the player can talk to; the camera frames Anchor (body) and LookTarget (head / eye height).
public interface IDialogParticipant
{
    string DisplayName { get; }
    Transform Anchor { get; }
    Transform LookTarget { get; }
    void SetTalking(bool talking);
}
