using System;
using UnityEngine;

public class WellnessService : IWellnessService, ISaveContributor
{
    public float Score { get; private set; } = 1f;
    public event Action<float> OnScoreChanged;

    private readonly WellnessConfig _config;

    public WellnessService(WellnessConfig config)
    {
        _config = config;
    }

    public void Recalculate(float coralCount, float trashCount)
    {
        if (coralCount <= 0 && trashCount <= 0) return;

        float newScore = 1f
            + coralCount * 0.01f * _config.coralValue
            - trashCount * 0.01f * _config.trashValue;

        Score = Mathf.Clamp(newScore, 0f, 2f);
        OnScoreChanged?.Invoke(Score);
    }

    // The score is derived from corals and trash and recalculated by RiffGameLoop; the saved value is the
    // starting point until then (and what the slot list shows).
    public void Capture(SaveGameData data) => data.wellnessScore = Score;

    public void Restore(SaveGameData data)
    {
        Score = Mathf.Clamp(data.wellnessScore, 0f, 2f);
        OnScoreChanged?.Invoke(Score);
    }
}
