// The one place where older save files are brought up to SaveGameData.CurrentVersion. Add a step per version;
// never change what an older step does, files of every version must still load.
public static class SaveGameMigrations
{
    public enum Result { UpToDate, Migrated, TooNew }

    public static Result Migrate(SaveGameData data)
    {
        if (data.version > SaveGameData.CurrentVersion) return Result.TooNew;
        if (data.version == SaveGameData.CurrentVersion) return Result.UpToDate;

        if (data.version < 1) MigrateFrom0(data);
        if (data.version < 2) MigrateFrom1(data);
        if (data.version < 3) MigrateFrom2(data);
        if (data.version < 4) MigrateFrom3(data);
        data.version = SaveGameData.CurrentVersion;
        return Result.Migrated;
    }

    // Version 0 = files written before the format had a version (JsonUtility leaves missing ints at 0):
    // no player section could be relied on, so name and animal fall back to the defaults.
    private static void MigrateFrom0(SaveGameData data)
    {
        data.player ??= new PlayerSaveData();
        data.player.name = PlayerAnimalNames.SanitizeName(data.player.name);
        if (!System.Enum.IsDefined(typeof(PlayerAnimal), data.player.animal)) data.player.animal = PlayerAnimal.Fish;
        data.trashCollected ??= new System.Collections.Generic.List<CountSaveData>();
        data.trashHeld ??= new System.Collections.Generic.List<CountSaveData>();
        data.seedlings ??= new System.Collections.Generic.List<CoralCountSaveData>();
        data.unlockedCorals ??= new System.Collections.Generic.List<CoralType>();
        data.coralsPlanted ??= new System.Collections.Generic.List<CoralCountSaveData>();
        data.corals ??= new System.Collections.Generic.List<CoralSaveData>();
        data.quests ??= new System.Collections.Generic.List<QuestSaveData>();
        data.tradesDone ??= new System.Collections.Generic.List<CountSaveData>();
    }

    // Version 1 = before crafting, decomposition and decor (Prompt 10): corals had no ecology state, the lying trash
    // was not counted and there was no decor. Saved corals keep loading (they were grown by the old natural growth);
    // seedlings stay as saved — the empty start stock only applies to new slots.
    private static void MigrateFrom1(SaveGameData data)
    {
        data.corals ??= new System.Collections.Generic.List<CoralSaveData>();
        foreach (CoralSaveData coral in data.corals)
        {
            if (coral == null) continue;
            coral.decomposed = 0;
            coral.seeds ??= new System.Collections.Generic.List<UnityEngine.Vector3>();
        }
        data.lyingTrash = -1;
        data.decorStock ??= new System.Collections.Generic.List<CountSaveData>();
        data.decorCrafted ??= new System.Collections.Generic.List<CountSaveData>();
        data.decorPlaced ??= new System.Collections.Generic.List<DecorSaveData>();
    }

    // Version 2 = seed capsules lay next to the coral and decomposed trash vanished (Prompt 10). Since version 3 the
    // coral keeps its seeds and a stash of decomposed trash for the harvest: every lying capsule becomes a seed at
    // its coral, the stash starts empty — nothing is paid out while loading.
    private static void MigrateFrom2(SaveGameData data)
    {
        data.corals ??= new System.Collections.Generic.List<CoralSaveData>();
        foreach (CoralSaveData coral in data.corals)
        {
            if (coral == null) continue;
            coral.seedCount = coral.seeds != null ? coral.seeds.Count : 0;
            coral.seeds = new System.Collections.Generic.List<UnityEngine.Vector3>();
            coral.stash = new System.Collections.Generic.List<CountSaveData>();
        }
    }

    // Version 3 = before habitats: no species discovered yet. Placed decor that already fulfils a recipe is inhabited
    // at once after loading (habitats are derived, not stored).
    private static void MigrateFrom3(SaveGameData data)
    {
        data.decorPlaced ??= new System.Collections.Generic.List<DecorSaveData>();
        data.habitatSpecies = new System.Collections.Generic.List<HabitatSpeciesSaveData>();
    }
}
