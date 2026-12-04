using System;
using System.Collections.Generic;
using System.Globalization;

public enum CharacterRow { Name, Animal, Size, Tint }

// The state of the character creation screen as plain data: rows, values, stepping and validation.
public sealed class CharacterCreation
{
    public const float ScaleStep = 0.05f;
    public const float HueStep = 1f / 24f;
    private static readonly PlayerAnimal[] Animals = (PlayerAnimal[])Enum.GetValues(typeof(PlayerAnimal));

    public static readonly IReadOnlyList<CharacterRow> Rows =
        new[] { CharacterRow.Name, CharacterRow.Animal, CharacterRow.Size, CharacterRow.Tint };

    public string Name { get; set; } = string.Empty;
    public PlayerAnimal Animal { get; private set; } = PlayerAnimal.Fish;
    public PlayerLook Look { get; private set; } = PlayerLook.Default;

    public void Reset()
    {
        Name = string.Empty;
        Animal = PlayerAnimal.Fish;
        Look = PlayerLook.Default;
    }

    // direction -1 / +1; returns whether anything changed. The tint row runs "aus" → hues → "aus".
    public bool Step(CharacterRow row, int direction)
    {
        if (direction == 0) return false;
        PlayerLook look = Look;
        switch (row)
        {
            case CharacterRow.Animal:
                int index = Array.IndexOf(Animals, Animal);
                Animal = Animals[(index + direction + Animals.Length) % Animals.Length];
                return true;
            case CharacterRow.Size:
                float scale = (float)Math.Round(Math.Min(PlayerLook.MaxScale, Math.Max(PlayerLook.MinScale, look.scale + direction * ScaleStep)), 2);
                if (Math.Abs(scale - look.scale) < 1e-4f) return false;
                look.scale = scale;
                break;
            case CharacterRow.Tint:
                if (!look.tinted)
                {
                    look.tinted = true;
                    look.hue = direction > 0 ? 0f : 1f - HueStep;
                }
                else
                {
                    float hue = look.hue + direction * HueStep;
                    if (hue < -1e-4f || hue > 1f - HueStep * 0.5f) look.tinted = false;
                    else look.hue = Math.Max(0f, hue);
                }
                break;
            default:
                return false;
        }
        Look = look.Normalized();
        return true;
    }

    // Empty = valid.
    public string Validate() =>
        string.IsNullOrWhiteSpace(Name) ? "Bitte gib deinem Charakter einen Namen." : string.Empty;

    public string Value(CharacterRow row) => row switch
    {
        CharacterRow.Name   => Name,
        CharacterRow.Animal => PlayerAnimalNames.DisplayName(Animal),
        CharacterRow.Size   => Math.Round(Look.scale * 100f).ToString(CultureInfo.InvariantCulture) + " %",
        CharacterRow.Tint   => Look.tinted ? Math.Round(Look.hue * 360f).ToString(CultureInfo.InvariantCulture) + "°" : "Natürlich",
        _                   => string.Empty,
    };

    // 0–1 for the slider rows, -1 = no slider.
    public float Slider(CharacterRow row) => row switch
    {
        CharacterRow.Size => (Look.scale - PlayerLook.MinScale) / (PlayerLook.MaxScale - PlayerLook.MinScale),
        CharacterRow.Tint => Look.tinted ? Look.hue : 0f,
        _                 => -1f,
    };

    public static string Label(CharacterRow row) => row switch
    {
        CharacterRow.Name   => "NAME",
        CharacterRow.Animal => "TIER",
        CharacterRow.Size   => "GRÖSSE",
        CharacterRow.Tint   => "FARBTON",
        _                   => row.ToString().ToUpperInvariant(),
    };
}
