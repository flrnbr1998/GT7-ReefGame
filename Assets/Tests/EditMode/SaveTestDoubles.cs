using System;
using System.Collections.Generic;
using System.Linq;

internal sealed class MemorySaveFileSystem : ISaveFileSystem
{
    public readonly Dictionary<string, string> Files = new Dictionary<string, string>();
    public int Writes;

    public IEnumerable<string> ListFiles(string extension) =>
        Files.Keys.Where(f => f.EndsWith(extension, StringComparison.Ordinal)).ToList();

    public bool Exists(string fileName) => Files.ContainsKey(fileName);
    public string Read(string fileName) => Files[fileName];

    public void WriteAtomic(string fileName, string content)
    {
        Writes++;
        Files[fileName] = content;
    }

    public void Delete(string fileName) => Files.Remove(fileName);
}

// Keeps the data objects and hands out tokens; anything that is not a token counts as a damaged file. Keeps
// the save tests free of JsonUtility (native in Unity), which JsonSaveSerializerTests covers separately.
internal sealed class TokenSaveSerializer : ISaveSerializer
{
    private const string Prefix = "save#";
    private readonly List<SaveGameData> _stored = new List<SaveGameData>();

    public string Serialize(SaveGameData data)
    {
        _stored.Add(data);
        return Prefix + (_stored.Count - 1);
    }

    public SaveGameData Deserialize(string text)
    {
        if (text == null || !text.StartsWith(Prefix, StringComparison.Ordinal) ||
            !int.TryParse(text.Substring(Prefix.Length), out int index) || index < 0 || index >= _stored.Count)
            throw new FormatException("damaged");
        return _stored[index];
    }

    public string Store(SaveGameData data) => Serialize(data);
}

internal sealed class RecordingContributor : ISaveContributor
{
    public int Captures;
    public int Restores;
    public bool Throw;
    public string Value = "start";

    public void Capture(SaveGameData data)
    {
        Captures++;
        if (Throw) throw new InvalidOperationException("boom");
        data.player.name = Value;
    }

    public void Restore(SaveGameData data)
    {
        Restores++;
        if (Throw) throw new InvalidOperationException("boom");
        Value = data.player.name;
    }
}

internal sealed class SaveFakeWellness : IWellnessService
{
    public float Score { get; set; } = 1f;
    public event Action<float> OnScoreChanged;
    public void Recalculate(float coralCount, float trashCount, float habitatBonus) { }
    public void Set(float score)
    {
        Score = score;
        OnScoreChanged?.Invoke(score);
    }
}
