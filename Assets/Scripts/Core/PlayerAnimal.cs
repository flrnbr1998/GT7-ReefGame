// The animal the player swims as. Only the look changes: movement stays PlayerController, the model is a
// stripped copy of the animal prefab (PlayerAvatarFactory). Append new values at the end — saves store the index.
public enum PlayerAnimal
{
    Fish,
    Crab,
    Turtle,
    MantaRay,
    Shark
}

public static class PlayerAnimalNames
{
    public const string DefaultPlayerName = "Riff-Taucher:in";
    public const int MaxNameLength = 20;

    public static string DisplayName(PlayerAnimal animal) => animal switch
    {
        PlayerAnimal.Fish     => "Fisch",
        PlayerAnimal.Crab     => "Krabbe",
        PlayerAnimal.Turtle   => "Schildkröte",
        PlayerAnimal.MantaRay => "Mantarochen",
        PlayerAnimal.Shark    => "Hai",
        _                     => animal.ToString(),
    };

    // Trimmed, without control characters, at most MaxNameLength; empty input gives the default name.
    public static string SanitizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return DefaultPlayerName;
        var builder = new System.Text.StringBuilder(name.Length);
        foreach (char c in name.Trim())
            if (!char.IsControl(c) && c != '{' && c != '}') builder.Append(c);
        string clean = builder.ToString().Trim();
        if (clean.Length > MaxNameLength) clean = clean.Substring(0, MaxNameLength).TrimEnd();
        return clean.Length == 0 ? DefaultPlayerName : clean;
    }
}
