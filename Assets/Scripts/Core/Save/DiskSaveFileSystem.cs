using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed class DiskSaveFileSystem : ISaveFileSystem
{
    private const string TempSuffix = ".tmp";
    private const string BackupSuffix = ".bak";
    private readonly string _folder;

    public DiskSaveFileSystem(string folder)
    {
        _folder = folder;
    }

    public IEnumerable<string> ListFiles(string extension)
    {
        if (!Directory.Exists(_folder)) yield break;
        foreach (string path in Directory.GetFiles(_folder, "*" + extension))
            yield return Path.GetFileName(path);
    }

    public bool Exists(string fileName) => File.Exists(PathOf(fileName));

    public string Read(string fileName) => File.ReadAllText(PathOf(fileName));

    public void WriteAtomic(string fileName, string content)
    {
        Directory.CreateDirectory(_folder);
        string target = PathOf(fileName);
        string temp = target + TempSuffix;
        File.WriteAllText(temp, content);
        if (File.Exists(target))
        {
            try
            {
                File.Replace(temp, target, null);
                return;
            }
            catch (System.PlatformNotSupportedException) { }
            catch (IOException e)
            {
                Debug.LogWarning($"[DiskSaveFileSystem] File.Replace failed ({e.Message}), falling back to copy.");
            }
            // Fallback keeps a backup until the new file is in place.
            string backup = target + BackupSuffix;
            File.Copy(target, backup, true);
            File.Copy(temp, target, true);
            File.Delete(temp);
            File.Delete(backup);
            return;
        }
        File.Move(temp, target);
    }

    public void Delete(string fileName)
    {
        string path = PathOf(fileName);
        if (File.Exists(path)) File.Delete(path);
    }

    private string PathOf(string fileName) => Path.Combine(_folder, fileName);
}

// JsonUtility keeps the format readable and needs no extra package; it throws on broken text.
public sealed class JsonSaveSerializer : ISaveSerializer
{
    public string Serialize(SaveGameData data) => JsonUtility.ToJson(data, true);

    public SaveGameData Deserialize(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new System.FormatException("empty save file");
        SaveGameData data = JsonUtility.FromJson<SaveGameData>(text);
        if (data == null) throw new System.FormatException("not a save file");
        return data;
    }
}
