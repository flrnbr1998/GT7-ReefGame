using System;
using System.Collections.Generic;

public class CoralUnlockService : ICoralUnlockService
{
    public const CoralType StartCoral = CoralType.BubbleCoral;

    public event Action<CoralType> OnCoralUnlocked;
    public event Action OnUnlocksRestored;

    private readonly HashSet<CoralType> _unlocked = new HashSet<CoralType> { StartCoral };

    public IReadOnlyCollection<CoralType> Unlocked => _unlocked;

    public bool IsUnlocked(CoralType coralType) => _unlocked.Contains(coralType);

    public void Unlock(CoralType coralType)
    {
        if (_unlocked.Add(coralType))
            OnCoralUnlocked?.Invoke(coralType);
    }

    public void Restore(IEnumerable<CoralType> unlocked)
    {
        _unlocked.Clear();
        _unlocked.Add(StartCoral);
        if (unlocked != null)
            foreach (CoralType type in unlocked)
                if (Enum.IsDefined(typeof(CoralType), type)) _unlocked.Add(type);
        OnUnlocksRestored?.Invoke();
    }
}
