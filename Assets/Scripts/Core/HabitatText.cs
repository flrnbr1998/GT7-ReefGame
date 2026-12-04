using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

// Every player-facing habitat text in one place (pure): move-in / move-out / discovery notifications, the recipe
// hint of the collection tooltip, the build-mode progress line, the overview bonus and the map note.
// Only characters the UI fonts have (FontCharset.Baked): no ✓, the dash and the German quotes are baked.
public static class HabitatText
{
    public const string ResidentsName = "Bewohner";

    private enum Genus { Feminine, Masculine, Neuter }

    private static Genus GroupGenus(HabitatSpecies species) => species switch
    {
        HabitatSpecies.Clownfish      => Genus.Feminine,   // die Familie
        HabitatSpecies.FireflySquid   => Genus.Feminine,   // die Gruppe
        HabitatSpecies.Myllokunmingia => Genus.Feminine,   // die Fischgruppe
        HabitatSpecies.Hammerhead     => Genus.Neuter,     // das Paar
        _                             => Genus.Masculine,  // der Schwarm, der Riffmanta
    };

    // "Eine Clownfisch-Familie", "Ein Sonnenbarsch-Schwarm"
    public static string IndefiniteGroup(HabitatSpecies species) =>
        (GroupGenus(species) == Genus.Feminine ? "Eine " : "Ein ") + HabitatSpeciesNames.GroupName(species);

    // "Die Clownfisch-Familie", "Der Sonnenbarsch-Schwarm", "Das Hammerhai-Paar"
    public static string DefiniteGroup(HabitatSpecies species)
    {
        string article = GroupGenus(species) switch
        {
            Genus.Feminine => "Die ",
            Genus.Neuter   => "Das ",
            _              => "Der ",
        };
        return article + HabitatSpeciesNames.GroupName(species);
    }

    // "Eine Clownfisch-Familie ist bei deiner Gehirnkoralle eingezogen – Zone „Westlicher Riffsaum“".
    // The zone name carries its own adjective ending, so it stands in quotes instead of behind an article
    // (as in the quest texts). Without an anchor name: "… ist in deinen Deko-Garten eingezogen".
    public static string MovedIn(HabitatSpecies species, string anchorName, string zoneName)
    {
        var text = new StringBuilder(IndefiniteGroup(species)).Append(" ist ");
        if (string.IsNullOrWhiteSpace(anchorName)) text.Append("in deinen Deko-Garten");
        else text.Append("bei ").Append(Possessive(anchorName.Trim()));
        text.Append(" eingezogen");
        if (!string.IsNullOrWhiteSpace(zoneName)) text.Append(" – Zone „").Append(zoneName.Trim()).Append('“');
        return text.ToString();
    }

    public static string Discovered(HabitatSpecies species) => "Neue Art entdeckt: " + HabitatSpeciesNames.DisplayName(species);

    // Shown together with the move-in, discovery first (one notification would hide the other).
    public static string DiscoveredMovedIn(HabitatSpecies species, string movedIn) => Discovered(species) + "\n" + movedIn;

    public static string Vacated(HabitatSpecies species) => DefiniteGroup(species) + " ist weitergezogen";

    // Dative with "dein": "deiner Gehirnkoralle", "deinem Elfenbeinbusch", "deiner Kleinen Euphyllia",
    // "deinem Langen Schwamm", "deiner Weichkoralle III". Genus from the noun's ending (-e/-a feminine), good enough
    // for the decor names; a leading adjective takes the weak dative ending.
    public static string Possessive(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "deinem Deko-Stück";
        string[] words = name.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        int noun = words.Length - 1;
        while (noun > 0 && IsNumeral(words[noun])) noun--;
        string nounWord = words[noun].ToLowerInvariant();
        bool feminine = nounWord.EndsWith("e") || nounWord.EndsWith("a");

        for (int i = 0; i < noun; i++)
        {
            string word = words[i];
            if (word.Length < 3 || !char.IsUpper(word[0])) continue;
            if (word.EndsWith("er")) words[i] = word.Substring(0, word.Length - 2) + "en";
            else if (word.EndsWith("e")) words[i] = word + "n";
        }
        return (feminine ? "deiner " : "deinem ") + string.Join(" ", words);
    }

    private static bool IsNumeral(string word)
    {
        if (word.Length == 0) return false;
        foreach (char c in word)
            if (c != 'I' && c != 'V' && c != 'X' && !char.IsDigit(c)) return false;
        return true;
    }

