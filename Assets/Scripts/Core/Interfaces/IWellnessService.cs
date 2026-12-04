using System;

public interface IWellnessService
{
    float Score { get; }
    event Action<float> OnScoreChanged;

    // habitatBonus: IHabitatService.WellnessBonus (already capped).
    void Recalculate(float coralCount, float trashCount, float habitatBonus);
}
