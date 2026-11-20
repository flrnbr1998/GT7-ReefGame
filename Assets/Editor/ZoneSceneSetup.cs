using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Riff → Setup Zone UI: the scene side of the reef zones.
//   • ZoneEntryBanner (◇ NAME ◇ + geology line, top centre) on the HUD canvas — replaced on every run
//   • "ReefZoneSystem" with ReefZoneManager + ZoneEntryBannerController — reused if present
//   • GameLifetimeScope._zoneMap ← Assets/Settings/ReefZoneMap.asset
// The map side (zone borders, Zonen legend entry) is built by Riff → Setup Inventory Panel.
public static class ZoneSceneSetup
{
    private const string BannerName = "ZoneEntryBanner";
    private const string SystemName = "ReefZoneSystem";
    private const string ThemePath = "Assets/Settings/InventoryTheme.asset";
    private const string FontPath = "Assets/ThirdParty/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
    private const float BannerWidth = 1200f;

    private static TMP_FontAsset _font;

    [MenuItem("Riff/Setup Zone UI")]
    public static void Setup()
    {
        HUDController hud = Object.FindObjectOfType<HUDController>(true);
        Canvas canvas = hud != null ? hud.GetComponentInParent<Canvas>() : null;
        if (canvas == null && hud != null) canvas = hud.GetComponentInChildren<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[ZoneSceneSetup] No HUDController with a Canvas in the open scene — open Riff.unity first.");
            return;
        }

        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (_font == null) _font = TMP_Settings.defaultFontAsset;
        var themeAsset = AssetDatabase.LoadAssetAtPath<InventoryTheme>(ThemePath);
        if (themeAsset == null) Debug.LogWarning($"[ZoneSceneSetup] {ThemePath} missing — run Riff → Setup Inventory Panel; defaults are used.");
        InventoryTheme theme = InventoryTheme.OrDefault(themeAsset);

        var root = (RectTransform)canvas.rootCanvas.transform;
        Transform existing = root.Find(BannerName);
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

