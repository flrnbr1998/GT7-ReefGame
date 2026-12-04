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

    // RiffGameLoop calls this whenever corals, lying trash or the habitat bonus change; an empty reef without trash is a plain 1.0.
    public void Recalculate(float coralCount, float trashCount, float habitatBonus)
    {
        float coralValue = _config != null ? _config.coralValue : WellnessBalance.DefaultCoralValue;
        float trashValue = _config != null ? _config.trashValue : WellnessBalance.DefaultTrashValue;
        float newScore = WellnessBalance.Compute(coralCount, trashCount, coralValue, trashValue, habitatBonus);
        if (Mathf.Approximately(newScore, Score)) return;
        Score = newScore;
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
