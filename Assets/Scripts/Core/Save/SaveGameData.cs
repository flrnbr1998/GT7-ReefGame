using System;
using System.Collections.Generic;
using UnityEngine;

// Everything one save slot stores, in a JsonUtility-friendly shape (public fields, lists, no dictionaries).
// Each ISaveContributor reads and writes only its own section.
[Serializable]
public class SaveGameData
{
    public const int CurrentVersion = 4;

    public int version = CurrentVersion;
    public string slotId = string.Empty;
    // False for a slot that was created but never saved from the game: contributors keep their start state.
    public bool hasGameState;

    public PlayerSaveData player = new PlayerSaveData();
    public float wellnessScore = 1f;

    public List<CountSaveData> trashCollected = new List<CountSaveData>();
    public List<CountSaveData> trashHeld = new List<CountSaveData>();

    public List<CoralCountSaveData> seedlings = new List<CoralCountSaveData>();
    public List<CoralType> unlockedCorals = new List<CoralType>();
    public List<CoralCountSaveData> coralsPlanted = new List<CoralCountSaveData>();
    public List<CoralSaveData> corals = new List<CoralSaveData>();

    public List<QuestSaveData> quests = new List<QuestSaveData>();
    public List<CountSaveData> tradesDone = new List<CountSaveData>();

    // Trash pieces lying in the reef when saved (positions are not stored); -1 = unknown (version 1 files).
    public int lyingTrash = -1;

    // Decor corals: crafted stock, lifetime crafted (collection tab) and the ones placed in the reef.
    public List<CountSaveData> decorStock = new List<CountSaveData>();
    public List<CountSaveData> decorCrafted = new List<CountSaveData>();
    public List<DecorSaveData> decorPlaced = new List<DecorSaveData>();

    // Version 4: habitat species seen so far and how often each moved in (collection). The habitats themselves are
    // not stored — they follow from decorPlaced.
    public List<HabitatSpeciesSaveData> habitatSpecies = new List<HabitatSpeciesSaveData>();
}

[Serializable]
public class PlayerSaveData
{
    public string name = PlayerAnimalNames.DefaultPlayerName;
    public PlayerAnimal animal = PlayerAnimal.Fish;
    // Files written before the look existed keep this default (JsonUtility leaves missing fields alone).
    public PlayerLook look = PlayerLook.Default;
    public bool hasPose;
    public Vector3 position;
    // Heading in radians around +Y (PlayerController._angle).
    public float heading;
    public double playTimeSeconds;
    // ISO 8601 round-trip strings ("o"); JsonUtility cannot store DateTime.
    public string createdUtc = string.Empty;
    public string lastPlayedUtc = string.Empty;
}

[Serializable]
public class CountSaveData
{
    public string id;
    public int count;

    public CountSaveData() { }
    public CountSaveData(string id, int count) { this.id = id; this.count = count; }
}

[Serializable]
public class CoralCountSaveData
{
    public CoralType type;
    public int count;

    public CoralCountSaveData() { }
    public CoralCountSaveData(CoralType type, int count) { this.type = type; this.count = count; }
}

[Serializable]
public class CoralSaveData
{
    // Index into TerrainSpawner.corals; the type is the fallback when the prefab list changed.
    public int prefabIndex;
    public CoralType type;
    public Vector3 position;
    public Quaternion rotation = Quaternion.identity;
    // Decomposed trash towards the next seed (version 2).
    public int decomposed;
    // Version 2 only: positions of the seed capsules lying next to the coral. Since version 3 seeds stay at the
    // coral (seedCount); SaveGameMigrations turns these into seeds, newer files leave the list empty.
    public List<Vector3> seeds = new List<Vector3>();
    // Version 3: seeds at the coral and the decomposed trash it holds for the harvest (trashId + pieces).
    public int seedCount;
    public List<CountSaveData> stash = new List<CountSaveData>();
}

[Serializable]
public class DecorSaveData
{
    public string id;
    public Vector3 position;
    public Quaternion rotation = Quaternion.identity;
    public float scale = 1f;
}

// A discovered habitat species (an entry exists only once it moved in at least once).
[Serializable]
public class HabitatSpeciesSaveData
{
    public HabitatSpecies species;
    public int timesMovedIn;

    public HabitatSpeciesSaveData() { }
    public HabitatSpeciesSaveData(HabitatSpecies species, int timesMovedIn)
    {
        this.species = species;
        this.timesMovedIn = timesMovedIn;
    }
}

[Serializable]
public class QuestSaveData
{
    public string questId;
    public string giverId;
    public QuestStatus status;
    public int progress;
}
