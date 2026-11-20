using System;
using UnityEngine;

// Registry of everything E can reach and the single choice between them (rule: InteractionPriority).
public interface IInteractionService
{
    IInteractable Focused { get; }
    event Action<IInteractable> OnFocusChanged;

    void Register(IInteractable interactable);
    void Unregister(IInteractable interactable);

    // allowed = false (movement locked: dialog, inventory, trade menu) clears the focus.
    IInteractable UpdateFocus(Vector3 playerPosition, bool allowed);
    // Uses the focused interactable; false if there is none.
    bool InteractFocused();
}
