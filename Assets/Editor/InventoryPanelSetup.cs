using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Builds the inventory as a dock on the left edge (InventoryTheme.dockWidth of the screen), styled as a deep-sea
// panel with brass frame: tab bar → header (CharacterPanel) → page → footer. The game world stays visible to
// the right under a soft shade. All sprites come from InventoryUISprites; colours from the InventoryTheme asset.
public static class InventoryPanelSetup
{
    private const string PanelName = "InventoryPanel";
    private const string MapCameraName = "ReefMapCamera";
    private const string MapWindowName = "ReefMapWindow";
    private const string IconFolder = "Assets/Sprites/InventoryIcons";
    private const int IconResolution = 256;

    // Vertical zones inside the dock content, measured from the top / bottom edge (canvas units at 1920×1080).
    private const float TabBarHeight = 84f;
    private const float HeaderTop    = 96f;
    private const float HeaderHeight = 112f;
    private const float FooterHeight = 136f;
    private const float KelpGutter   = 64f;
    private const float CollectionHeadHeight   = 92f;
    private const float CollectionFooterHeight = 30f;
    private const float MapWindowTitleHeight   = 52f;
    private const float MapWindowTabHeight     = 50f;

    private static readonly (AnimalType animal, string label, string prefabField)[] _animals =
    {
        (AnimalType.Crab, "Krabbe", "crabPrefab"),
        (AnimalType.Turtle, "Schildkröte", "turtlePrefab"),
        (AnimalType.MantaRay, "Mantarochen", "mantaRayPrefab"),
    };

    private static readonly List<string> _report = new List<string>();
    private static TMP_FontAsset _font;
    private static InventoryTheme _theme;
    private static Sprite _circleSprite;

    [MenuItem("Riff/Setup Inventory Panel")]
    public static void Setup()
    {
        _report.Clear();
        _circleSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        HUDController hud = Object.FindObjectOfType<HUDController>(true);
        if (hud == null)
        {
            Debug.LogError("[InventoryPanelSetup] No HUDController in the open scene — open Assets/Scenes/Riff.unity and run this menu again.");
            return;
        }

        Canvas canvas = hud.GetComponentInParent<Canvas>();
        if (canvas == null) canvas = hud.GetComponentInChildren<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[InventoryPanelSetup] HUDController has no Canvas in its hierarchy.");
            return;
        }

        _theme = InventoryUISprites.Generate();
        _font = ThemeText.FontOf(TextTier.Body, _theme);
        _report.Add("UI sprites generated");

        RemoveExisting(canvas.rootCanvas.transform);
        EnsureUiInput(canvas.rootCanvas);

        RectTransform root = BuildRoot(canvas.rootCanvas.transform, hud);
        (RectTransform dock, RectTransform content, InventoryAmbience ambience) = BuildDock(root);

        RectTransform pages = CreateRect("Pages", content, Vector2.zero, Vector2.one,
            new Vector4(0f, HeaderTop + HeaderHeight + 30f, 0f, FooterHeight + 12f));
        RectTransform overviewPage = CreateRect("OverviewPage", pages, Vector2.zero, Vector2.one, Vector4.zero);
        RectTransform collectionPage = CreateRect("CollectionPage", pages, Vector2.zero, Vector2.one, Vector4.zero);
        RectTransform reefPage     = CreateRect("ReefPage", pages, Vector2.zero, Vector2.one, Vector4.zero);
        RectTransform mapPage      = CreateRect("MapPage", pages, Vector2.zero, Vector2.one, Vector4.zero);
        RectTransform questLogPage = CreateRect("QuestLogPage", pages, Vector2.zero, Vector2.one, Vector4.zero);

        InventoryTabBar tabBar = BuildTabBar(content, new[]
        {
            (InventoryTab.Overview, "Übersicht", _theme.iconOverview, overviewPage),
            (InventoryTab.Collection, "Sammlung", _theme.iconCollection, collectionPage),
            (InventoryTab.Reef, "Riff", _theme.iconReef, reefPage),
            (InventoryTab.Map, "Karte", _theme.iconMap, mapPage),
            (InventoryTab.QuestLog, "Questlog", _theme.iconQuestLog, questLogPage),
        });
        CharacterPanel character = BuildHeader(content);
        CreateOrnamentDivider(content, HeaderTop + HeaderHeight + 4f);

        PlayerStatsPanel stats = BuildOverviewPage(overviewPage);
        CollectionPanel collection = BuildCollectionPage(collectionPage);
        ReefStatusPanel status = BuildReefPage(reefPage);
        Terrain terrain        = Object.FindObjectOfType<Terrain>();
        MapGlyphs mapGlyphs    = LoadMapGlyphs();
        ReefMapPanel map       = BuildReefMapPage(mapPage, terrain, mapGlyphs);
        QuestLogPanel questLog = BuildQuestLogPage(questLogPage);
        InventoryFooter footer = BuildFooter(content);
        collectionPage.gameObject.SetActive(false);
        reefPage.gameObject.SetActive(false);
        mapPage.gameObject.SetActive(false);
        questLogPage.gameObject.SetActive(false);
        ReefMapWindow mapWindow = BuildReefMapWindow(canvas.rootCanvas.transform, root, terrain, mapGlyphs);

