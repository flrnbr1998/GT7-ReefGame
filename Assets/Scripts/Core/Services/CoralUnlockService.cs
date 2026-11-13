using System;
using System.Collections.Generic;

public class CoralUnlockService : ICoralUnlockService
{
    public event Action<CoralType> OnCoralUnlocked;

    private readonly HashSet<CoralType> _unlocked = new HashSet<CoralType> { CoralType.BubbleCoral };

    public bool IsUnlocked(CoralType coralType) => _unlocked.Contains(coralType);

    public void Unlock(CoralType coralType)
    {
        if (_unlocked.Add(coralType))
            OnCoralUnlocked?.Invoke(coralType);
    }
}
