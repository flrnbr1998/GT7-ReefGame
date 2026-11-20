using System;

public class CoralCollectionService : ICoralCollectionService
{
    public int TotalCount { get; private set; }
    public event Action<CoralType, int> OnCoralCountChanged;

    private readonly int[] _counts = new int[Enum.GetValues(typeof(CoralType)).Length];

    public int GetCount(CoralType coralType) => _counts[(int)coralType];

    public void NotifyCoralPlanted(CoralType coralType)
    {
        int count = ++_counts[(int)coralType];
        TotalCount++;
        OnCoralCountChanged?.Invoke(coralType, count);
    }

    public void Reset()
    {
        TotalCount = 0;
        for (int i = 0; i < _counts.Length; i++)
        {
            if (_counts[i] == 0) continue;
            _counts[i] = 0;
            OnCoralCountChanged?.Invoke((CoralType)i, 0);
        }
    }
}
