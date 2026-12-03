using System.Globalization;
using UnityEngine;

// Range and steps of the mouse look sensitivity setting, shared by the settings store and the menu.
public static class MouseSensitivity
{
    public const float Min = 0.2f;
    public const float Max = 3f;
    public const float Default = 1f;
    public const float StepSize = 0.1f;

    public static float Clamp(float value) => Mathf.Clamp(value, Min, Max);

    public static float Step(float value, int direction) =>
        Clamp(Mathf.Round((value + direction * StepSize) * 10f) / 10f);

    private static readonly float[] Presets = { 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f, 2.5f, 3f };

    // Next preset above the value, back to the first after the last (the pause menu's single button).
    public static float Cycle(float value)
    {
        foreach (float preset in Presets)
            if (preset > value + 1e-3f) return preset;
        return Presets[0];
    }

    // "1,25×" — German decimal comma without relying on a de-DE culture on the player.
    public static string Format(float value) =>
        Clamp(value).ToString("0.0#", CultureInfo.InvariantCulture).Replace('.', ',') + "×";

    // 0..1 for the menu slider.
    public static float Normalized(float value) => Mathf.InverseLerp(Min, Max, Clamp(value));
}