    // "Braucht: Gehirnkoralle + Schwamm in 6 m" — the recipe as a hint in the collection tooltip, also for species
    // not discovered yet (discovering is trying things out, not guessing). The reef-state condition is appended:
    // "… · ab Riff-Zustand „Erholt sich“".
    public static string RecipeHint(HabitatRecipe recipe, Func<string, string> displayName)
    {
        if (recipe == null) return string.Empty;
        var named = new List<string>();
        var totals = new List<string>();

        bool anchorAny = recipe.anchor == null || recipe.anchor.kind == HabitatMatchKind.Any;
        string anchorKey = anchorAny ? null : HabitatRules.MatchKey(recipe.anchor);
        bool anchorListed = false;

        if (recipe.requirements != null)
            foreach (HabitatRequirement requirement in recipe.requirements)
            {
                if (requirement?.match == null) continue;
                int count = Math.Max(1, requirement.minCount);
                string noun = HabitatRules.Noun(requirement.match, count, displayName);
                string piece = count == 1 ? noun : count + " " + noun;
                if (requirement.match.kind == HabitatMatchKind.Any)
                {
                    // Bluegill: "2 Deko-Stücke"; with a named anchor the total includes it.
                    if (anchorAny) named.Add(piece);
                    else totals.Add("insgesamt " + piece);
                    continue;
                }
                if (anchorKey != null && HabitatRules.MatchKey(requirement.match) == anchorKey)
                {
                    // Doktorfisch: the anchor is one of the "3 Steinkorallen".
                    named.Add(piece);
                    anchorListed = true;
                    continue;
                }
                named.Add(piece);
            }

        if (!anchorAny && !anchorListed) named.Insert(0, HabitatRules.Noun(recipe.anchor, 1, displayName));

        var text = new StringBuilder("Braucht: ");
        text.Append(named.Count > 0 ? string.Join(" + ", named) : HabitatRules.Noun(HabitatMatch.Any(), 1, displayName));
        foreach (string total in totals) text.Append(", ").Append(total);
        if (recipe.minDistinctIds > 0) text.Append(", ").Append(recipe.minDistinctIds).Append(" verschiedene Sorten");
        if (recipe.requiredCategories != null && recipe.requiredCategories.Count > 0)
        {
            var categories = new List<string>();
            foreach (string category in recipe.requiredCategories)
                if (!string.IsNullOrWhiteSpace(category)) categories.Add(DecorCoralCatalog.CategoryName(category));
            if (categories.Count > 0) text.Append(" aus allen Kategorien (").Append(string.Join(", ", categories)).Append(')');
        }
        text.Append(" in ").Append(Metres(recipe.radius));
        if (recipe.minReefState > ReefState.Degraded)
            text.Append(" · ab Riff-Zustand „").Append(ReefStateLabels.Name(recipe.minReefState)).Append('“');
        return text.ToString();
    }

    // "+0,05 Wellness" (German decimal comma without relying on a de-DE culture, like MouseSensitivity).
    public static string Bonus(float bonus) =>
        "+" + Math.Max(0f, bonus).ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " Wellness";

    // Map note: "1 Lebensraum bewohnt", "3 Lebensräume bewohnt"; empty for none (the note stays short).
    public static string InhabitedCount(int count) =>
        count <= 0 ? string.Empty : count == 1 ? "1 Lebensraum bewohnt" : count + " Lebensräume bewohnt";

    // Build-mode line for the piece at the preview spot (progress from IHabitatService.Progress, sorted there):
    //  1. the piece completes a recipe            → "Lebensraum: Clownfisch-Familie – entsteht hier"
    //  2. the piece counts, something still lacks → "Clownfisch-Familie: noch 1 Schwamm" (fewest missing first)
    //  3. the piece joins a fulfilled recipe       → "Lebensraum: Clownfisch-Familie – bewohnt" / "– erfüllt"
    //  4. otherwise                                → empty (the line hides).
    public static string ProgressHint(IReadOnlyList<HabitatProgress> progress, out bool fulfilled)
    {
        fulfilled = false;
        if (progress == null) return string.Empty;
        foreach (HabitatProgress entry in progress)
            if (entry != null && entry.IsFulfilled && !entry.WasFulfilled)
            {
                fulfilled = true;
                return "Lebensraum: " + HabitatSpeciesNames.GroupName(entry.Species) + " – entsteht hier";
            }
        foreach (HabitatProgress entry in progress)
            if (entry != null && entry.HypotheticalCounts && !entry.IsFulfilled)
                return HabitatSpeciesNames.GroupName(entry.Species) + ": " + entry.Text;
        foreach (HabitatProgress entry in progress)
            if (entry != null && entry.HypotheticalCounts && entry.IsFulfilled)
            {
                fulfilled = true;
                bool inhabited = entry.Existing != null && entry.Existing.IsInhabited;
                return "Lebensraum: " + HabitatSpeciesNames.GroupName(entry.Species) + (inhabited ? " – bewohnt" : " – erfüllt");
            }
        return string.Empty;
    }

    private static string Metres(float metres) =>
        Math.Round(metres, 1).ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',') + " m";
}
