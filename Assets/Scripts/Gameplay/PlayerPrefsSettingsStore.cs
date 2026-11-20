using UnityEngine;

// Settings live in PlayerPrefs, outside every save slot. Master volume drives AudioListener.volume; the music
// volume is stored for the audio layer to read (FMOD's music bus is not wired to it yet).
public class PlayerPrefsSettingsStore : ISettingsStore
{
    private const string MasterKey = "settings.masterVolume";
    private const string MusicKey = "settings.musicVolume";
    private const string FullscreenKey = "settings.fullscreen";

    public float MasterVolume { get; set; }
    public float MusicVolume { get; set; }
    public bool Fullscreen { get; set; }

    public PlayerPrefsSettingsStore()
    {
        MasterVolume = PlayerPrefs.GetFloat(MasterKey, 1f);
        MusicVolume = PlayerPrefs.GetFloat(MusicKey, 0.8f);
        Fullscreen = PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;
        Apply();
    }

    public void Save()
    {
        PlayerPrefs.SetFloat(MasterKey, Mathf.Clamp01(MasterVolume));
        PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(MusicVolume));
        PlayerPrefs.SetInt(FullscreenKey, Fullscreen ? 1 : 0);
        PlayerPrefs.Save();
        Apply();
    }

    private void Apply()
    {
        AudioListener.volume = Mathf.Clamp01(MasterVolume);
        if (Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
    }
}
