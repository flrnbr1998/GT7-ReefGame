using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Riff → Setup Notifications: puts the NotificationToast (themed card under the compass bar / zone banner, plus the
// "Gespeichert" hint) on the HUD canvas and assigns it to the HUDController. Idempotent: an existing toast is
// replaced. The toast builds its own children at runtime, so only the component is placed here. Run
// Riff → Setup Inventory Panel first if the sprites of the theme are missing; without them the toast uses colours.
public static class NotificationSetup
{
    private const string ToastName = "NotificationToast";
    private const string ThemePath = "Assets/Settings/InventoryTheme.asset";

    [MenuItem("Riff/Setup Notifications")]
    public static void Setup()
    {
        HUDController hud = Object.FindObjectOfType<HUDController>(true);
        Canvas canvas = hud != null ? hud.GetComponentInParent<Canvas>() : null;
        if (canvas == null && hud != null) canvas = hud.GetComponentInChildren<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[NotificationSetup] No HUDController with a Canvas in the open scene — open Riff.unity first.");
            return;
        }

        var theme = AssetDatabase.LoadAssetAtPath<InventoryTheme>(ThemePath);
        if (theme == null) Debug.LogWarning($"[NotificationSetup] {ThemePath} missing — run Riff → Setup Inventory Panel; theme defaults are used.");

        var root = (RectTransform)canvas.rootCanvas.transform;
        Transform existing = root.Find(ToastName);
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
        Transform existingHint = root.Find("SavedHint");
        if (existingHint != null) Undo.DestroyObjectImmediate(existingHint.gameObject);

        var toastObject = new GameObject(ToastName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(toastObject, "Setup Notifications");
        toastObject.transform.SetParent(root, false);
        // Last sibling: readable above the inventory dock; dialog and trade menu hold the toast back anyway.
        toastObject.transform.SetAsLastSibling();
        var toast = toastObject.AddComponent<NotificationToast>();
        var serializedToast = new SerializedObject(toast);
        serializedToast.FindProperty("_theme").objectReferenceValue = theme;
        serializedToast.ApplyModifiedPropertiesWithoutUndo();

        var serializedHud = new SerializedObject(hud);
        serializedHud.FindProperty("notificationToast").objectReferenceValue = toast;
        SerializedProperty legacy = serializedHud.FindProperty("animalReturnLabel");
        serializedHud.ApplyModifiedProperties();
        if (legacy != null && legacy.objectReferenceValue is UnityEngine.UI.Text label)
            Debug.Log($"[NotificationSetup] Legacy label \"{label.name}\" stays as fallback; it is hidden while the toast exists.");

        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = toastObject;
        Debug.Log("[NotificationSetup] NotificationToast placed on the HUD canvas and assigned to the HUDController. Save the scene with Ctrl+S.");
    }
}
