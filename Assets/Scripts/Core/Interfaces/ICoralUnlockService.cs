using System;

public interface ICoralUnlockService
{
    event Action<CoralType> OnCoralUnlocked;

    bool IsUnlocked(CoralType coralType);
    void Unlock(CoralType coralType);
}
