using System.Collections.Generic;

// The few file operations the save system needs, by file name inside the save folder, so EditMode tests
// run without touching the disk (DiskSaveFileSystem is the real one).
public interface ISaveFileSystem
{
    IEnumerable<string> ListFiles(string extension);
    bool Exists(string fileName);
    string Read(string fileName);
    // Never leaves a half-written file behind: write to a temp file, then replace.
    void WriteAtomic(string fileName, string content);
    void Delete(string fileName);
}

// Turns save data into text and back; throws on unreadable text.
public interface ISaveSerializer
{
    string Serialize(SaveGameData data);
    SaveGameData Deserialize(string text);
}

// Name and animal of the active save, for everything that shows or uses them (character panel, dialogs, avatar).
public interface IPlayerProfile
{
    string PlayerName { get; }
    PlayerAnimal Animal { get; }
    PlayerLook Look { get; }
}

// Moving between the main menu and the game, and quitting.
public interface ISceneFlow
{
    bool CanReturnToMainMenu { get; }
    void StartGame();
    void ReturnToMainMenu();
    void Quit();
}
