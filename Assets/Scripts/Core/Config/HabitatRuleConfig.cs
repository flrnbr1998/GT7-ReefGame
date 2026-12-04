using System;
using System.Collections.Generic;
using UnityEngine;

public enum HabitatMatchKind
{
    // Any placed decor.
    Any = 0,
    // One of the listed decor ids (DecorId.Matches).
    DecorIds = 1,
    // Decor whose catalog category is this one (DecorCoralCatalog.Entry.category).
    Category = 2,
}

// Which decor a habitat anchor or requirement accepts, plus how the progress text names it.
[Serializable]
public class HabitatMatch
{
    public HabitatMatchKind kind;
    public List<string> decorIds = new List<string>();
    public string category;
    [Tooltip("Progress text, one piece (\"Schwamm\"). Empty = catalog name / category noun.")]
    public string nounSingular;
    [Tooltip("Progress text, several pieces (\"Schwämme\"). Empty = singular.")]
    public string nounPlural;

    public static HabitatMatch Any() => new HabitatMatch { kind = HabitatMatchKind.Any };

    public static HabitatMatch Ids(string singular, string plural, params string[] ids) => new HabitatMatch
    {
        kind = HabitatMatchKind.DecorIds, decorIds = new List<string>(ids), nounSingular = singular, nounPlural = plural,
    };

    public static HabitatMatch OfCategory(string category) =>
        new HabitatMatch { kind = HabitatMatchKind.Category, category = category };
}

[Serializable]
public class HabitatRequirement
{
    public HabitatMatch match = HabitatMatch.Any();
    [Tooltip("Pieces in the radius that must match (the anchor counts when it matches).")]
    [Min(1)] public int minCount = 1;

    public HabitatRequirement() { }

    public HabitatRequirement(HabitatMatch match, int minCount)
    {
        this.match = match;
        this.minCount = minCount;
    }
}

// When one species moves into a decor garden: an anchor piece and what has to stand around it.
[Serializable]
public class HabitatRecipe
{
    public HabitatSpecies species;
    [Tooltip("The piece the habitat forms around (its identity is species + this piece's handle).")]
    public HabitatMatch anchor = HabitatMatch.Any();
    [Tooltip("All must hold for the placed decor within radius (horizontal, around the anchor; the anchor counts).")]
    public List<HabitatRequirement> requirements = new List<HabitatRequirement>();
    [Tooltip("At least this many different decor ids within radius (0 = no condition).")]
    [Min(0)] public int minDistinctIds;
    [Tooltip("Each of these categories needs at least one piece within radius.")]
    public List<string> requiredCategories = new List<string>();
    [Min(0.5f)] public float radius = 8f;
    [Tooltip("Below this reef state the recipe is never met.")]
    public ReefState minReefState = ReefState.Degraded;
    [Tooltip("The recipe must hold this long without a break before the residents move in (s).")]
    [Min(0f)] public float moveInSeconds = 20f;
    [Tooltip("Added to the wellness score while inhabited (sum capped by maxHabitatBonus).")]
    [Min(0f)] public float wellnessBonus = 0.01f;
}

[Serializable]
public class HabitatRuleSettings
{
    public List<HabitatRecipe> recipes = new List<HabitatRecipe>();
    [Tooltip("An inhabited habitat whose recipe fails is left only after this long (s) — taking a piece up in the " +
             "build mode and setting it down again does not drive the residents away.")]
    [Min(0f)] public float moveOutSeconds = 15f;
    [Min(1)] public int maxHabitatsPerSpecies = 4;
    [Tooltip("Residents of all habitats together (group size from HabitatSpeciesCatalog.groupSizeMax, 1 without it).")]
    [Min(1)] public int maxResidents = 80;
    [Tooltip("The wellness bonus of all inhabited habitats together never exceeds this — cleaning up stays the main way.")]
    [Min(0f)] public float maxHabitatBonus = 0.15f;
    [Tooltip("How often the habitat director ticks the timers (s).")]
    [Min(0.02f)] public float evaluateInterval = 0.5f;

    public HabitatRecipe Find(HabitatSpecies species)
    {
        if (recipes == null) return null;
        foreach (HabitatRecipe recipe in recipes)
            if (recipe != null && recipe.species == species) return recipe;
        return null;
    }

