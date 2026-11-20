using System;
using System.Collections.Generic;
using UnityEngine;

// Slots are files "<slotId>.json" in the save folder. The service holds the active slot's data between
// scenes; the game scene attaches its contributors to capture into it and to restore from it.
public class SaveGameService : ISaveGameService, IPlayerProfile
{
    public const string FileExtension = ".json";
    public const string DevSlotId = "dev";
    private const string SlotPrefix = "slot_";

    private readonly ISaveFileSystem _files;
    private readonly ISaveSerializer _serializer;
    private readonly Func<DateTime> _utcNow;
    private readonly Action<string> _log;
    private readonly List<SaveSlotInfo> _slots = new List<SaveSlotInfo>();
    private readonly List<ISaveContributor> _contributors = new List<ISaveContributor>();

    public int MaxSlots { get; }
    public IReadOnlyList<SaveSlotInfo> Slots => _slots;
    public bool CanCreate => FreeSlotId() != null;

    public SaveSlotInfo ActiveSlot { get; private set; }
    public SaveGameData ActiveData { get; private set; }

    public string PlayerName => ActiveData?.player.name ?? PlayerAnimalNames.DefaultPlayerName;
    public PlayerAnimal Animal => ActiveData?.player.animal ?? PlayerAnimal.Fish;
    public PlayerLook Look => ActiveData != null ? ActiveData.player.look.Normalized() : PlayerLook.Default;

    public event Action OnSlotsChanged;
    public event Action<SaveSlotInfo> OnSaved;

    // utcNow and log are injectable so tests run without a clock and without Unity's logger.
    public SaveGameService(ISaveFileSystem files, ISaveSerializer serializer, int maxSlots,
                           Func<DateTime> utcNow = null, Action<string> log = null)
    {
        _log = log ?? Debug.LogWarning;
        _files = files;
        _serializer = serializer;
        MaxSlots = Mathf.Max(1, maxSlots);
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        RefreshSlots();
    }

    public void RefreshSlots()
    {
        _slots.Clear();
        foreach (string file in _files.ListFiles(FileExtension))
        {
            string slotId = file.Substring(0, file.Length - FileExtension.Length);
            if (slotId == DevSlotId) continue;
            _slots.Add(TryRead(slotId, out SaveGameData data, out string problem)
                ? SaveSlotInfo.From(data)
                : SaveSlotInfo.Corrupted(slotId, problem));
        }
        _slots.Sort((a, b) => b.LastPlayedUtc.CompareTo(a.LastPlayedUtc));
        OnSlotsChanged?.Invoke();
    }

    public SaveSlotInfo Create(string playerName, PlayerAnimal animal, PlayerLook? look = null)
    {
        string slotId = FreeSlotId();
        if (slotId == null) return null;
        SaveGameData data = NewData(slotId, playerName, animal);
        data.player.look = (look ?? PlayerLook.Default).Normalized();
        if (!Write(data)) return null;
        Activate(data);
        RefreshSlots();
        return ActiveSlot;
    }

    public bool Load(string slotId)
    {
        if (string.IsNullOrEmpty(slotId) || !TryRead(slotId, out SaveGameData data, out _)) return false;
        Activate(data);
        return true;
    }

    public bool Delete(string slotId)
    {
        if (string.IsNullOrEmpty(slotId) || !_files.Exists(FileName(slotId))) return false;
        _files.Delete(FileName(slotId));
        if (ActiveSlot != null && ActiveSlot.SlotId == slotId)
        {
            ActiveSlot = null;
            ActiveData = null;
        }
        RefreshSlots();
        return true;
    }

    public SaveSlotInfo LoadOrCreateDevSlot()
    {
        if (Load(DevSlotId)) return ActiveSlot;
        SaveGameData data = NewData(DevSlotId, "Dev", PlayerAnimal.Fish);
        Write(data);
        Activate(data);
        return ActiveSlot;
    }

    public void Attach(IEnumerable<ISaveContributor> contributors)
    {
        _contributors.Clear();
        if (contributors != null) _contributors.AddRange(contributors);
    }

    public void Detach() => _contributors.Clear();

    public void RestoreActive()
    {
        if (ActiveData == null || !ActiveData.hasGameState) return;
        foreach (ISaveContributor contributor in _contributors)
        {
            try
            {
                contributor.Restore(ActiveData);
            }
            catch (Exception e)
            {
                // One broken section must not take the rest of the save down with it.
                _log($"[SaveGameService] Restore failed in {contributor.GetType().Name}: {e}");
            }
        }
    }

    public bool Save()
    {
        if (ActiveData == null) return false;
        foreach (ISaveContributor contributor in _contributors)
        {
            try
            {
                contributor.Capture(ActiveData);
            }
            catch (Exception e)
            {
                _log($"[SaveGameService] Capture failed in {contributor.GetType().Name}: {e}");
            }
        }
        ActiveData.hasGameState = true;
        ActiveData.player.lastPlayedUtc = SaveTime.Format(_utcNow());
        if (!Write(ActiveData)) return false;

        ActiveSlot = SaveSlotInfo.From(ActiveData);
        if (ActiveData.slotId != DevSlotId) RefreshSlots();
        OnSaved?.Invoke(ActiveSlot);
        return true;
    }

    private SaveGameData NewData(string slotId, string playerName, PlayerAnimal animal)
    {
        string now = SaveTime.Format(_utcNow());
        var data = new SaveGameData { slotId = slotId };
        data.player.name = PlayerAnimalNames.SanitizeName(playerName);
        data.player.animal = Enum.IsDefined(typeof(PlayerAnimal), animal) ? animal : PlayerAnimal.Fish;
        data.player.createdUtc = now;
        data.player.lastPlayedUtc = now;
        return data;
    }

    private void Activate(SaveGameData data)
    {
        ActiveData = data;
        ActiveSlot = SaveSlotInfo.From(data);
    }

    private bool TryRead(string slotId, out SaveGameData data, out string problem)
    {
        data = null;
        problem = null;
        string file = FileName(slotId);
        if (!_files.Exists(file))
        {
            problem = "Datei fehlt";
            return false;
        }
        try
        {
            data = _serializer.Deserialize(_files.Read(file));
        }
        catch (Exception e)
        {
            problem = "Datei beschädigt";
            _log($"[SaveGameService] {file} is damaged: {e.Message}");
            return false;
        }
        if (SaveGameMigrations.Migrate(data) == SaveGameMigrations.Result.TooNew)
        {
            problem = "Neuere Spielversion";
            data = null;
            return false;
        }
        data.slotId = slotId;
        return true;
    }

    private bool Write(SaveGameData data)
    {
        try
        {
            _files.WriteAtomic(FileName(data.slotId), _serializer.Serialize(data));
            return true;
        }
        catch (Exception e)
        {
            _log($"[SaveGameService] Could not write {FileName(data.slotId)}: {e.Message}");
            return false;
        }
    }

    // Lowest free "slot_n"; damaged files still occupy their slot until deleted.
    private string FreeSlotId()
    {
        for (int i = 1; i <= MaxSlots; i++)
        {
            string id = SlotPrefix + i;
            if (!_files.Exists(FileName(id))) return id;
        }
        return null;
    }

    private static string FileName(string slotId) => slotId + FileExtension;
}
