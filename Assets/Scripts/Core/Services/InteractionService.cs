using System;
using System.Collections.Generic;
using UnityEngine;

public class InteractionService : IInteractionService
{
    private readonly List<IInteractable> _interactables = new List<IInteractable>();

    public IInteractable Focused { get; private set; }
    public event Action<IInteractable> OnFocusChanged;

    public void Register(IInteractable interactable)
    {
        if (interactable != null && !_interactables.Contains(interactable)) _interactables.Add(interactable);
    }

    public void Unregister(IInteractable interactable)
    {
        if (!_interactables.Remove(interactable)) return;
        if (Focused == interactable) SetFocus(null);
    }

    public IInteractable UpdateFocus(Vector3 playerPosition, bool allowed)
    {
        SetFocus(allowed ? Select(_interactables, playerPosition) : null);
        return Focused;
    }

    public bool InteractFocused()
    {
        if (Focused == null) return false;
        Focused.Interact();
        return true;
    }

    public static IInteractable Select(IReadOnlyList<IInteractable> candidates, Vector3 playerPosition)
    {
        IInteractable best = null;
        float bestDistance = float.MaxValue, bestTieBreak = float.MaxValue;
        foreach (IInteractable candidate in candidates)
        {
            if (candidate == null || !candidate.TryGetReach(playerPosition, out float distance)) continue;
            float tieBreak = TieBreak(candidate, playerPosition, distance);
            if (best == null ||
                InteractionPriority.Beats(candidate.Kind, distance, tieBreak, best.Kind, bestDistance, bestTieBreak))
            {
                best = candidate;
                bestDistance = distance;
                bestTieBreak = tieBreak;
            }
        }
        return best;
    }

    private static float TieBreak(IInteractable candidate, Vector3 playerPosition, float distance)
    {
        if (!(candidate is IInteractionAnchor anchor)) return distance;
        Vector3 center = anchor.AnchorPosition;
        float dx = playerPosition.x - center.x, dz = playerPosition.z - center.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private void SetFocus(IInteractable focused)
    {
        if (Focused == focused) return;
        IInteractable previous = Focused;
        Focused = focused;
        previous?.SetFocused(false);
        focused?.SetFocused(true);
        OnFocusChanged?.Invoke(focused);
    }
}
