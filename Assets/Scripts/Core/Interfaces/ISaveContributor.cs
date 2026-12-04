// A service with state that belongs in a save game. Each one writes and reads only its own section of
// SaveGameData, so the save system stays a dispatcher and no class knows every other one's state.
public interface ISaveContributor
{
    void Capture(SaveGameData data);
    // Called once after the scene's container is built, before any MonoBehaviour Start.
    void Restore(SaveGameData data);
}
