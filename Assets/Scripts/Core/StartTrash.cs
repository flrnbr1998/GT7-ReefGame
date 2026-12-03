using UnityEngine;

// How much trash lies in the reef when the game scene starts. Trash positions are not saved: a fresh slot gets
// the start amount, a loaded one as many pieces as lay there when it was saved (capped), redistributed — so the
// reef never looks swept clean after loading and the wellness score does not jump.
public static class StartTrash
{
    // savedLying < 0 = unknown (files written before it was stored): treated like a fresh reef.
    public static int CountFor(bool hasGameState, int savedLying, int startCount, int maxRestored)
    {
        if (!hasGameState || savedLying < 0) return Mathf.Max(0, startCount);
        return Mathf.Clamp(savedLying, 0, Mathf.Max(0, maxRestored));
    }
}