    // The one source of the default recipes (00-overview). Requirements count the anchor when it matches them.
    public static HabitatRuleSettings CreateDefaults()
    {
        const string soft = DecorCoralCatalog.SoftCorals;
        const string stony = DecorCoralCatalog.StonyCorals;
        const string sponges = DecorCoralCatalog.SpongesAndFans;
        return new HabitatRuleSettings
        {
            recipes = new List<HabitatRecipe>
            {
                new HabitatRecipe
                {
                    species = HabitatSpecies.Bluegill, anchor = HabitatMatch.Any(),
                    requirements = { new HabitatRequirement(HabitatMatch.Any(), 2) },
                    radius = 8f, moveInSeconds = 20f, wellnessBonus = 0.01f,
                },
                new HabitatRecipe
                {
                    species = HabitatSpecies.Clownfish,
                    anchor = HabitatMatch.Ids("Gehirnkoralle", "Gehirnkorallen", "gehirnkoralle"),
                    requirements = { new HabitatRequirement(HabitatMatch.Ids("Schwamm", "Schwämme", "schwamm_lang", "schwamm_kurz"), 1) },
                    radius = 6f, moveInSeconds = 20f, wellnessBonus = 0.02f,
                },
                new HabitatRecipe
                {
                    species = HabitatSpecies.YellowTang, anchor = HabitatMatch.OfCategory(stony),
                    requirements = { new HabitatRequirement(HabitatMatch.OfCategory(stony), 3) },
                    radius = 10f, moveInSeconds = 30f, wellnessBonus = 0.02f,
                },
                new HabitatRecipe
                {
                    species = HabitatSpecies.FireflySquid,
                    anchor = HabitatMatch.Ids("Elfenbeinbusch", "Elfenbeinbüsche", "elfenbeinbusch"),
                    requirements = { new HabitatRequirement(HabitatMatch.OfCategory(soft), 2) },
                    radius = 8f, moveInSeconds = 30f, wellnessBonus = 0.03f,
                },
                new HabitatRecipe
                {
                    species = HabitatSpecies.MantaRay,
                    anchor = HabitatMatch.Ids("Plattenkoralle", "Plattenkorallen", "plattenkoralle"),
                    requirements = { new HabitatRequirement(HabitatMatch.OfCategory(soft), 4) },
                    radius = 15f, minReefState = ReefState.Recovering, moveInSeconds = 60f, wellnessBonus = 0.04f,
                },
                new HabitatRecipe
                {
                    species = HabitatSpecies.Hammerhead, anchor = HabitatMatch.Any(),
                    requirements = { new HabitatRequirement(HabitatMatch.Any(), 8) },
                    requiredCategories = { soft, stony, sponges },
                    radius = 20f, minReefState = ReefState.Restored, moveInSeconds = 90f, wellnessBonus = 0.05f,
                },
                new HabitatRecipe
                {
                    species = HabitatSpecies.Myllokunmingia,
                    anchor = HabitatMatch.Ids("Pilzkoralle", "Pilzkorallen", "pilzkoralle"),
                    requirements =
                    {
                        new HabitatRequirement(HabitatMatch.Any(), 10),
                        new HabitatRequirement(HabitatMatch.Ids("Kleine Euphyllia", "Kleine Euphyllien", "euphyllia_klein"), 1),
                        new HabitatRequirement(HabitatMatch.Ids("Euphyllia-Spitze", "Euphyllia-Spitzen", "euphyllia_spitze"), 1),
                    },
                    minDistinctIds = 6,
                    radius = 15f, minReefState = ReefState.Restored, moveInSeconds = 300f, wellnessBonus = 0.05f,
                },
            },
        };
    }
}

// Rules for when residents move into decor gardens (Riff → Setup Habitats). Without the asset: CreateDefaults + warning.
[CreateAssetMenu(fileName = "HabitatRuleConfig", menuName = "Riff/Habitat Rule Config")]
public class HabitatRuleConfig : ScriptableObject
{
    // Bump when a default changes in a way existing assets should pick up (like TrashLocatorConfig.revision).
    public const int CurrentRevision = 1;

    public int revision = CurrentRevision;
    public HabitatRuleSettings settings = HabitatRuleSettings.CreateDefaults();

    public static HabitatRuleSettings CreateDefaults() => HabitatRuleSettings.CreateDefaults();

    public static HabitatRuleSettings SettingsOrDefault(HabitatRuleConfig config) =>
        config != null && config.settings != null && config.settings.recipes != null
            ? config.settings
            : HabitatRuleSettings.CreateDefaults();
}
