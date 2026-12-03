// Player settings outside of any save slot (PlayerPrefs in the game).
public interface ISettingsStore
{
    float MasterVolume { get; set; }
    float MusicVolume { get; set; }
    bool Fullscreen { get; set; }
    // Multiplies the mouse look speed (1 = default).
    float MouseSensitivity { get; set; }
    bool InvertY { get; set; }
    // Writes and applies the values.
    void Save();
}
