using UnityEngine;

// Lives in Assets/Resources so the project-wide scope, created on demand from either scene, can load it.
[CreateAssetMenu(fileName = "SaveGameConfig", menuName = "Riff/Save Game Config")]
public class SaveGameConfig : ScriptableObject
{
    public const string ResourcesPath = "SaveGameConfig";

    [Range(1, 12)] public int maxSlots = 6;
    [Tooltip("Minutes between autosaves while playing. 0 = only on quest completion, menu and quit.")]
    [Min(0f)] public float autosaveMinutes = 3f;
    [Tooltip("Folder below Application.persistentDataPath.")]
    public string folderName = "saves";
    [Tooltip("Scene names for the scene flow; both must be in the build settings (Riff → Setup Save System).")]
    public string mainMenuScene = "MainMenu";
    public string gameScene = "Riff";

    public float AutosaveSeconds => autosaveMinutes * 60f;

    public static SaveGameConfig LoadOrDefault()
    {
        var config = Resources.Load<SaveGameConfig>(ResourcesPath);
        return config != null ? config : CreateInstance<SaveGameConfig>();
    }
}
