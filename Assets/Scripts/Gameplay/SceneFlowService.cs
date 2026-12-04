using UnityEngine;
using UnityEngine.SceneManagement;

// Lives in the project-wide scope. Scene names come from SaveGameConfig; both scenes must be in the build
// settings (Riff → Setup Save System adds them).
public class SceneFlowService : ISceneFlow
{
    private readonly SaveGameConfig _config;

    public SceneFlowService(SaveGameConfig config)
    {
        _config = config;
    }

    public bool CanReturnToMainMenu => Application.CanStreamedLevelBeLoaded(_config.mainMenuScene);

    public void StartGame() => Load(_config.gameScene);

    public void ReturnToMainMenu()
    {
        if (!CanReturnToMainMenu)
        {
            Debug.LogWarning($"[SceneFlowService] Scene '{_config.mainMenuScene}' is not in the build settings — " +
                             "run Riff → Setup Save System.");
            return;
        }
        Load(_config.mainMenuScene);
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static void Load(string scene)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }
}
