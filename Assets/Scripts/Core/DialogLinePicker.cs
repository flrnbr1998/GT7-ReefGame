using System.Collections.Generic;

// Picks a random line of an animal's personality for a situation, never the same line twice in a row.
public sealed class DialogLinePicker
{
    private readonly System.Random _random;
    private readonly Dictionary<(AnimalType, DialogSituation), string> _last =
        new Dictionary<(AnimalType, DialogSituation), string>();
    private readonly List<string> _candidates = new List<string>();

    public DialogLinePicker(System.Random random = null)
    {
        _random = random ?? new System.Random();
    }

    public string Pick(AnimalType animal, AnimalPersonality personality, DialogSituation situation)
    {
        _candidates.Clear();
        foreach (string line in AnimalPersonality.LinesFor(personality, animal, situation))
            if (!string.IsNullOrWhiteSpace(line)) _candidates.Add(line);
        if (_candidates.Count == 0) return string.Empty;

        _last.TryGetValue((animal, situation), out string previous);
        if (_candidates.Count > 1) _candidates.Remove(previous);

        string picked = _candidates[_random.Next(_candidates.Count)];
        _last[(animal, situation)] = picked;
        return picked;
    }
}
