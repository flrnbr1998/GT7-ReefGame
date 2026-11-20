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
}
