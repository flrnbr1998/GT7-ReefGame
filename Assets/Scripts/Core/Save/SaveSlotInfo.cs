using System;

// What the menu shows about a slot without loading the game.
public sealed class SaveSlotInfo
{
    public string SlotId { get; }
    public string PlayerName { get; }
    public PlayerAnimal Animal { get; }
    public DateTime CreatedUtc { get; }
    public DateTime LastPlayedUtc { get; }
    public double PlayTimeSeconds { get; }
    public float WellnessScore { get; }
    // Unreadable file, or written by a newer version of the game. The slot is listed so it can be deleted.
    public bool IsCorrupted { get; }
    public string Problem { get; }

    public SaveSlotInfo(string slotId, string playerName, PlayerAnimal animal, DateTime createdUtc,
                        DateTime lastPlayedUtc, double playTimeSeconds, float wellnessScore)
    {
        SlotId = slotId;
        PlayerName = playerName;
        Animal = animal;
        CreatedUtc = createdUtc;
        LastPlayedUtc = lastPlayedUtc;
        PlayTimeSeconds = playTimeSeconds;
        WellnessScore = wellnessScore;
    }

    private SaveSlotInfo(string slotId, string problem)
    {
        SlotId = slotId;
        PlayerName = string.Empty;
        IsCorrupted = true;
        Problem = problem;
    }

    public static SaveSlotInfo Corrupted(string slotId, string problem) => new SaveSlotInfo(slotId, problem);

    public static SaveSlotInfo From(SaveGameData data) => new SaveSlotInfo(
        data.slotId, data.player.name, data.player.animal,
        SaveTime.Parse(data.player.createdUtc), SaveTime.Parse(data.player.lastPlayedUtc),
        data.player.playTimeSeconds, data.wellnessScore);
}

public static class SaveTime
{
    public static string Format(DateTime utc) => utc.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture);

    public static DateTime Parse(string text) =>
        DateTime.TryParse(text, System.Globalization.CultureInfo.InvariantCulture,
                          System.Globalization.DateTimeStyles.RoundtripKind, out DateTime value)
            ? value.ToUniversalTime()
            : DateTime.MinValue;

    // "1 h 05 min" / "12 min" for slot lists.
    public static string FormatPlayTime(double seconds)
    {
        var span = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return span.TotalHours >= 1 ? $"{(int)span.TotalHours} h {span.Minutes:00} min" : $"{span.Minutes} min";
    }
}