        var serializedHud = new SerializedObject(hud);
        serializedHud.FindProperty("inventoryGroup").objectReferenceValue = root.GetComponent<CanvasGroup>();
        serializedHud.FindProperty("characterPanel").objectReferenceValue = character;
        serializedHud.FindProperty("playerStatsPanel").objectReferenceValue = stats;
        serializedHud.FindProperty("reefMapPanel").objectReferenceValue = map;
        serializedHud.FindProperty("reefMapWindow").objectReferenceValue = mapWindow;
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null) serializedHud.FindProperty("mapPlayer").objectReferenceValue = player.transform;
        if (terrain != null) serializedHud.FindProperty("mapTerrain").objectReferenceValue = terrain;
        serializedHud.FindProperty("reefStatusPanel").objectReferenceValue = status;
        serializedHud.FindProperty("collectionPanel").objectReferenceValue = collection;
        serializedHud.FindProperty("tabBar").objectReferenceValue = tabBar;
        serializedHud.FindProperty("questLogPanel").objectReferenceValue = questLog;
        serializedHud.FindProperty("wellnessIcon").objectReferenceValue = _circleSprite;
        serializedHud.FindProperty("theme").objectReferenceValue = _theme;
        serializedHud.FindProperty("footer").objectReferenceValue = footer;
        serializedHud.FindProperty("ambience").objectReferenceValue = ambience;
        serializedHud.ApplyModifiedProperties();

        ReportMissingCoralCatalog();
        EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        Selection.activeGameObject = dock.gameObject;
        Debug.Log($"[InventoryPanelSetup] {string.Join(", ", _report)}. Save the scene with Ctrl+S.");
    }

    // ── Root and dock ─────────────────────────────────────────────────────────

    private static void RemoveExisting(Transform canvas)
    {
        Transform existingPanel = canvas.Find(PanelName);
        if (existingPanel != null)
        {
            Undo.DestroyObjectImmediate(existingPanel.gameObject);
            _report.Add("old panel replaced");
        }

        Transform existingWindow = canvas.Find(MapWindowName);
        if (existingWindow != null)
        {
            Undo.DestroyObjectImmediate(existingWindow.gameObject);
            _report.Add("old map window replaced");
        }

        // The baked parchment map replaced the top-down camera; older setups still have one in the scene.
        GameObject existingCamera = GameObject.Find(MapCameraName);
        if (existingCamera == null) return;
        Undo.DestroyObjectImmediate(existingCamera);
        _report.Add("old map camera removed");
    }

    // Full-screen root: carries the CanvasGroup (fade) and the shade over the game world.
    private static RectTransform BuildRoot(Transform canvas, HUDController hud)
    {
        var panelObject = new GameObject(PanelName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(panelObject, "Create Inventory Panel");
        panelObject.transform.SetParent(canvas, false);

        // Keeps the end screen drawn above the inventory.
        Transform endScreen = FindEndScreen(hud);
        if (endScreen != null && endScreen.parent == canvas)
            panelObject.transform.SetSiblingIndex(endScreen.GetSiblingIndex());

        var rect = (RectTransform)panelObject.transform;
        Stretch(rect);

        var group = panelObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        // A gradient instead of a blur: blur needs a grab-pass shader, which the Built-in UI path does not give us.
        RectTransform shade = CreateRect("WorldShade", rect, Vector2.zero, Vector2.one, Vector4.zero);
        AddImage(shade.gameObject, _theme.worldShadeSprite, _theme.worldShade, Image.Type.Simple);

        _report.Add("panel created");
        return rect;
    }

    private static (RectTransform dock, RectTransform content, InventoryAmbience ambience) BuildDock(RectTransform root)
    {
        float m = _theme.dockMargin;
        RectTransform dock = CreateRect("Dock", root, Vector2.zero, new Vector2(_theme.dockWidth, 1f), new Vector4(m, m, 0f, m));

        // Raycastable background so clicks on the dock never reach the world behind it.
        RectTransform background = CreateRect("Background", dock, Vector2.zero, Vector2.one, Vector4.zero);
        AddImage(background.gameObject, _theme.panelGradient, Color.white, Image.Type.Simple).raycastTarget = true;

        RectTransform causticsRect = CreateRect("Caustics", dock, Vector2.zero, Vector2.one, new Vector4(4f, 4f, 4f, 4f));
        var caustics = causticsRect.gameObject.AddComponent<RawImage>();
        caustics.texture = _theme.caustics;
        caustics.color = new Color(1f, 1f, 1f, _theme.causticsAlpha);
        caustics.raycastTarget = false;

        BuildKelp(dock);

        RectTransform bubbles = CreateRect("Bubbles", dock, Vector2.zero, Vector2.one, new Vector4(6f, 6f, 6f, 6f));

        float p = _theme.contentPadding;
        RectTransform content = CreateRect("Content", dock, Vector2.zero, Vector2.one, new Vector4(p, p * 0.6f, p, p * 0.6f));

        RectTransform frame = CreateRect("Frame", dock, Vector2.zero, Vector2.one, Vector4.zero);
        AddImage(frame.gameObject, _theme.frame, _theme.brass, Image.Type.Sliced);

        var ambience = dock.gameObject.AddComponent<InventoryAmbience>();
        var serialized = new SerializedObject(ambience);
        serialized.FindProperty("_caustics").objectReferenceValue = caustics;
        serialized.FindProperty("_bubbleArea").objectReferenceValue = bubbles;
        serialized.FindProperty("_theme").objectReferenceValue = _theme;
        serialized.ApplyModifiedProperties();

        _report.Add("dock created");
        return (dock, content, ambience);
    }

    // The accent strand hangs from the top edge on the right, behind the header text.
    private static void BuildKelp(RectTransform dock)
    {
        if (_theme.kelp == null) return;
        var kelpObject = new GameObject("Kelp", typeof(RectTransform));
        kelpObject.transform.SetParent(dock, false);
        var kelp = (RectTransform)kelpObject.transform;
        kelp.anchorMin = new Vector2(1f, 0.76f);
        kelp.anchorMax = new Vector2(1f, 1f);
        kelp.pivot = new Vector2(0.5f, 1f);
        kelp.anchoredPosition = new Vector2(-KelpGutter * 0.5f - 6f, 4f);
        Color tint = _theme.accent;
        tint.a = 0.8f;
        AddImage(kelpObject, _theme.kelp, tint, Image.Type.Simple);
        var fitter = kelpObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
        fitter.aspectRatio = _theme.kelp.rect.width / _theme.kelp.rect.height;
    }

    private static Transform FindEndScreen(HUDController hud)
    {
        var serializedHud = new SerializedObject(hud);
        var endScreen = serializedHud.FindProperty("endScreenPanel").objectReferenceValue as GameObject;
        return endScreen != null ? endScreen.transform : null;
    }

    // Tab clicks and page scrolling need a raycaster on the canvas and an EventSystem in the scene.
    private static void EnsureUiInput(Canvas canvas)
    {
        if (canvas.GetComponent<GraphicRaycaster>() == null)
        {
            Undo.AddComponent<GraphicRaycaster>(canvas.gameObject);
            _report.Add("GraphicRaycaster added");
        }

        if (Object.FindObjectOfType<EventSystem>(true) != null) return;
        var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        Undo.RegisterCreatedObjectUndo(eventSystem, "Create EventSystem");
        _report.Add("EventSystem created");
    }

    private static void ReportMissingCoralCatalog()
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>();
        if (scope == null) return;
        if (new SerializedObject(scope).FindProperty("_coralCatalog").objectReferenceValue == null)
            _report.Add("no CoralCatalog on GameLifetimeScope — run Riff → Setup Coral Catalog for coral icons");
    }

    // ── Tab bar ───────────────────────────────────────────────────────────────

    private static InventoryTabBar BuildTabBar(RectTransform content,
        (InventoryTab tab, string caption, Sprite icon, RectTransform page)[] definitions)
    {
        RectTransform bar = CreateRect("TabBar", content, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector4.zero);
        bar.offsetMin = new Vector2(0f, -TabBarHeight);
        bar.offsetMax = Vector2.zero;
        HorizontalLayoutGroup layout = AddHorizontal(bar.gameObject, 8f);
        layout.childAlignment = TextAnchor.MiddleCenter;

        CreateKeyChip(bar, "Q", _theme.keyCapSprite, Color.white, _theme.text, 18f).transform.parent.gameObject
            .AddComponent<LayoutElement>().minWidth = 34f;

        var tabs = new List<InventoryTabBar.Tab>();
        foreach ((InventoryTab tab, string caption, Sprite icon, RectTransform page) in definitions)
            tabs.Add(CreateTab(bar, tab, caption, icon, page));

        CreateKeyChip(bar, "E", _theme.keyCapSprite, Color.white, _theme.text, 18f).transform.parent.gameObject
            .AddComponent<LayoutElement>().minWidth = 34f;

        var tabBar = bar.gameObject.AddComponent<InventoryTabBar>();
        var serialized = new SerializedObject(tabBar);
        serialized.FindProperty("_theme").objectReferenceValue = _theme;
        SerializedProperty tabsProperty = serialized.FindProperty("_tabs");
        tabsProperty.arraySize = tabs.Count;
        for (int i = 0; i < tabs.Count; i++)
        {
            SerializedProperty element = tabsProperty.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("tab").enumValueIndex = (int)tabs[i].tab;
            element.FindPropertyRelative("button").objectReferenceValue = tabs[i].button;
            element.FindPropertyRelative("background").objectReferenceValue = tabs[i].background;
            element.FindPropertyRelative("icon").objectReferenceValue = tabs[i].icon;
            element.FindPropertyRelative("label").objectReferenceValue = tabs[i].label;
            element.FindPropertyRelative("page").objectReferenceValue = tabs[i].page;
        }
        serialized.ApplyModifiedProperties();

        _report.Add("tabs created");
        return tabBar;
    }

    private static InventoryTabBar.Tab CreateTab(RectTransform bar, InventoryTab tab, string caption, Sprite iconSprite, RectTransform page)
    {
        bool selected = tab == InventoryTab.Overview;
        var tabObject = new GameObject($"Tab_{tab}", typeof(RectTransform));
        tabObject.transform.SetParent(bar, false);
        var tabSize = tabObject.AddComponent<LayoutElement>();
        tabSize.flexibleWidth = 1f;
        tabSize.minHeight = TabBarHeight - 6f;
        Image background = AddImage(tabObject, _theme.card9, selected ? _theme.tabActive : _theme.tabIdle, Image.Type.Sliced);
        background.raycastTarget = true;

        var button = tabObject.AddComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.85f);
        colors.pressedColor = new Color(1f, 1f, 1f, 0.7f);
        button.colors = colors;

        VerticalLayoutGroup layout = AddVertical(tabObject, 2f);
        layout.padding = new RectOffset(4, 4, 8, 6);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childForceExpandWidth = false;

        var iconObject = new GameObject("Icon", typeof(RectTransform));
        iconObject.transform.SetParent(tabObject.transform, false);
        Image icon = AddImage(iconObject, iconSprite, selected ? _theme.accent : _theme.inactive, Image.Type.Simple);
        icon.preserveAspect = true;
        SetSize(iconObject, 40f, 40f);

        TMP_Text label = CreateText("Label", (RectTransform)tabObject.transform, caption, TextTier.Heading, 16, FontStyles.Bold, TextAlignmentOptions.Center);
        label.color = selected ? _theme.text : _theme.inactive;

        return new InventoryTabBar.Tab
        {
            tab = tab, button = button, background = background, icon = icon, label = label, page = page.gameObject,
        };
    }

    // ── Header ────────────────────────────────────────────────────────────────

    // Portrait · name + rank on one line · rank caption · slim progress bar with value.
    private static CharacterPanel BuildHeader(RectTransform content)
    {
        RectTransform header = CreateRect("Header", content, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector4.zero);
        header.offsetMin = new Vector2(0f, -(HeaderTop + HeaderHeight));
        header.offsetMax = new Vector2(-KelpGutter, -HeaderTop);
        var panel = header.gameObject.AddComponent<CharacterPanel>();

        const float portraitSize = 92f;
        RectTransform portraitFrame = CreateRect("PortraitFrame", header, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector4.zero);
        portraitFrame.sizeDelta = new Vector2(portraitSize, portraitSize);
        portraitFrame.anchoredPosition = new Vector2(portraitSize * 0.5f, 0f);
        AddImage(portraitFrame.gameObject, _theme.card9, _theme.card, Image.Type.Sliced);

        RectTransform portraitRect = CreateRect("Portrait", portraitFrame, Vector2.zero, Vector2.one, new Vector4(4f, 4f, 4f, 4f));
        Image portrait = AddImage(portraitRect.gameObject, null, Color.white, Image.Type.Simple);
        portrait.preserveAspect = true;
        Sprite portraitSprite = RenderPlayerPortrait();
        portrait.sprite = portraitSprite != null ? portraitSprite : _circleSprite;
        if (portraitSprite == null) portrait.color = _theme.inactive;

        RectTransform ring = CreateRect("PortraitRing", portraitFrame, Vector2.zero, Vector2.one, Vector4.zero);
        AddImage(ring.gameObject, _theme.frame, _theme.brass, Image.Type.Sliced).pixelsPerUnitMultiplier = 2f;

        RectTransform info = CreateRect("Info", header, Vector2.zero, Vector2.one, new Vector4(portraitSize + 18f, 6f, 0f, 6f));
        VerticalLayoutGroup infoLayout = AddVertical(info.gameObject, 6f);
        infoLayout.childAlignment = TextAnchor.MiddleLeft;

        var nameRow = new GameObject("NameRow", typeof(RectTransform));
        nameRow.transform.SetParent(info, false);
        HorizontalLayoutGroup nameLayout = AddHorizontal(nameRow, 14f);
        nameLayout.childAlignment = TextAnchor.LowerLeft;
        TMP_Text nameLabel = CreateText("Name", (RectTransform)nameRow.transform, "Riff-Taucher:in", TextTier.Heading, 28, FontStyles.Bold, TextAlignmentOptions.BottomLeft);
        TMP_Text titleLabel = CreateText("Title", (RectTransform)nameRow.transform, "Neuling", TextTier.Caption, 20, FontStyles.Italic, TextAlignmentOptions.BottomLeft);
        titleLabel.color = _theme.accent;

        TMP_Text caption = CreateText("RankCaption", info, "Riff-Rang: Neuling", TextTier.Caption, 15, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        caption.color = _theme.textMuted;

        var barRow = new GameObject("RankBar", typeof(RectTransform));
        barRow.transform.SetParent(info, false);
        HorizontalLayoutGroup barLayout = AddHorizontal(barRow, 10f);
        barLayout.childAlignment = TextAnchor.MiddleLeft;
        Image fill = CreateBar((RectTransform)barRow.transform, 8f, _theme.progress);
        fill.transform.parent.GetComponent<LayoutElement>().flexibleWidth = 1f;
        TMP_Text value = CreateText("Value", (RectTransform)barRow.transform, "1.00 / 1.20", TextTier.Body, 15, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        value.color = _theme.progress;

        var serialized = new SerializedObject(panel);
        serialized.FindProperty("_portrait").objectReferenceValue = portrait;
        serialized.FindProperty("_portraitSprite").objectReferenceValue = portraitSprite;
        serialized.FindProperty("_nameLabel").objectReferenceValue = nameLabel;
        serialized.FindProperty("_titleLabel").objectReferenceValue = titleLabel;
        serialized.FindProperty("_rankCaptionLabel").objectReferenceValue = caption;
        serialized.FindProperty("_rankValueLabel").objectReferenceValue = value;
        serialized.FindProperty("_rankProgressFill").objectReferenceValue = fill;
        serialized.FindProperty("_theme").objectReferenceValue = _theme;
        serialized.ApplyModifiedProperties();
        return panel;
    }

    private static Sprite RenderPlayerPortrait()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            _report.Add("no 'Player' tag — portrait uses placeholder");
            return null;
        }

        Sprite sprite = EditorIconRenderer.RenderToSprite(player, $"{IconFolder}/PlayerPortrait.png", IconResolution, new Vector3(-1f, -0.3f, 1f));
        _report.Add("PlayerPortrait.png rendered");
        return sprite;
    }

    // ── Overview page ─────────────────────────────────────────────────────────

    private static PlayerStatsPanel BuildOverviewPage(RectTransform page)
    {
        RectTransform list = CreateScrollPage(page);
        var panel = page.gameObject.AddComponent<PlayerStatsPanel>();

        RectTransform statistics = CreateSection(list, "Statistik", _theme.text);
        TMP_Text corals   = CreateValueRow(statistics, _theme.iconCoral, "Korallen gepflanzt");
        TMP_Text unlocked = CreateValueRow(statistics, _theme.iconUnlock, "Korallen freigeschaltet");
        TMP_Text quests   = CreateValueRow(statistics, _theme.iconQuest, "Quests abgeschlossen");

        RectTransform activeSection = CreateSection(list, "Aktive Quest", _theme.text);
        TMP_Text activeQuest = CreateText("ActiveQuest", activeSection, "Keine aktive Quest", TextTier.Body, _theme.bodyFontSize, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        activeQuest.enableWordWrapping = true;
        activeQuest.gameObject.AddComponent<LayoutElement>().minHeight = 28f;
        Image progressFill = CreateBar(activeSection, 8f, _theme.progress);

        // Held stock per coral type; planting spends one, crafting at the reefs and harvested coral seeds give more.
        RectTransform seedlingSection = CreateSection(list, "Setzlinge", _theme.text);
        var seedlingList = new GameObject("SeedlingList", typeof(RectTransform));
        seedlingList.transform.SetParent(seedlingSection, false);
        AddVertical(seedlingList, 2f);

        // Crafted decor corals not placed yet; B opens decor mode.
        RectTransform decorSection = CreateSection(list, "Deko-Korallen", _theme.text);
        var decorList = new GameObject("DecorList", typeof(RectTransform));
        decorList.transform.SetParent(decorSection, false);
        AddVertical(decorList, 2f);

        // Lifetime statistic; the HUD strip shows the held stock the reef trade spends.
        RectTransform trashSection = CreateSection(list, "Müll gesammelt", _theme.text);
        var trashList = new GameObject("TrashList", typeof(RectTransform));
        trashList.transform.SetParent(trashSection, false);
        AddVertical(trashList, 2f);

        var serialized = new SerializedObject(panel);
        serialized.FindProperty("_coralsPlantedLabel").objectReferenceValue = corals;
        serialized.FindProperty("_coralsUnlockedLabel").objectReferenceValue = unlocked;
        serialized.FindProperty("_questsCompletedLabel").objectReferenceValue = quests;
        serialized.FindProperty("_activeQuestLabel").objectReferenceValue = activeQuest;
        serialized.FindProperty("_activeQuestProgressFill").objectReferenceValue = progressFill;
        serialized.FindProperty("_trashListParent").objectReferenceValue = trashList.transform;
        serialized.FindProperty("_seedlingListParent").objectReferenceValue = seedlingList.transform;
        serialized.FindProperty("_decorListParent").objectReferenceValue = decorList.transform;
        serialized.FindProperty("_font").objectReferenceValue = _font;
        serialized.FindProperty("_theme").objectReferenceValue = _theme;
        serialized.ApplyModifiedProperties();
        return panel;
    }

    // ── Collection page ───────────────────────────────────────────────────────

    // Category bar on the left · title with diamonds + summary · slot grid in a ScrollRect · slot count bottom right.
    // The tooltip is a direct child of the page so it is not clipped by the grid's mask.
    private static CollectionPanel BuildCollectionPage(RectTransform page)
    {
        var panel = page.gameObject.AddComponent<CollectionPanel>();
        float buttonSize = _theme.categoryButtonSize;
        float barWidth = buttonSize + 12f;

        RectTransform bar = CreateRect("CategoryBar", page, Vector2.zero, new Vector2(0f, 1f), Vector4.zero);
        bar.offsetMin = new Vector2(0f, CollectionFooterHeight);
        bar.offsetMax = new Vector2(barWidth, 0f);
        VerticalLayoutGroup barLayout = AddVertical(bar.gameObject, 12f);
        barLayout.padding = new RectOffset(0, 0, 4, 0);
        barLayout.childAlignment = TextAnchor.UpperCenter;
        barLayout.childForceExpandWidth = false;

        var buttons = new List<CollectionPanel.CategoryButton>();
        foreach (CollectionCategory category in System.Enum.GetValues(typeof(CollectionCategory)))
            buttons.Add(CreateCategoryButton(bar, category, buttonSize));

        RectTransform rule = CreateRect("CategoryRule", page, Vector2.zero, new Vector2(0f, 1f), Vector4.zero);
        rule.offsetMin = new Vector2(barWidth + 6f, CollectionFooterHeight);
        rule.offsetMax = new Vector2(barWidth + 8f, 0f);
        Color ruleTint = _theme.brass;
        ruleTint.a = 0.3f;
        AddImage(rule.gameObject, _theme.fill, ruleTint, Image.Type.Simple);

        RectTransform main = CreateRect("Main", page, Vector2.zero, Vector2.one, new Vector4(barWidth + 20f, 0f, 0f, 0f));
        (TMP_Text title, TMP_Text discovered, TMP_Text collected) = BuildCollectionHead(main);

        (ScrollRect scroll, RectTransform content) = CreateScrollView(main, Vector2.zero, Vector2.one,
            new Vector4(0f, CollectionHeadHeight + 6f, 0f, CollectionFooterHeight));
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.padding = new RectOffset(2, 2, 4, 8);
        grid.cellSize = new Vector2(_theme.slotSize, _theme.slotSize);
        grid.spacing = new Vector2(_theme.slotSpacing, _theme.slotSpacing);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.UpperCenter;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Mathf.Max(1, _theme.slotColumns);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform footer = CreateRect("SlotCount", main, Vector2.zero, new Vector2(1f, 0f), Vector4.zero);
        footer.offsetMax = new Vector2(-14f, CollectionFooterHeight);
        TMP_Text slotCount = CreateText("Value", footer, "0", TextTier.Body, 18, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        Stretch((RectTransform)slotCount.transform);
        slotCount.color = _theme.textMuted;

        (RectTransform tooltip, TMP_Text tooltipTitle, TMP_Text tooltipDetail) = BuildCollectionTooltip(page);

        var serialized = new SerializedObject(panel);
        SerializedProperty buttonsProperty = serialized.FindProperty("_categoryButtons");
        buttonsProperty.arraySize = buttons.Count;
        for (int i = 0; i < buttons.Count; i++)
        {
            SerializedProperty element = buttonsProperty.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("category").enumValueIndex = (int)buttons[i].category;
            element.FindPropertyRelative("button").objectReferenceValue = buttons[i].button;
            element.FindPropertyRelative("background").objectReferenceValue = buttons[i].background;
            element.FindPropertyRelative("ring").objectReferenceValue = buttons[i].ring;
            element.FindPropertyRelative("icon").objectReferenceValue = buttons[i].icon;
        }
        serialized.FindProperty("_titleLabel").objectReferenceValue = title;
        serialized.FindProperty("_discoveredLabel").objectReferenceValue = discovered;
        serialized.FindProperty("_collectedLabel").objectReferenceValue = collected;
        serialized.FindProperty("_slotCountLabel").objectReferenceValue = slotCount;
        serialized.FindProperty("_scroll").objectReferenceValue = scroll;
        serialized.FindProperty("_grid").objectReferenceValue = grid;
        serialized.FindProperty("_tooltip").objectReferenceValue = tooltip;
        serialized.FindProperty("_tooltipTitle").objectReferenceValue = tooltipTitle;
        serialized.FindProperty("_tooltipDetail").objectReferenceValue = tooltipDetail;
        serialized.FindProperty("_fallbackIcon").objectReferenceValue = _circleSprite;
        serialized.FindProperty("_font").objectReferenceValue = _font;
        serialized.FindProperty("_theme").objectReferenceValue = _theme;
        serialized.ApplyModifiedProperties();

        ReportMissingTrashCatalog();
        _report.Add("collection tab created");
        return panel;
    }

    // Round disc (button, tinted idle/active) with a brass porthole ring and the category icon on top.
    private static CollectionPanel.CategoryButton CreateCategoryButton(RectTransform bar, CollectionCategory category, float size)
    {
        bool selected = category == CollectionCategory.All;
        var buttonObject = new GameObject($"Category_{category}", typeof(RectTransform));
        buttonObject.transform.SetParent(bar, false);
        SetSize(buttonObject, size, size);

        Image background = AddImage(buttonObject, _theme.categoryDisc, selected ? _theme.categoryActive : _theme.categoryIdle, Image.Type.Simple);
        background.raycastTarget = true;
        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.85f);
        colors.pressedColor = new Color(1f, 1f, 1f, 0.7f);
        button.colors = colors;

        RectTransform ringRect = CreateRect("Ring", (RectTransform)buttonObject.transform, Vector2.zero, Vector2.one, Vector4.zero);
        Image ring = AddImage(ringRect.gameObject, _theme.categoryRing, selected ? _theme.slotFrameHover : _theme.slotFrameColor, Image.Type.Simple);

        float inset = size * 0.25f;
        RectTransform iconRect = CreateRect("Icon", (RectTransform)buttonObject.transform, Vector2.zero, Vector2.one, new Vector4(inset, inset, inset, inset));
        Image icon = AddImage(iconRect.gameObject, CategoryIcon(category), selected ? _theme.accent : _theme.inactive, Image.Type.Simple);
        icon.preserveAspect = true;

        return new CollectionPanel.CategoryButton { category = category, button = button, background = background, ring = ring, icon = icon };
    }

    private static Sprite CategoryIcon(CollectionCategory category) => category switch
    {
        CollectionCategory.All   => _theme.iconCategoryAll,
        CollectionCategory.Trash => _theme.iconCategoryTrash,
        CollectionCategory.Coral => _theme.iconCoral,
        CollectionCategory.Decor => DecorCategoryIcon(),
        _                        => _theme.iconCollection,
    };

    // No dedicated glyph: the first decor coral's icon (Riff → Setup Decor Corals), else the coral glyph.
    private static Sprite DecorCategoryIcon()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<DecorCoralCatalog>(DecorCoralSetup.CatalogPath);
        if (catalog != null && catalog.entries != null)
            foreach (DecorCoralCatalog.Entry entry in catalog.entries)
                if (entry != null && entry.icon != null) return entry.icon;
        return _theme.iconCoral;
    }

    // ◇ TITLE ◇ · "Sorten entdeckt x / y" and "Gesammelt n" · pearl string.
    private static (TMP_Text title, TMP_Text discovered, TMP_Text collected) BuildCollectionHead(RectTransform main)
    {
        RectTransform head = CreateRect("Head", main, new Vector2(0f, 1f), Vector2.one, Vector4.zero);
        head.offsetMin = new Vector2(0f, -CollectionHeadHeight);
        head.offsetMax = new Vector2(-14f, 0f);
        AddVertical(head.gameObject, 4f);

        var titleRow = new GameObject("TitleRow", typeof(RectTransform));
        titleRow.transform.SetParent(head, false);
        titleRow.AddComponent<LayoutElement>().minHeight = 36f;
        HorizontalLayoutGroup titleLayout = AddHorizontal(titleRow, 12f);
        titleLayout.childAlignment = TextAnchor.MiddleCenter;
        CreateDiamond((RectTransform)titleRow.transform);
        TMP_Text title = CreateText("Title", (RectTransform)titleRow.transform, "ALLE", TextTier.Heading, 24, FontStyles.Bold, TextAlignmentOptions.Center, 8f);
        title.color = _theme.text;
        CreateDiamond((RectTransform)titleRow.transform);

        var statsRow = new GameObject("StatsRow", typeof(RectTransform));
        statsRow.transform.SetParent(head, false);
        statsRow.AddComponent<LayoutElement>().minHeight = 28f;
        HorizontalLayoutGroup statsLayout = AddHorizontal(statsRow, 8f);
        statsLayout.childAlignment = TextAnchor.MiddleCenter;
        TMP_Text discovered = CreateStat((RectTransform)statsRow.transform, _theme.iconCheck, "Sorten entdeckt", "0 / 0");
        var spacer = new GameObject("Spacer", typeof(RectTransform));
        spacer.transform.SetParent(statsRow.transform, false);
        spacer.AddComponent<LayoutElement>().minWidth = 24f;
        TMP_Text collected = CreateStat((RectTransform)statsRow.transform, _theme.iconCollection, "Gesammelt", "0");

        CreatePearlLine(head);
        return (title, discovered, collected);
    }

    private static void CreateDiamond(RectTransform parent)
    {
        var diamond = new GameObject("Diamond", typeof(RectTransform));
        diamond.transform.SetParent(parent, false);
        Image image = AddImage(diamond, _theme.diamondOrnament, _theme.brass, Image.Type.Simple);
        image.preserveAspect = true;
        SetSize(diamond, 22f, 22f);
    }

    // icon · caption · value; returns the value label.
    private static TMP_Text CreateStat(RectTransform row, Sprite iconSprite, string caption, string initialValue)
    {
        var iconObject = new GameObject($"Icon_{caption}", typeof(RectTransform));
        iconObject.transform.SetParent(row, false);
        Image icon = AddImage(iconObject, iconSprite, _theme.brass, Image.Type.Simple);
        icon.preserveAspect = true;
        SetSize(iconObject, 20f, 20f);

        TMP_Text label = CreateText($"Caption_{caption}", row, caption, TextTier.Body, 16, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        label.color = _theme.textMuted;

        TMP_Text value = CreateText($"Value_{caption}", row, initialValue, TextTier.Body, 17, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        value.color = _theme.accent;
        return value;
    }

    private static (RectTransform, TMP_Text, TMP_Text) BuildCollectionTooltip(RectTransform page)
    {
        RectTransform tooltip = CreateRect("Tooltip", page, Vector2.zero, Vector2.zero, Vector4.zero);
        tooltip.pivot = new Vector2(0.5f, 0f);
        AddImage(tooltip.gameObject, _theme.card9, _theme.tooltipBackground, Image.Type.Sliced);
        VerticalLayoutGroup layout = AddVertical(tooltip.gameObject, 2f);
        layout.padding = new RectOffset(14, 14, 8, 10);
        layout.childAlignment = TextAnchor.MiddleCenter;
        FitToContent(tooltip.gameObject);

        RectTransform frame = CreateRect("Frame", tooltip, Vector2.zero, Vector2.one, Vector4.zero);
        frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        AddImage(frame.gameObject, _theme.slotFrame, _theme.brass, Image.Type.Sliced);

        TMP_Text title = CreateText("Title", tooltip, "???", TextTier.Heading, 18, FontStyles.Bold, TextAlignmentOptions.Center);
        title.color = _theme.text;
        TMP_Text detail = CreateText("Detail", tooltip, string.Empty, TextTier.Body, 15, FontStyles.Normal, TextAlignmentOptions.Center);
        detail.color = _theme.textMuted;

        tooltip.gameObject.SetActive(false);
        return (tooltip, title, detail);
    }

    private static void ReportMissingTrashCatalog()
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>();
        if (scope == null) return;
        if (new SerializedObject(scope).FindProperty("_trashCatalog").objectReferenceValue == null)
            _report.Add("no TrashCatalog on GameLifetimeScope — run Riff → Setup Trash Collection for trash slots");
    }

    // ── Reef page ─────────────────────────────────────────────────────────────

    private static ReefStatusPanel BuildReefPage(RectTransform page)
    {
        RectTransform list = CreateScrollPage(page);
        var panel = page.gameObject.AddComponent<ReefStatusPanel>();

        RectTransform wellness = CreateSection(list, "Wellness", _theme.text);
        TMP_Text stateLabel = CreateValueRow(wellness, _theme.iconReef, "Riff-Zustand");
        stateLabel.text = "Geschädigt";
        stateLabel.color = _theme.inactive;
        (Slider slider, Image fill) = CreateWellnessSlider(wellness);

        var captionRow = new GameObject("WellnessCaption", typeof(RectTransform));
        captionRow.transform.SetParent(wellness, false);
        AddHorizontal(captionRow, 8f);
        TMP_Text caption = CreateText("Caption", (RectTransform)captionRow.transform, "Mitte = neutral", TextTier.Caption, 16, FontStyles.Italic, TextAlignmentOptions.MidlineLeft);
        caption.color = _theme.textMuted;
        caption.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        TMP_Text valueLabel = CreateText("Value", (RectTransform)captionRow.transform, "1.00", TextTier.Body, 18, FontStyles.Bold, TextAlignmentOptions.MidlineRight);

        RectTransform animals = CreateSection(list, "Rückkehr der Tiere", _theme.text);
        var slots = new List<ReefStatusPanel.AnimalSlot>();
        AnimalSpawnService spawner = Object.FindObjectOfType<AnimalSpawnService>(true);
        foreach ((AnimalType animal, string label, string prefabField) in _animals)
            slots.Add(CreateAnimalSlot(animals, animal, label, AnimalPrefab(spawner, prefabField)));

        var serialized = new SerializedObject(panel);
        serialized.FindProperty("_wellnessSlider").objectReferenceValue = slider;
        serialized.FindProperty("_wellnessFill").objectReferenceValue = fill;
        serialized.FindProperty("_wellnessValueLabel").objectReferenceValue = valueLabel;
        serialized.FindProperty("_reefStateLabel").objectReferenceValue = stateLabel;
        serialized.FindProperty("_theme").objectReferenceValue = _theme;
        SerializedProperty slotsProperty = serialized.FindProperty("_animalSlots");
        slotsProperty.arraySize = slots.Count;
        for (int i = 0; i < slots.Count; i++)
        {
            SerializedProperty element = slotsProperty.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("animal").enumValueIndex = (int)slots[i].animal;
            element.FindPropertyRelative("icon").objectReferenceValue = slots[i].icon;
            element.FindPropertyRelative("label").objectReferenceValue = slots[i].label;
            element.FindPropertyRelative("status").objectReferenceValue = slots[i].status;
        }
        serialized.ApplyModifiedProperties();
        return panel;
    }

    private static (Slider, Image) CreateWellnessSlider(RectTransform parent)
    {
        var sliderObject = new GameObject("WellnessSlider", typeof(RectTransform));
        sliderObject.transform.SetParent(parent, false);
        var sliderRect = (RectTransform)sliderObject.transform;
        sliderObject.AddComponent<LayoutElement>().minHeight = 14f;

        RectTransform background = CreateRect("Background", sliderRect, Vector2.zero, Vector2.one, Vector4.zero);
        AddImage(background.gameObject, _theme.card9, _theme.track, Image.Type.Sliced);

        RectTransform fillArea = CreateRect("FillArea", sliderRect, Vector2.zero, Vector2.one, Vector4.zero);
        RectTransform fillRect = CreateRect("Fill", fillArea, Vector2.zero, new Vector2(0.5f, 1f), Vector4.zero);
        Image fill = AddImage(fillRect.gameObject, _theme.card9, _theme.progress, Image.Type.Sliced);

        RectTransform marker = CreateRect("NeutralMarker", sliderRect, new Vector2(0.5f, -0.35f), new Vector2(0.5f, 1.35f), Vector4.zero);
        marker.sizeDelta = new Vector2(3f, 0f);
        AddImage(marker.gameObject, null, _theme.brass, Image.Type.Simple);

        var slider = sliderObject.AddComponent<Slider>();
        slider.fillRect = fillRect;
        slider.direction = Slider.Direction.LeftToRight;
        slider.transition = Selectable.Transition.None;
        slider.interactable = false;
        slider.minValue = 0f;
        slider.maxValue = 2f;
        slider.value = 1f;
        return (slider, fill);
    }

    // icon · name · status (right-aligned) on a faint card.
    private static ReefStatusPanel.AnimalSlot CreateAnimalSlot(RectTransform parent, AnimalType animal, string caption, GameObject prefab)
    {
        var slotObject = new GameObject($"Animal_{animal}", typeof(RectTransform));
        slotObject.transform.SetParent(parent, false);
        AddImage(slotObject, _theme.card9, _theme.card, Image.Type.Sliced);
        slotObject.AddComponent<LayoutElement>().minHeight = 76f;
        HorizontalLayoutGroup layout = AddHorizontal(slotObject, 12f);
        layout.padding = new RectOffset(8, 14, 6, 6);
        layout.childAlignment = TextAnchor.MiddleLeft;

        var iconObject = new GameObject("Icon", typeof(RectTransform));
        iconObject.transform.SetParent(slotObject.transform, false);
        Image icon = AddImage(iconObject, null, Color.white, Image.Type.Simple);
        icon.preserveAspect = true;
        SetSize(iconObject, 64f, 64f);

        Sprite sprite = null;
        if (prefab != null)
        {
            sprite = EditorIconRenderer.RenderToSprite(prefab, $"{IconFolder}/{animal}.png", IconResolution);
            _report.Add($"{animal}.png rendered");
        }
        icon.sprite = sprite != null ? sprite : _circleSprite;

        TMP_Text label = CreateText("Label", (RectTransform)slotObject.transform, caption, TextTier.Heading, 22, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        TMP_Text status = CreateText("Status", (RectTransform)slotObject.transform, "Noch nicht zurück", TextTier.Caption, 16, FontStyles.Italic, TextAlignmentOptions.MidlineRight);
        status.color = _theme.inactive;

        return new ReefStatusPanel.AnimalSlot { animal = animal, icon = icon, label = label, status = status };
    }

    private static GameObject AnimalPrefab(AnimalSpawnService spawner, string fieldName)
    {
        if (spawner == null) return null;
        return new SerializedObject(spawner).FindProperty(fieldName)?.objectReferenceValue as GameObject;
    }

    // ── Quest log page ────────────────────────────────────────────────────────

    private static QuestLogPanel BuildQuestLogPage(RectTransform page)
    {
        RectTransform list = CreateScrollPage(page);
        var panel = page.gameObject.AddComponent<QuestLogPanel>();

        TMP_Text empty = CreateText("Empty", list, "Noch keine Quests – sprich mit den Tieren im Riff (E).", TextTier.Body, _theme.bodyFontSize, FontStyles.Italic, TextAlignmentOptions.Center);
        empty.color = _theme.inactive;
        empty.enableWordWrapping = true;
        empty.gameObject.AddComponent<LayoutElement>().minHeight = 60f;

        (GameObject activeSection, RectTransform activeList)       = CreateQuestSection(list, "Aktiv", _theme.accent);
        (GameObject availableSection, RectTransform availableList) = CreateQuestSection(list, "Verfügbar", _theme.progress);
        (GameObject completedSection, RectTransform completedList) = CreateQuestSection(list, "Abgeschlossen", _theme.inactive);

        var serialized = new SerializedObject(panel);
        serialized.FindProperty("_activeSection").objectReferenceValue = activeSection;
        serialized.FindProperty("_availableSection").objectReferenceValue = availableSection;
        serialized.FindProperty("_completedSection").objectReferenceValue = completedSection;
        serialized.FindProperty("_activeList").objectReferenceValue = activeList;
        serialized.FindProperty("_availableList").objectReferenceValue = availableList;
        serialized.FindProperty("_completedList").objectReferenceValue = completedList;
        serialized.FindProperty("_emptyLabel").objectReferenceValue = empty.gameObject;
        serialized.FindProperty("_font").objectReferenceValue = _font;
        serialized.FindProperty("_theme").objectReferenceValue = _theme;
        serialized.ApplyModifiedProperties();

        _report.Add("quest log created");
        return panel;
    }

    private static (GameObject, RectTransform) CreateQuestSection(RectTransform parent, string title, Color color)
    {
        RectTransform section = CreateSection(parent, title, color);
        var list = new GameObject("List", typeof(RectTransform));
        list.transform.SetParent(section, false);
        AddVertical(list, 10f);
        section.gameObject.SetActive(false);
        return (section.gameObject, (RectTransform)list.transform);
    }

    // ── Map page ──────────────────────────────────────────────────────────────

    // Baked map glyphs, loaded once and shared by the inventory map, the window map and the window legend.
    private sealed class MapGlyphs
    {
        public Texture2D map, zoneBorders;
        public Sprite edgeMask, burn, player, giver, coral, trash, trade, animal, zone;

        public Sprite Or(Sprite sprite) => sprite != null ? sprite : _circleSprite;
    }

    private static MapGlyphs LoadMapGlyphs()
    {
        var glyphs = new MapGlyphs
        {
            map         = AssetDatabase.LoadAssetAtPath<Texture2D>(ReefMapBaker.MapPath),
            zoneBorders = AssetDatabase.LoadAssetAtPath<Texture2D>(ReefMapBaker.ZoneBorderPath),
            edgeMask    = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.EdgeMaskPath),
            burn        = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.BurnPath),
            player      = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.PlayerMarkerPath),
            giver       = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.QuestGiverPath),
            coral       = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.CoralMarkerPath),
            trash       = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.TrashMarkerPath),
            trade       = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.TradeMarkerPath),
            animal      = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.AnimalMarkerPath(AnimalType.Turtle)),
            zone        = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.ZoneLegendPath),
        };
        if (glyphs.coral == null || glyphs.trash == null || glyphs.trade == null) _report.Add("coral/trash/trade map glyphs missing — re-run Riff → Bake Reef Map");
        if (glyphs.map == null) _report.Add("no baked map — run Riff → Bake Reef Map, then this setup again");
        if (glyphs.zoneBorders != null) _report.Add("zone borders on the map");
        else _report.Add("no zone borders — run Riff → Bake Reef Zones, Riff → Bake Reef Map, then this setup again");
        return glyphs;
    }

    // Inventory page: the chart, its key bar and "Karte öffnen" — notes and legend live in the pop-out window,
    // so nothing covers the parchment here.
    private static ReefMapPanel BuildReefMapPage(RectTransform page, Terrain terrain, MapGlyphs glyphs)
    {
        (ReefMapPanel panel, RectTransform frame) = BuildMapFrame(page, terrain, glyphs, compact: true);
        BuildKeyBar(frame, new[] { ("Mausrad", "Zoom"), ("Ziehen", "Verschieben") });
        Button popOut = BuildPopOutButton(frame);

        var serialized = new SerializedObject(panel);
        serialized.FindProperty("_popOutButton").objectReferenceValue = popOut;
        serialized.ApplyModifiedProperties();

        _report.Add(glyphs.map != null ? "map page created with baked parchment" : "map page created (plain paper)");
        return panel;
    }

    // Shared by the inventory page and the window:
    // Border (brass frame, aspect fitter) → Frame (torn-edge Mask + zoom input) → Content (baked parchment, zoomed)
    // → zone borders / Markers / PlayerPing; the burn sits above the content so it stays fixed while zooming.
    // Returns the frame so callers can add fixed overlays (key bar, buttons) inside the torn edge.
    private static (ReefMapPanel panel, RectTransform frame) BuildMapFrame(RectTransform parent, Terrain terrain,
        MapGlyphs glyphs, bool compact)
    {
        RectTransform area = CreateRect("ReefMap", parent, Vector2.zero, Vector2.one, Vector4.zero);
        var panel = area.gameObject.AddComponent<ReefMapPanel>();

        RectTransform border = CreateRect("MapBorder", area, Vector2.zero, Vector2.one, Vector4.zero);
        var fitter = border.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = TerrainAspect(terrain);
        AddImage(border.gameObject, _theme.card9, _theme.deepBottom, Image.Type.Sliced);

        RectTransform frame = CreateRect("MapFrame", border, Vector2.zero, Vector2.one, new Vector4(8f, 8f, 8f, 8f));
        Image frameImage = AddImage(frame.gameObject, glyphs.edgeMask != null ? glyphs.edgeMask : _theme.card9, Color.white,
            glyphs.edgeMask != null ? Image.Type.Simple : Image.Type.Sliced);
        frameImage.raycastTarget = true;
        frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        var contentObject = new GameObject("MapContent", typeof(RectTransform));
        contentObject.transform.SetParent(frame, false);
        var mapImage = contentObject.AddComponent<RawImage>();
        mapImage.texture = glyphs.map;
        mapImage.color = glyphs.map != null ? Color.white : _theme.text;
        mapImage.raycastTarget = false;
        RectTransform content = mapImage.rectTransform;
        Stretch(content);

        // Zone borders zoom with the parchment and sit under every marker; the Zonen filter hides them.
        GameObject zoneOverlay = null;
        if (glyphs.zoneBorders != null)
        {
            zoneOverlay = new GameObject("ZoneBorders", typeof(RectTransform));
            zoneOverlay.transform.SetParent(content, false);
            var zoneImage = zoneOverlay.AddComponent<RawImage>();
            zoneImage.texture = glyphs.zoneBorders;
            zoneImage.raycastTarget = false;
            Stretch(zoneImage.rectTransform);
        }

        RectTransform markers = CreateRect("Markers", content, Vector2.zero, Vector2.one, Vector4.zero);

        RectTransform pingRect = CreateRect("PlayerPing", content, Vector2.zero, Vector2.zero, Vector4.zero);
        Image ping = AddImage(pingRect.gameObject, glyphs.Or(glyphs.player),
            glyphs.player != null ? Color.white : _theme.accent, Image.Type.Simple);
        ping.preserveAspect = true;
        pingRect.anchorMin = pingRect.anchorMax = pingRect.pivot = new Vector2(0.5f, 0.5f);
        pingRect.sizeDelta = compact ? new Vector2(26f, 26f) : new Vector2(32f, 32f);

        if (glyphs.burn != null)
        {
            RectTransform burnRect = CreateRect("BurnOverlay", frame, Vector2.zero, Vector2.one, Vector4.zero);
            AddImage(burnRect.gameObject, glyphs.burn, Color.white, Image.Type.Simple);
        }

        // Brass frame over the parchment so the sea chart matches the dock.
        RectTransform rim = CreateRect("Rim", border, Vector2.zero, Vector2.one, Vector4.zero);
        AddImage(rim.gameObject, _theme.frame, _theme.brass, Image.Type.Sliced);

        var zoom = frame.gameObject.AddComponent<ReefMapZoom>();
        var serializedZoom = new SerializedObject(zoom);
        serializedZoom.FindProperty("_viewport").objectReferenceValue = frame;
        serializedZoom.FindProperty("_content").objectReferenceValue = content;
        serializedZoom.ApplyModifiedProperties();

        var serialized = new SerializedObject(panel);
        serialized.FindProperty("_aspectFitter").objectReferenceValue = fitter;
        serialized.FindProperty("_markerContainer").objectReferenceValue = markers;
        serialized.FindProperty("_playerPing").objectReferenceValue = pingRect;
        serialized.FindProperty("_zoom").objectReferenceValue = zoom;
        serialized.FindProperty("_zoneOverlay").objectReferenceValue = zoneOverlay;
        serialized.FindProperty("_theme").objectReferenceValue = _theme;
        serialized.FindProperty("_coralSprite").objectReferenceValue = glyphs.Or(glyphs.coral);
        serialized.FindProperty("_trashSiteSprite").objectReferenceValue = glyphs.Or(glyphs.trash);
        serialized.FindProperty("_tradeSprite").objectReferenceValue = glyphs.Or(glyphs.trade);
        serialized.FindProperty("_labelFont").objectReferenceValue = _font;
        serialized.FindProperty("_questGiverSprite").objectReferenceValue = glyphs.Or(glyphs.giver);
        if (compact)
        {
            // The dock is narrower than the window — smaller markers and names keep the chart legible.
            serialized.FindProperty("_landmarkFontSize").floatValue = 17f;
            serialized.FindProperty("_animalSize").floatValue = 32f;
            serialized.FindProperty("_questGiverSize").floatValue = 24f;
        }
        SerializedProperty icons = serialized.FindProperty("_animalIcons");
        icons.arraySize = _animals.Length;
        for (int i = 0; i < _animals.Length; i++)
        {
            AnimalType animal = _animals[i].animal;
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.AnimalMarkerPath(animal));
            if (sprite == null) sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/{animal}.png");
            SerializedProperty element = icons.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("animal").enumValueIndex = (int)animal;
            element.FindPropertyRelative("sprite").objectReferenceValue = sprite;
        }
        serialized.ApplyModifiedProperties();
        return (panel, frame);
    }

    private static float TerrainAspect(Terrain terrain)
    {
        if (terrain == null || terrain.terrainData == null) return 1f;
        Vector3 size = terrain.terrainData.size;
        return size.z > 0f ? size.x / size.z : 1f;
    }

    // Top-right counterpart to the key bar: [⇱ icon] KARTE ÖFFNEN [V], dark ink chip on the parchment.
    private static Button BuildPopOutButton(RectTransform frame)
    {
        var buttonObject = new GameObject("PopOutButton", typeof(RectTransform));
        buttonObject.transform.SetParent(frame, false);
        var rect = (RectTransform)buttonObject.transform;
        // Same 7 % inset as the key bar so it stays inside the torn edge.
        rect.anchorMin = rect.anchorMax = new Vector2(0.93f, 0.93f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = Vector2.zero;

        Image background = AddImage(buttonObject, _theme.card9, _theme.mapKeyCap, Image.Type.Sliced);
        background.raycastTarget = true;
        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1.25f, 1.2f, 1.1f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.colorMultiplier = 1.2f;
        button.colors = colors;

        HorizontalLayoutGroup layout = AddHorizontal(buttonObject, 8f);
        layout.padding = new RectOffset(10, 8, 6, 6);
        layout.childAlignment = TextAnchor.MiddleCenter;
        FitToContent(buttonObject);

        var iconObject = new GameObject("Icon", typeof(RectTransform));
        iconObject.transform.SetParent(rect, false);
        Image icon = AddImage(iconObject, _theme.iconExpand != null ? _theme.iconExpand : _theme.iconMap, _theme.mapKeyText, Image.Type.Simple);
        icon.preserveAspect = true;
        SetSize(iconObject, 18f, 18f);

        TMP_Text label = CreateText("Label", rect, "Karte öffnen", TextTier.Heading, 14, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, 2f);
        label.color = _theme.mapKeyText;

        CreateKeyChip(rect, "V", _theme.card9, _theme.mapKeyText, _theme.mapKeyCap, 12f);
        return button;
    }

    private static void BuildKeyBar(RectTransform frame, (string key, string action)[] entries)
    {
        var barObject = new GameObject("KeyBar", typeof(RectTransform));
        barObject.transform.SetParent(frame, false);
        var bar = (RectTransform)barObject.transform;
        // Anchored at 93 % / 7 % of the frame so it stays inside the torn edge at any panel size.
        bar.anchorMin = bar.anchorMax = new Vector2(0.93f, 0.07f);
        bar.pivot = new Vector2(1f, 0f);
        bar.anchoredPosition = Vector2.zero;

        HorizontalLayoutGroup layout = AddHorizontal(barObject, 6f);
        layout.childAlignment = TextAnchor.MiddleRight;
        FitToContent(barObject);

        for (int i = 0; i < entries.Length; i++)
        {
            CreateKeyChip(bar, entries[i].key, _theme.card9, _theme.mapKeyCap, _theme.mapKeyText, 13f);
            TMP_Text action = CreateText("Action", bar, entries[i].action, TextTier.Caption, 13, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            action.color = _theme.mapInk;
            if (i < entries.Length - 1) action.margin = new Vector4(0f, 0f, 8f, 0f);
        }
    }

    // ── Map window (pop-out) ──────────────────────────────────────────────────

    // Full-screen root over the inventory (CanvasGroup fade + dark backdrop that swallows clicks) → centred window
    // (InventoryTheme.mapWindowSize) with title bar (SEEKARTE + ×), the map on the left and a side bar with the
    // Notizen / Filter tabs on a parchment sheet on the right. Starts closed.
    private static ReefMapWindow BuildReefMapWindow(Transform canvas, RectTransform inventoryRoot, Terrain terrain, MapGlyphs glyphs)
    {
        var rootObject = new GameObject(MapWindowName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(rootObject, "Create Reef Map Window");
        rootObject.transform.SetParent(canvas, false);
        // Directly above the inventory: everything built later on this canvas (dialog, banners) stays on top.
        rootObject.transform.SetSiblingIndex(inventoryRoot.GetSiblingIndex() + 1);
        var root = (RectTransform)rootObject.transform;
        Stretch(root);

        var group = rootObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        RectTransform backdrop = CreateRect("Backdrop", root, Vector2.zero, Vector2.one, Vector4.zero);
        AddImage(backdrop.gameObject, null, _theme.mapWindowBackdrop, Image.Type.Simple).raycastTarget = true;

        Vector2 size = new Vector2(Mathf.Clamp01(_theme.mapWindowSize.x), Mathf.Clamp01(_theme.mapWindowSize.y));
        RectTransform window = CreateRect("Window", root, new Vector2(0.5f - size.x * 0.5f, 0.5f - size.y * 0.5f),
            new Vector2(0.5f + size.x * 0.5f, 0.5f + size.y * 0.5f), Vector4.zero);
        AddImage(window.gameObject, _theme.panelGradient, Color.white, Image.Type.Simple).raycastTarget = true;

        float p = _theme.contentPadding;
        RectTransform content = CreateRect("Content", window, Vector2.zero, Vector2.one, new Vector4(p, p * 0.6f, p, p));

        Button closeButton = BuildMapWindowTitle(content);

        RectTransform body = CreateRect("Body", content, Vector2.zero, Vector2.one, new Vector4(0f, MapWindowTitleHeight + 10f, 0f, 0f));
        float sidebar = Mathf.Clamp(_theme.mapWindowSidebarWidth, 0.1f, 0.6f);
        RectTransform mapArea = CreateRect("MapArea", body, Vector2.zero, new Vector2(1f - sidebar, 1f), new Vector4(0f, 0f, 18f, 0f));
        RectTransform side = CreateRect("Sidebar", body, new Vector2(1f - sidebar, 0f), Vector2.one, Vector4.zero);

        (ReefMapPanel map, RectTransform frame) = BuildMapFrame(mapArea, terrain, glyphs, compact: false);
        BuildKeyBar(frame, new[] { ("Mausrad", "Zoom"), ("Ziehen", "Verschieben"), ("V", "Schließen") });

        (ReefMapWindow.SidebarTab notesTab, ReefMapWindow.SidebarTab filterTab, TMP_Text notes, ReefMapLegend legend) =
            BuildMapWindowSidebar(side, glyphs);

        RectTransform rimRect = CreateRect("Frame", window, Vector2.zero, Vector2.one, Vector4.zero);
        AddImage(rimRect.gameObject, _theme.frame, _theme.brass, Image.Type.Sliced);

        var serializedMap = new SerializedObject(map);
        serializedMap.FindProperty("_notesLabel").objectReferenceValue = notes;
        serializedMap.FindProperty("_legend").objectReferenceValue = legend;
        serializedMap.ApplyModifiedProperties();

        var view = rootObject.AddComponent<ReefMapWindow>();
        var serialized = new SerializedObject(view);
        serialized.FindProperty("_theme").objectReferenceValue = _theme;
        serialized.FindProperty("_group").objectReferenceValue = group;
        serialized.FindProperty("_map").objectReferenceValue = map;
        serialized.FindProperty("_closeButton").objectReferenceValue = closeButton;
        SerializedProperty tabs = serialized.FindProperty("_tabs");
        ReefMapWindow.SidebarTab[] entries = { notesTab, filterTab };
        tabs.arraySize = entries.Length;
        for (int i = 0; i < entries.Length; i++)
        {
            SerializedProperty element = tabs.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("tab").enumValueIndex = (int)entries[i].tab;
            element.FindPropertyRelative("button").objectReferenceValue = entries[i].button;
            element.FindPropertyRelative("background").objectReferenceValue = entries[i].background;
            element.FindPropertyRelative("label").objectReferenceValue = entries[i].label;
            element.FindPropertyRelative("page").objectReferenceValue = entries[i].page;
        }
        serialized.ApplyModifiedProperties();

        _report.Add("map window created");
        return view;
    }

    // ◇ SEEKARTE on the left, [Esc] × on the right, a pearl string underneath.
    private static Button BuildMapWindowTitle(RectTransform content)
    {
        RectTransform bar = CreateRect("TitleBar", content, new Vector2(0f, 1f), Vector2.one, Vector4.zero);
        bar.offsetMin = new Vector2(0f, -MapWindowTitleHeight);
        bar.offsetMax = Vector2.zero;

        var titleRow = new GameObject("Title", typeof(RectTransform));
        titleRow.transform.SetParent(bar, false);
        var titleRect = (RectTransform)titleRow.transform;
        Anchor(titleRect, Vector2.zero, new Vector2(0.7f, 1f), Vector2.zero, new Vector2(0f, -4f));
        HorizontalLayoutGroup titleLayout = AddHorizontal(titleRow, 12f);
        titleLayout.childAlignment = TextAnchor.MiddleLeft;
        var diamond = new GameObject("Diamond", typeof(RectTransform));
        diamond.transform.SetParent(titleRect, false);
        AddImage(diamond, _theme.diamondOrnament, _theme.accent, Image.Type.Simple).preserveAspect = true;
        SetSize(diamond, 18f, 18f);
        CreateText("Label", titleRect, "SEEKARTE", TextTier.Title, _theme.mapWindowTitleFontSize, FontStyles.Bold,
            TextAlignmentOptions.MidlineLeft, 6f);

        var closeObject = new GameObject("CloseButton", typeof(RectTransform));
        closeObject.transform.SetParent(bar, false);
        var closeRect = (RectTransform)closeObject.transform;
        closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 0.5f);
        closeRect.anchoredPosition = new Vector2(0f, -2f);
        Image closeBackground = AddImage(closeObject, _theme.card9, _theme.tabActive, Image.Type.Sliced);
        closeBackground.raycastTarget = true;
        var closeButton = closeObject.AddComponent<Button>();
        closeButton.targetGraphic = closeBackground;
        HorizontalLayoutGroup closeLayout = AddHorizontal(closeObject, 8f);
        closeLayout.padding = new RectOffset(10, 12, 4, 4);
        closeLayout.childAlignment = TextAnchor.MiddleCenter;
        FitToContent(closeObject);
        CreateKeyChip(closeRect, "Esc", _theme.keyCapSprite, Color.white, _theme.text, 15f);
        CreateText("Label", closeRect, "×", TextTier.Heading, 28, FontStyles.Bold, TextAlignmentOptions.Center);

        RectTransform rule = CreateRect("Rule", bar, Vector2.zero, new Vector2(1f, 0f), Vector4.zero);
        rule.offsetMin = new Vector2(0f, -16f);
        rule.offsetMax = Vector2.zero;
        Color tint = _theme.brass;
        tint.a = 0.7f;
        AddImage(rule.gameObject, _theme.dividerLine, tint, Image.Type.Tiled);
        return closeButton;
    }

    // Tab bar in the dock style ([Q] NOTIZEN | FILTER [E]) above a parchment sheet that holds the two pages.
    private static (ReefMapWindow.SidebarTab notes, ReefMapWindow.SidebarTab filter, TMP_Text notesLabel, ReefMapLegend legend)
        BuildMapWindowSidebar(RectTransform side, MapGlyphs glyphs)
    {
        RectTransform bar = CreateRect("TabBar", side, new Vector2(0f, 1f), Vector2.one, Vector4.zero);
        bar.offsetMin = new Vector2(0f, -MapWindowTabHeight);
        bar.offsetMax = Vector2.zero;
        HorizontalLayoutGroup layout = AddHorizontal(bar.gameObject, 6f);
        layout.childAlignment = TextAnchor.MiddleCenter;

        CreateKeyChip(bar, "Q", _theme.keyCapSprite, Color.white, _theme.text, 16f).transform.parent.gameObject
            .AddComponent<LayoutElement>().minWidth = 30f;

        RectTransform sheet = CreateRect("Sheet", side, Vector2.zero, Vector2.one, new Vector4(0f, MapWindowTabHeight + 8f, 0f, 0f));
        Color parchment = _theme.mapNote;
        parchment.a = 1f;
        Image sheetImage = AddImage(sheet.gameObject, _theme.card9, parchment, Image.Type.Sliced);
        sheetImage.raycastTarget = true;
        var outline = sheet.gameObject.AddComponent<Outline>();
        outline.effectColor = _theme.brass;
        outline.effectDistance = new Vector2(2f, -2f);

        RectTransform notesPage = CreateRect("NotesPage", sheet, Vector2.zero, Vector2.one, new Vector4(14f, 12f, 8f, 12f));
        RectTransform filterPage = CreateRect("FilterPage", sheet, Vector2.zero, Vector2.one, new Vector4(14f, 12f, 8f, 12f));

        ReefMapWindow.SidebarTab notesTab = CreateSidebarTab(bar, MapSidebarTab.Notes, "Notizen", notesPage, true);
        ReefMapWindow.SidebarTab filterTab = CreateSidebarTab(bar, MapSidebarTab.Filter, "Filter", filterPage, false);

        CreateKeyChip(bar, "E", _theme.keyCapSprite, Color.white, _theme.text, 16f).transform.parent.gameObject
            .AddComponent<LayoutElement>().minWidth = 30f;

        TMP_Text notes = BuildNotesPage(notesPage);
        ReefMapLegend legend = BuildFilterPage(filterPage, glyphs);
        filterPage.gameObject.SetActive(false);
        return (notesTab, filterTab, notes, legend);
    }

    private static ReefMapWindow.SidebarTab CreateSidebarTab(RectTransform bar, MapSidebarTab tab, string caption,
        RectTransform page, bool selected)
    {
        var tabObject = new GameObject($"Tab_{tab}", typeof(RectTransform));
        tabObject.transform.SetParent(bar, false);
        var tabSize = tabObject.AddComponent<LayoutElement>();
        tabSize.flexibleWidth = 1f;
        tabSize.minHeight = MapWindowTabHeight - 6f;
        Image background = AddImage(tabObject, _theme.card9, selected ? _theme.tabActive : _theme.tabIdle, Image.Type.Sliced);
        background.raycastTarget = true;

        var button = tabObject.AddComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.85f);
        colors.pressedColor = new Color(1f, 1f, 1f, 0.7f);
        button.colors = colors;

        HorizontalLayoutGroup layout = AddHorizontal(tabObject, 0f);
        layout.childAlignment = TextAnchor.MiddleCenter;
        TMP_Text label = CreateText("Label", (RectTransform)tabObject.transform, caption, TextTier.Heading, 17, FontStyles.Bold, TextAlignmentOptions.Center);
        label.color = selected ? _theme.text : _theme.inactive;

        return new ReefMapWindow.SidebarTab
        {
            tab = tab, button = button, background = background, label = label, page = page.gameObject,
        };
    }

    // Scrollable note in ink on the parchment; no auto-size, long quest lists scroll instead of shrinking.
    private static TMP_Text BuildNotesPage(RectTransform page)
    {
        (ScrollRect _, RectTransform content) = CreateScrollView(page, Vector2.zero, Vector2.one, Vector4.zero);
        VerticalLayoutGroup layout = AddVertical(content.gameObject, 0f);
        layout.padding = new RectOffset(2, 6, 2, 8);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text body = CreateText("Notes", content, "Keine offenen Aufgaben.", TextTier.Body, 17, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        body.color = _theme.mapInkDark;
        body.enableWordWrapping = true;
        body.lineSpacing = 6f;
        return body;
    }

    // Layer switches on top (click or M / Z), the fixed symbols underneath — a list, not an overlay on the chart.
    private static ReefMapLegend BuildFilterPage(RectTransform page, MapGlyphs glyphs)
    {
        (ScrollRect _, RectTransform list) = CreateScrollView(page, Vector2.zero, Vector2.one, Vector4.zero);
        VerticalLayoutGroup layout = AddVertical(list.gameObject, 6f);
        layout.padding = new RectOffset(2, 6, 2, 8);
        list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        CreateFilterHeader(list, "Ebenen");
        ReefMapLegend.LayerEntry coralEntry = CreateLayerRow(list, MapLayer.Corals, "Korallen", glyphs.Or(glyphs.coral), _theme.mapCoralInk, null);
        ReefMapLegend.LayerEntry trashEntry = CreateLayerRow(list, MapLayer.Trash, "Müll", glyphs.Or(glyphs.trash), _theme.mapTrashInk, "M");
        ReefMapLegend.LayerEntry zoneEntry = CreateLayerRow(list, MapLayer.Zones, "Zonen", glyphs.Or(glyphs.zone), _theme.mapZoneInk, "Z");

        CreateFilterHeader(list, "Symbole");
        CreateLegendRow(list, "Spieler", glyphs.Or(glyphs.player), Color.white, null, out _);
        CreateLegendRow(list, "Quest-Geber", glyphs.Or(glyphs.giver), _theme.mapInk, null, out _);
        CreateLegendRow(list, "Tiere", glyphs.Or(glyphs.animal), Color.white, null, out _);
        CreateLegendRow(list, "Craft-Station", glyphs.Or(glyphs.trade), _theme.mapInkDark, null, out _);

        var legend = page.gameObject.AddComponent<ReefMapLegend>();
        var serialized = new SerializedObject(legend);
        SerializedProperty layers = serialized.FindProperty("_layers");
        ReefMapLegend.LayerEntry[] entries = { coralEntry, trashEntry, zoneEntry };
        layers.arraySize = entries.Length;
        for (int i = 0; i < entries.Length; i++)
        {
            SerializedProperty element = layers.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("layer").enumValueIndex = (int)entries[i].layer;
            element.FindPropertyRelative("button").objectReferenceValue = entries[i].button;
            element.FindPropertyRelative("stateLabel").objectReferenceValue = entries[i].stateLabel;
            element.FindPropertyRelative("symbolGroup").objectReferenceValue = entries[i].symbolGroup;
        }
        serialized.ApplyModifiedProperties();
        return legend;
    }

    private static void CreateFilterHeader(RectTransform list, string title)
    {
        TMP_Text header = CreateText($"Header_{title}", list, title.ToUpperInvariant(), TextTier.Heading, 16, FontStyles.Bold, TextAlignmentOptions.BottomLeft, 4f);
        header.color = _theme.mapInkDark;
        header.gameObject.AddComponent<LayoutElement>().minHeight = 30f;
    }

    private static ReefMapLegend.LayerEntry CreateLayerRow(RectTransform legend, MapLayer layer, string caption, Sprite sprite, Color tint, string key)
    {
        RectTransform row = CreateLegendRow(legend, caption, sprite, tint, key, out CanvasGroup symbolGroup);

        // Transparent hit area across the whole row; the Button's colour tint stays off so the parchment look holds.
        Image hit = row.gameObject.AddComponent<Image>();
        hit.color = new Color(1f, 1f, 1f, 0f);
        hit.raycastTarget = true;
        var button = row.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = hit;

        TMP_Text state = CreateKeyChip(row, layer == MapLayer.Trash ? "Aus" : "Ein", _theme.card9, _theme.mapKeyCap, _theme.mapKeyText, 14f);
        state.transform.parent.gameObject.AddComponent<LayoutElement>().minWidth = 46f;

        return new ReefMapLegend.LayerEntry { layer = layer, button = button, stateLabel = state, symbolGroup = symbolGroup };
    }

    private static RectTransform CreateLegendRow(RectTransform legend, string caption, Sprite sprite, Color tint, string key,
        out CanvasGroup symbolGroup)
    {
        var rowObject = new GameObject($"Row_{caption}", typeof(RectTransform));
        rowObject.transform.SetParent(legend, false);
        var row = (RectTransform)rowObject.transform;
        rowObject.AddComponent<LayoutElement>().minHeight = 34f;
        HorizontalLayoutGroup rowLayout = AddHorizontal(rowObject, 10f);
        rowLayout.childAlignment = TextAnchor.MiddleLeft;

        var symbolObject = new GameObject("Symbol", typeof(RectTransform));
        symbolObject.transform.SetParent(row, false);
        Image symbol = AddImage(symbolObject, sprite, tint, Image.Type.Simple);
        symbol.preserveAspect = true;
        SetSize(symbolObject, 26f, 26f);
        symbolGroup = symbolObject.AddComponent<CanvasGroup>();
        symbolGroup.blocksRaycasts = false;

        TMP_Text label = CreateText("Caption", row, caption, TextTier.Body, 17, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        label.color = _theme.mapInkDark;
        label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        if (!string.IsNullOrEmpty(key)) CreateKeyChip(row, key, _theme.card9, _theme.mapKeyCap, _theme.mapKeyText, 14f);
        return row;
    }

    // ── Footer ────────────────────────────────────────────────────────────────

    // Close button with key hint · two slim status bars (wellness, reef state) · session clock.
    private static InventoryFooter BuildFooter(RectTransform content)
    {
        RectTransform footerRect = CreateRect("Footer", content, Vector2.zero, new Vector2(1f, 0f), Vector4.zero);
        footerRect.offsetMin = Vector2.zero;
        footerRect.offsetMax = new Vector2(0f, FooterHeight);
        VerticalLayoutGroup layout = AddVertical(footerRect.gameObject, 8f);
        layout.childAlignment = TextAnchor.LowerCenter;
        var footer = footerRect.gameObject.AddComponent<InventoryFooter>();

        CreatePearlLine(footerRect);

        var closeObject = new GameObject("CloseButton", typeof(RectTransform));
        closeObject.transform.SetParent(footerRect, false);
        Image closeBackground = AddImage(closeObject, _theme.card9, _theme.tabActive, Image.Type.Sliced);
        closeBackground.raycastTarget = true;
        closeObject.AddComponent<LayoutElement>().minHeight = 38f;
        var closeButton = closeObject.AddComponent<Button>();
        closeButton.targetGraphic = closeBackground;
        HorizontalLayoutGroup closeLayout = AddHorizontal(closeObject, 10f);
        closeLayout.childAlignment = TextAnchor.MiddleCenter;
        closeLayout.padding = new RectOffset(10, 10, 4, 4);
        CreateKeyChip((RectTransform)closeObject.transform, "Tab", _theme.keyCapSprite, Color.white, _theme.text, 15f);
        CreateText("Label", (RectTransform)closeObject.transform, "Schließen", TextTier.Heading, 18, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);

        var bars = new GameObject("StatusBars", typeof(RectTransform));
        bars.transform.SetParent(footerRect, false);
        HorizontalLayoutGroup barsLayout = AddHorizontal(bars, 20f);
        barsLayout.childForceExpandWidth = true;
        (Image wellnessFill, TMP_Text wellnessValue) = CreateStatusBar((RectTransform)bars.transform, "Wellness", _theme.progress, "1.00");
        (Image reefFill, TMP_Text reefValue)         = CreateStatusBar((RectTransform)bars.transform, "Riff-Zustand", _theme.accent, "Geschädigt");

        TMP_Text sessionTime = CreateText("SessionTime", footerRect, "Sitzung 00:00", TextTier.Caption, 14, FontStyles.Normal, TextAlignmentOptions.MidlineRight);
        sessionTime.color = _theme.textMuted;

        var serialized = new SerializedObject(footer);
        serialized.FindProperty("_closeButton").objectReferenceValue = closeButton;
        serialized.FindProperty("_wellnessFill").objectReferenceValue = wellnessFill;
        serialized.FindProperty("_wellnessValue").objectReferenceValue = wellnessValue;
        serialized.FindProperty("_reefFill").objectReferenceValue = reefFill;
        serialized.FindProperty("_reefValue").objectReferenceValue = reefValue;
        serialized.FindProperty("_sessionTimeLabel").objectReferenceValue = sessionTime;
        serialized.FindProperty("_theme").objectReferenceValue = _theme;
        serialized.ApplyModifiedProperties();

        _report.Add("footer created");
        return footer;
    }

    private static (Image fill, TMP_Text value) CreateStatusBar(RectTransform parent, string caption, Color color, string initialValue)
    {
        var column = new GameObject($"Bar_{caption}", typeof(RectTransform));
        column.transform.SetParent(parent, false);
        AddVertical(column, 3f);
        column.AddComponent<LayoutElement>().flexibleWidth = 1f;

        var labels = new GameObject("Labels", typeof(RectTransform));
        labels.transform.SetParent(column.transform, false);
        AddHorizontal(labels, 6f);
        TMP_Text name = CreateText("Caption", (RectTransform)labels.transform, caption.ToUpperInvariant(), TextTier.Heading, 13, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, 4f);
        name.color = _theme.textMuted;
        name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        TMP_Text value = CreateText("Value", (RectTransform)labels.transform, initialValue, TextTier.Body, 13, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        value.color = color;

        Image fill = CreateBar((RectTransform)column.transform, 5f, color);
        return (fill, value);
    }

    // ── Shared building blocks ────────────────────────────────────────────────

    // Vertical scroll page; returns the layout list that sections go into.
    private static RectTransform CreateScrollPage(RectTransform page)
    {
        (ScrollRect _, RectTransform content) = CreateScrollView(page, Vector2.zero, Vector2.one, Vector4.zero);
        VerticalLayoutGroup layout = AddVertical(content.gameObject, _theme.sectionSpacing);
        layout.padding = new RectOffset(2, 2, 6, 10);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return content;
    }

    // Vertical ScrollRect with a top-anchored content rect; the caller adds the content's layout.
    private static (ScrollRect, RectTransform) CreateScrollView(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector4 padding)
    {
        RectTransform scrollRect = CreateRect("ScrollView", parent, anchorMin, anchorMax, padding);
        RectTransform viewport = CreateRect("Viewport", scrollRect, Vector2.zero, Vector2.one, new Vector4(0f, 0f, 14f, 0f));
        // Transparent but raycastable, so the mouse wheel reaches the ScrollRect anywhere over the list.
        AddImage(viewport.gameObject, null, new Color(0f, 0f, 0f, 0f), Image.Type.Simple).raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();

        var contentObject = new GameObject("Content", typeof(RectTransform));
        contentObject.transform.SetParent(viewport, false);
        var content = (RectTransform)contentObject.transform;
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;

        Scrollbar scrollbar = CreateScrollbar(scrollRect);
        var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return (scroll, content);
    }

    private static Scrollbar CreateScrollbar(RectTransform scrollView)
    {
        RectTransform barRect = CreateRect("Scrollbar", scrollView, new Vector2(1f, 0f), new Vector2(1f, 1f), Vector4.zero);
        barRect.offsetMin = new Vector2(-6f, 0f);
        barRect.offsetMax = Vector2.zero;
        AddImage(barRect.gameObject, _theme.card9, _theme.track, Image.Type.Sliced).raycastTarget = true;

        RectTransform slidingArea = CreateRect("SlidingArea", barRect, Vector2.zero, Vector2.one, Vector4.zero);
        RectTransform handleRect = CreateRect("Handle", slidingArea, Vector2.zero, Vector2.one, Vector4.zero);
        Image handle = AddImage(handleRect.gameObject, _theme.card9, _theme.brass, Image.Type.Sliced);
        handle.raycastTarget = true;

        var scrollbar = barRect.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = handleRect;
        scrollbar.targetGraphic = handle;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        return scrollbar;
    }

    // Section: TITLE in capitals with letter spacing, a pearl-string rule underneath, then its rows.
    private static RectTransform CreateSection(RectTransform parent, string title, Color titleColor)
    {
        var section = new GameObject($"Section_{title}", typeof(RectTransform));
        section.transform.SetParent(parent, false);
        AddVertical(section, 6f);

        TMP_Text header = CreateText("Header", (RectTransform)section.transform, title.ToUpperInvariant(), TextTier.Heading, _theme.headerFontSize, FontStyles.Bold, TextAlignmentOptions.BottomLeft, 6f);
        header.color = titleColor;
        header.gameObject.AddComponent<LayoutElement>().minHeight = 24f;
        CreatePearlLine((RectTransform)section.transform);
        return (RectTransform)section.transform;
    }

    private static void CreatePearlLine(RectTransform parent)
    {
        var line = new GameObject("Rule", typeof(RectTransform));
        line.transform.SetParent(parent, false);
        Color tint = _theme.brass;
        tint.a = 0.7f;
        AddImage(line, _theme.dividerLine, tint, Image.Type.Tiled);
        // Matches the 16 px tile height so the tiled string is not clipped.
        var size = line.AddComponent<LayoutElement>();
        size.minHeight = size.preferredHeight = 16f;
    }

    // Shell ornament between two pearl strings, placed at a fixed distance from the top of the content.
    private static void CreateOrnamentDivider(RectTransform content, float top)
    {
        RectTransform divider = CreateRect("Divider", content, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector4.zero);
        divider.offsetMin = new Vector2(0f, -(top + 24f));
        divider.offsetMax = new Vector2(0f, -top);
        HorizontalLayoutGroup layout = AddHorizontal(divider.gameObject, 4f);
        layout.childAlignment = TextAnchor.MiddleCenter;

        Color tint = _theme.brass;
        for (int i = 0; i < 3; i++)
        {
            bool ornament = i == 1;
            var part = new GameObject(ornament ? "Ornament" : "Line", typeof(RectTransform));
            part.transform.SetParent(divider, false);
            Image image = AddImage(part, ornament ? _theme.dividerOrnament : _theme.dividerLine, tint,
                ornament ? Image.Type.Simple : Image.Type.Tiled);
            var size = part.AddComponent<LayoutElement>();
            if (ornament)
            {
                image.preserveAspect = true;
                size.minWidth = size.preferredWidth = 60f;
                size.minHeight = size.preferredHeight = 24f;
            }
            else
            {
                size.flexibleWidth = 1f;
                size.minHeight = size.preferredHeight = 16f;
            }
        }
    }

    // icon · caption · value (right-aligned); returns the value label.
    private static TMP_Text CreateValueRow(RectTransform parent, Sprite iconSprite, string caption)
    {
        var row = new GameObject($"Row_{caption}", typeof(RectTransform));
        row.transform.SetParent(parent, false);
        row.AddComponent<LayoutElement>().minHeight = _theme.rowHeight;
        HorizontalLayoutGroup layout = AddHorizontal(row, 10f);
        layout.childAlignment = TextAnchor.MiddleLeft;

        var iconObject = new GameObject("Icon", typeof(RectTransform));
        iconObject.transform.SetParent(row.transform, false);
        Image icon = AddImage(iconObject, iconSprite, _theme.brass, Image.Type.Simple);
        icon.preserveAspect = true;
        SetSize(iconObject, _theme.rowIconSize, _theme.rowIconSize);

        TMP_Text label = CreateText("Caption", (RectTransform)row.transform, caption, TextTier.Body, _theme.bodyFontSize, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        label.color = _theme.textMuted;
        label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        TMP_Text value = CreateText("Value", (RectTransform)row.transform, "0", TextTier.Body, _theme.bodyFontSize + 2f, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        value.color = _theme.accent;
        return value;
    }

    // Slim horizontal bar; returns the Filled image. The track carries a LayoutElement for the caller to tune.
    private static Image CreateBar(RectTransform parent, float height, Color color)
    {
        var track = new GameObject("Bar", typeof(RectTransform));
        track.transform.SetParent(parent, false);
        AddImage(track, _theme.card9, _theme.track, Image.Type.Sliced);
        var size = track.AddComponent<LayoutElement>();
        size.minHeight = size.preferredHeight = height;

        RectTransform fillRect = CreateRect("Fill", (RectTransform)track.transform, Vector2.zero, Vector2.one, Vector4.zero);
        Image fill = AddImage(fillRect.gameObject, _theme.fill, color, Image.Type.Filled);
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillAmount = 0f;
        return fill;
    }

    // Key cap with a centred label; returns the label (its parent is the cap).
    private static TMP_Text CreateKeyChip(RectTransform parent, string text, Sprite sprite, Color capColor, Color textColor, float fontSize)
    {
        var chipObject = new GameObject($"Key_{text}", typeof(RectTransform));
        chipObject.transform.SetParent(parent, false);
        AddImage(chipObject, sprite, capColor, Image.Type.Sliced);
        HorizontalLayoutGroup chipLayout = AddHorizontal(chipObject, 0f);
        chipLayout.padding = new RectOffset(8, 8, 3, 3);
        chipLayout.childAlignment = TextAnchor.MiddleCenter;

        TMP_Text label = CreateText("Label", (RectTransform)chipObject.transform, text, TextTier.Caption, fontSize, FontStyles.Bold, TextAlignmentOptions.Center);
        label.color = textColor;
        return label;
    }

    // ── Low-level UI helpers ──────────────────────────────────────────────────

    // padding = (left, top, right, bottom)
    private static RectTransform CreateRect(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector4 padding)
    {
        var rectObject = new GameObject(name, typeof(RectTransform));
        rectObject.transform.SetParent(parent, false);
        var rect = (RectTransform)rectObject.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = new Vector2(padding.x, padding.w);
        rect.offsetMax = new Vector2(-padding.z, -padding.y);
        return rect;
    }

    private static TMP_Text CreateText(string name, RectTransform parent, string text, TextTier tier, float size, FontStyles style,
                                       TextAlignmentOptions alignment, float spacing = 0f)
    {
        var textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        var label = textObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) label.font = _font;
        label.text = text;
        ThemeText.Apply(label, tier, size, _theme.text, style, spacing, _theme);
        label.alignment = alignment;
        label.raycastTarget = false;
        label.enableWordWrapping = false;
        return label;
    }

    private static Image AddImage(GameObject target, Sprite sprite, Color color, Image.Type type)
    {
        var image = target.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null ? type : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static HorizontalLayoutGroup AddHorizontal(GameObject target, float spacing)
    {
        var layout = target.AddComponent<HorizontalLayoutGroup>();
        ConfigureLayout(layout, spacing);
        return layout;
    }

    private static VerticalLayoutGroup AddVertical(GameObject target, float spacing)
    {
        var layout = target.AddComponent<VerticalLayoutGroup>();
        ConfigureLayout(layout, spacing);
        layout.childForceExpandWidth = true;
        return layout;
    }

    private static void ConfigureLayout(HorizontalOrVerticalLayoutGroup layout, float spacing)
    {
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
    }

    private static void FitToContent(GameObject target)
    {
        var fit = target.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private static void SetSize(GameObject target, float width, float height)
    {
        var element = target.AddComponent<LayoutElement>();
        element.preferredWidth = element.minWidth = width;
        element.preferredHeight = element.minHeight = height;
    }

    private static void Anchor(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    private static void Stretch(RectTransform rect) => Anchor(rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
}
