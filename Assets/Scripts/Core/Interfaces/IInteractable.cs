using UnityEngine;

// Something the player can use with E (story quest NPC, courier animal, reef trade station).
// Interactables never read the key themselves — IInteractionService picks one, InteractionDirector presses it.
public interface IInteractable
{
    InteractionKind Kind { get; }

    // false = out of reach or busy (talking, no UI). distance: metres to the point the player talks to.
    bool TryGetReach(Vector3 playerPosition, out float distance);

    // Focused = E would reach this one; shows its prompt ("E – Tauschen", "[E] Sprechen").
    void SetFocused(bool focused);
    void Interact();
}
