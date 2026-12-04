using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Riff → Setup Compass Bar (idempotent):
//   • Generate Inventory UI Sprites (compass bar, dot, ▲, quest ring, zone waypoint)
//   • Assets/Settings/CompassBarConfig.asset — created once, never overwritten; older revisions upgraded (Upgrade)
//   • "CompassBar" (CompassBarView) top centre on the HUD canvas — replaced on every run; above the crosshair,
//     below dialog and every panel (the pause menu is its own overlay canvas)
//   • "CompassBarSystem" with CompassBarController — reused if present
//   • ZoneEntryBanner moved under the bar, the notification label under the banner
//   • GameLifetimeScope._compassBarConfig
// Save the scene afterwards.
public static class CompassBarSetup
{
    public const string ConfigPath = "Assets/Settings/CompassBarConfig.asset";
    private const string BarName = "CompassBar";
    private const string SystemName = "CompassBarSystem";

    [MenuItem("Riff/Setup Compass Bar")]
    public static void Setup()
    {
        HUDController hud = Object.FindObjectOfType<HUDController>(true);
        Canvas canvas = hud != null ? hud.GetComponentInParent<Canvas>() : null;
        if (canvas == null && hud != null) canvas = hud.GetComponentInChildren<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[CompassBarSetup] No HUDController with a Canvas in the open scene — open Riff.unity first.");
            return;
        }

        var report = new List<string>();
        InventoryTheme theme = InventoryUISprites.Generate();
        CompassBarConfig config = LoadOrCreateConfig(report);

        var root = (RectTransform)canvas.rootCanvas.transform;
        CompassBarView view = BuildBar(root, theme, report);
        BuildSystem(view);
        MoveBannerAndNotification(root, hud, theme, report);
        AssignConfig(config, report);

        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = view.gameObject;
        Debug.Log("[CompassBarSetup] Compass bar set up:\n  " + string.Join("\n  ", report) + "\nSave the scene with Ctrl+S.");
    }

    private static CompassBarConfig LoadOrCreateConfig(List<string> report)
    {
        var config = AssetDatabase.LoadAssetAtPath<CompassBarConfig>(ConfigPath);
        if (config != null)
        {
            List<string> changes = config.Upgrade();
            if (changes.Count > 0)
            {
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
                report.Add($"{ConfigPath} upgraded to revision {CompassBarConfig.CurrentRevision}: " + string.Join("; ", changes));
            }
            else report.Add($"{ConfigPath} kept");
            return config;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
        config = ScriptableObject.CreateInstance<CompassBarConfig>();
        AssetDatabase.CreateAsset(config, ConfigPath);
        AssetDatabase.SaveAssets();
        report.Add($"{ConfigPath} created with defaults");
        return config;
    }

    private static CompassBarView BuildBar(RectTransform root, InventoryTheme theme, List<string> report)
    {
        Transform existing = root.Find(BarName);
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

        var go = new GameObject(BarName, typeof(RectTransform), typeof(CanvasGroup), typeof(CompassBarView));
        Undo.RegisterCreatedObjectUndo(go, "Setup Compass Bar");
        var rect = (RectTransform)go.transform;
        rect.SetParent(root, false);
        float half = theme.compassWidth * 0.5f;
        rect.anchorMin = new Vector2(0.5f - half, 1f);
        rect.anchorMax = new Vector2(0.5f + half, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(0f, theme.compassHeight);
        rect.anchoredPosition = new Vector2(0f, -theme.compassTop);

        // Directly above the crosshair (always the first child), below every panel.
        Transform crosshair = root.Find("Crosshair");
        if (crosshair == null)
            foreach (CrosshairView found in root.GetComponentsInChildren<CrosshairView>(true)) crosshair = found.transform;
        rect.SetSiblingIndex(crosshair != null && crosshair.parent == root ? crosshair.GetSiblingIndex() + 1 : 0);

        var group = go.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var questGiver = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.QuestGiverPath);
        var trade = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.TradeMarkerPath);
        if (questGiver == null || trade == null)
            report.Add("map glyphs missing (ReefMap_QuestGiver / ReefMap_Trade) — run Riff → Bake Reef Map, then this setup again");

        var view = go.GetComponent<CompassBarView>();
        var serialized = new SerializedObject(view);
        serialized.FindProperty("_theme").objectReferenceValue = theme;
        serialized.FindProperty("_questGiverSprite").objectReferenceValue = questGiver;
        serialized.FindProperty("_landmarkSprite").objectReferenceValue = trade;
        serialized.ApplyModifiedProperties();
        report.Add($"bar on the HUD canvas: {theme.compassWidth:P0} wide, {theme.compassHeight} px high, {theme.compassTop} px from the top");
        return view;
    }

    private static void BuildSystem(CompassBarView view)
    {
        GameObject system = GameObject.Find(SystemName);
        if (system == null)
        {
            system = new GameObject(SystemName);
            Undo.RegisterCreatedObjectUndo(system, "Setup Compass Bar");
        }
        var controller = system.GetComponent<CompassBarController>();
        if (controller == null) controller = Undo.AddComponent<CompassBarController>(system);

        var serialized = new SerializedObject(controller);
        serialized.FindProperty("_view").objectReferenceValue = view;
        serialized.ApplyModifiedProperties();
    }

    private static void MoveBannerAndNotification(RectTransform root, HUDController hud, InventoryTheme theme, List<string> report)
    {
        float below = theme.compassTop + theme.compassHeight + theme.compassLabelArea;
        float bannerBottom = below;

        ZoneEntryBanner banner = Object.FindObjectOfType<ZoneEntryBanner>(true);
        if (banner != null)
        {
            var rect = (RectTransform)banner.transform;
            Undo.RecordObject(rect, "Move zone banner");
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -theme.ZoneBannerTopBelowCompass);
            bannerBottom = theme.ZoneBannerTopBelowCompass + rect.sizeDelta.y;
            report.Add($"zone banner at {theme.ZoneBannerTopBelowCompass} px from the top (under the bar)");
        }
        else report.Add("no ZoneEntryBanner — run Riff → Setup Zone UI (it places the banner under the bar too)");

        if (hud == null) return;
        var label = new SerializedObject(hud).FindProperty("animalReturnLabel").objectReferenceValue as Text;
        if (label == null) return;
        var labelRect = label.rectTransform;
        bool topAnchored = Mathf.Approximately(labelRect.anchorMin.y, 1f) && Mathf.Approximately(labelRect.anchorMax.y, 1f);
        if (!topAnchored) return;

        float top = -labelRect.anchoredPosition.y - (1f - labelRect.pivot.y) * labelRect.sizeDelta.y;
        float wanted = bannerBottom + 8f;
        if (top >= wanted)
        {
            report.Add("notification label already below bar and banner");
            return;
        }
        Undo.RecordObject(labelRect, "Move notification label");
        labelRect.anchoredPosition = new Vector2(labelRect.anchoredPosition.x,
            -(wanted + (1f - labelRect.pivot.y) * labelRect.sizeDelta.y));
        report.Add($"notification label moved to {wanted} px from the top (under the zone banner)");
    }

    private static void AssignConfig(CompassBarConfig config, List<string> report)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        if (scope == null)
        {
            report.Add("no GameLifetimeScope in the scene — config NOT assigned");
            return;
        }
        var serialized = new SerializedObject(scope);
        serialized.FindProperty("_compassBarConfig").objectReferenceValue = config;
        serialized.ApplyModifiedProperties();
        report.Add("CompassBarConfig assigned to the GameLifetimeScope");
    }
}
