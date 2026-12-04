using UnityEngine;

// The wellness formula in one place, plus the balance arithmetic behind its defaults.
//   wellness = 1 + corals · 0.01 · coralValue − lying trash · 0.01 · trashValue + habitat bonus, clamped to [0, 2]
// Without natural growth every coral is crafted (2–3 trash) or grown from a seed, so a coral is worth three
// pieces of trash (3 vs 2): Kalle (1.2) needs ~14 corals, Selma (1.4) ~20, Mira (1.6) ~27 and the hold quest
// manta_01 (1.65) ~29 with ten pieces of trash lying around — reachable in roughly 30–45 minutes with the story
// rewards (~26 seedlings over the three chains) and the seeds of grown corals. The 25 pieces of start trash put a
// fresh reef at 0.5 (Degraded, bleaching), clearing them alone brings it back to 1.0.
// Inhabited decor habitats add a small bonus (IHabitatService.WellnessBonus, 0.01–0.05 each), capped at 0.15 —
// worth about five corals, so cleaning up and planting stay the main way.
public static class WellnessBalance
{
    public const float DefaultCoralValue = 3f;
    public const float DefaultTrashValue = 2f;

    public static float Compute(float coralCount, float trashCount, float coralValue, float trashValue, float habitatBonus) =>
        Mathf.Clamp(1f + coralCount * 0.01f * coralValue - trashCount * 0.01f * trashValue + Mathf.Max(0f, habitatBonus), 0f, 2f);

    // Corals needed to reach a score while lyingTrash pieces lie in the reef (0 when already reached).
    public static int CoralsNeeded(float targetScore, int lyingTrash, float coralValue, float trashValue)
    {
        if (coralValue <= 0f) return int.MaxValue;
        float missing = targetScore - 1f + Mathf.Max(0, lyingTrash) * 0.01f * trashValue;
        return missing <= 0f ? 0 : Mathf.CeilToInt(missing / (0.01f * coralValue) - 1e-4f);
    }
}
