using System;
using UnityEngine;

// Purely visual tweaks chosen in character creation: model size and an optional colour tint.
[Serializable]
public struct PlayerLook
{
    public const float MinScale = 0.8f;
    public const float MaxScale = 1.25f;
    // Saturation of the tint colour and how much of it is mixed into the model's own colour.
    public const float TintSaturation = 0.6f;
    public const float TintStrength = 0.5f;

    [Range(MinScale, MaxScale)] public float scale;
    public bool tinted;
    [Range(0f, 1f)] public float hue;

    public static PlayerLook Default => new PlayerLook { scale = 1f };

    // default(PlayerLook) has scale 0; that and anything out of range is brought back.
    public PlayerLook Normalized() => new PlayerLook
    {
        scale = scale <= 0f ? 1f : Mathf.Clamp(scale, MinScale, MaxScale),
        tinted = tinted,
        hue = Mathf.Repeat(hue, 1f),
    };

    public Color TintColor => tinted
        ? Color.Lerp(Color.white, Color.HSVToRGB(hue, TintSaturation, 1f), TintStrength)
        : Color.white;
}
