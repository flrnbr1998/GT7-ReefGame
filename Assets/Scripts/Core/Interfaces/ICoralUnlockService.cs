using System;
using System.Collections.Generic;

public interface ICoralUnlockService
{
    event Action<CoralType> OnCoralUnlocked;
    // Fired after Restore replaced the whole set (loading a save); OnCoralUnlocked stays silent then.
    event Action OnUnlocksRestored;

    IReadOnlyCollection<CoralType> Unlocked { get; }

    bool IsUnlocked(CoralType coralType);
    void Unlock(CoralType coralType);
    // Replaces the set; BubbleCoral, the start coral, is always unlocked.
    void Restore(IEnumerable<CoralType> unlocked);
}