        ZoneEntryBanner banner = BuildBanner(root, theme, themeAsset);
        BuildSystem(banner);
        string mapState = AssignZoneMap();

        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = banner.gameObject;
        Debug.Log($"[ZoneSceneSetup] Zone banner and ReefZoneSystem set up, {mapState}. Save the scene with Ctrl+S.");
    }

    private static ZoneEntryBanner BuildBanner(RectTransform canvas, InventoryTheme theme, InventoryTheme themeAsset)
    {
        var bannerObject = new GameObject(BannerName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(bannerObject, "Setup Zone UI");
        var banner = (RectTransform)bannerObject.transform;
        banner.SetParent(canvas, false);
        // Draw order against dialog and inventory does not matter: the banner is hidden while either is open.
        banner.anchorMin = banner.anchorMax = banner.pivot = new Vector2(0.5f, 1f);
        banner.anchoredPosition = new Vector2(0f, -theme.zoneBannerTop);
        banner.sizeDelta = new Vector2(BannerWidth, theme.zoneBannerTitleFontSize + theme.zoneBannerSubtitleFontSize + 30f);

        var group = bannerObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var stack = bannerObject.AddComponent<VerticalLayoutGroup>();
        stack.childAlignment = TextAnchor.UpperCenter;
        stack.spacing = 6f;
        stack.childControlWidth = true;
        stack.childControlHeight = true;
        stack.childForceExpandWidth = false;
        stack.childForceExpandHeight = false;

        var titleRow = new GameObject("TitleRow", typeof(RectTransform));
        titleRow.transform.SetParent(banner, false);
        var row = titleRow.AddComponent<HorizontalLayoutGroup>();
        row.childAlignment = TextAnchor.MiddleCenter;
        row.spacing = 18f;
        row.childControlWidth = true;
        row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = false;

        Image left = Diamond((RectTransform)titleRow.transform, theme);
        TMP_Text title = Text("Title", (RectTransform)titleRow.transform, "Nördliche Abbruchkante", theme.zoneBannerTitleFontSize,
            FontStyles.Bold | FontStyles.UpperCase, theme.zoneBannerTitleColor);
        title.characterSpacing = theme.zoneBannerLetterSpacing;
        Image right = Diamond((RectTransform)titleRow.transform, theme);

        TMP_Text subtitle = Text("Subtitle", banner, "Abbruchkante · 12 m Tiefe", theme.zoneBannerSubtitleFontSize,
            FontStyles.Italic, theme.zoneBannerSubtitleColor);

        var view = bannerObject.AddComponent<ZoneEntryBanner>();
        var serialized = new SerializedObject(view);
        serialized.FindProperty("_theme").objectReferenceValue = themeAsset;
        serialized.FindProperty("_group").objectReferenceValue = group;
        serialized.FindProperty("_title").objectReferenceValue = title;
        serialized.FindProperty("_subtitle").objectReferenceValue = subtitle;
        SerializedProperty ornaments = serialized.FindProperty("_ornaments");
        ornaments.arraySize = 2;
        ornaments.GetArrayElementAtIndex(0).objectReferenceValue = left;
        ornaments.GetArrayElementAtIndex(1).objectReferenceValue = right;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }

    private static void BuildSystem(ZoneEntryBanner banner)
    {
        ReefZoneManager manager = Object.FindObjectOfType<ReefZoneManager>(true);
        GameObject system = manager != null ? manager.gameObject : null;
        if (system == null)
        {
            system = new GameObject(SystemName);
            Undo.RegisterCreatedObjectUndo(system, "Setup Zone UI");
            manager = Undo.AddComponent<ReefZoneManager>(system);
        }
        ZoneEntryBannerController controller = system.GetComponent<ZoneEntryBannerController>();
        if (controller == null) controller = Undo.AddComponent<ZoneEntryBannerController>(system);

        var serializedManager = new SerializedObject(manager);
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null) serializedManager.FindProperty("_player").objectReferenceValue = player.transform;
        serializedManager.ApplyModifiedProperties();

        var serializedController = new SerializedObject(controller);
        serializedController.FindProperty("_banner").objectReferenceValue = banner;
        serializedController.ApplyModifiedProperties();
    }

    private static string AssignZoneMap()
    {
        var map = AssetDatabase.LoadAssetAtPath<ReefZoneMap>(ReefZoneBaker.MapPath);
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        if (scope == null) return "no GameLifetimeScope in the scene — zone map not assigned";
        if (map == null) return $"{ReefZoneBaker.MapPath} missing — run Riff → Bake Reef Zones, then this setup again";

        var serialized = new SerializedObject(scope);
        serialized.FindProperty("_zoneMap").objectReferenceValue = map;
        serialized.ApplyModifiedProperties();
        return $"zone map with {map.zones.Count} zones assigned to the GameLifetimeScope";
    }

    private static Image Diamond(RectTransform parent, InventoryTheme theme)
    {
        var diamond = new GameObject("Diamond", typeof(RectTransform));
        diamond.transform.SetParent(parent, false);
        var image = diamond.AddComponent<Image>();
        image.sprite = theme.diamondOrnament;
        image.color = theme.zoneBannerOrnamentColor;
        image.preserveAspect = true;
        image.raycastTarget = false;
        var layout = diamond.AddComponent<LayoutElement>();
        layout.preferredWidth = layout.minWidth = theme.zoneBannerDiamondSize;
        layout.preferredHeight = layout.minHeight = theme.zoneBannerDiamondSize;
        return image;
    }

    private static TMP_Text Text(string name, RectTransform parent, string value, float size, FontStyles style, Color color)
    {
        var textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        var label = textObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) label.font = _font;
        label.text = value;
        label.fontSize = size;
        label.fontStyle = style;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.enableWordWrapping = false;
        return label;
    }
}
