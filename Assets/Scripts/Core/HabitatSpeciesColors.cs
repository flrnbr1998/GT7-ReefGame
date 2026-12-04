using UnityEngine;

// One colour per habitat species: planning-view rings and the map fallback glyph. Bright and distinct from each
// other on sand, rock and the parchment.
public static class HabitatSpeciesColors
{
    public static Color Of(HabitatSpecies species) => species switch
    {
        HabitatSpecies.Clownfish      => new Color(1.00f, 0.55f, 0.15f),
        HabitatSpecies.YellowTang     => new Color(1.00f, 0.88f, 0.20f),
        HabitatSpecies.Bluegill       => new Color(0.45f, 0.80f, 1.00f),
        HabitatSpecies.FireflySquid   => new Color(0.35f, 0.65f, 1.00f),
        HabitatSpecies.MantaRay       => new Color(0.75f, 0.55f, 1.00f),
        HabitatSpecies.Hammerhead     => new Color(0.70f, 0.80f, 0.85f),
        HabitatSpecies.Myllokunmingia => new Color(0.45f, 1.00f, 0.60f),
        _                             => Color.white,
    };

    public static Color Of(HabitatSpecies species, float alpha)
    {
        Color color = Of(species);
        color.a = Mathf.Clamp01(alpha);
        return color;
    }
}
