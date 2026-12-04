using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Riff → Setup Reef Trade: the reefs as crafting stations (trash → coral seedlings or decor corals).
//   • Assets/Settings/ReefTrade/ReefTrade_<Reef>.asset — default recipes per reef; existing assets are never overwritten,
//     their deviations from the defaults are reported. Riff → Reset Reef Trade Recipes… rewrites them (with a dialog).
//   • Assets/Settings/CoralSeedlingConfig.asset (start stock) → GameLifetimeScope._seedlingConfig
//   • ReefTradeStation on the four MapLandmark groups (reused, only the offers asset is (re)assigned)
//   • ReefTradePanel on the HUD canvas — replaced on every run
//   • "ReefTradeSystem" with ReefTradeController — reused if present
// The trade glyph on the map comes from Riff → Bake Reef Map, the legend entry from Riff → Setup Inventory Panel.
public static class ReefTradeSetup
{
    private const string OffersFolder = "Assets/Settings/ReefTrade";
    private const string SeedlingConfigPath = "Assets/Settings/CoralSeedlingConfig.asset";
    private const string ThemePath = "Assets/Settings/InventoryTheme.asset";
    private const string PanelName = "ReefTradePanel";
    private const string SystemName = "ReefTradeSystem";

    // Each reef has its own reason to visit: Gelb = cheap plastic starter, Blau = barrels and tables → tree corals,
    // Violett = construction trash (pylon, absperrung) → staghorn, Rot = prestige. Every reef also crafts decor corals,
    // some only from a better reef state. All sorts used here spawn in Riff.unity (TrashSpawnConfig).
    // Coral recipes need their coral unlocked (ReefTradeService); locked and state-gated recipes stay hidden.
    private sealed class ReefDefaults
    {
        public string objectName;
        public string assetName;
        public string stationId;
        public string tagline;
        public TradeOffer[] offers;
    }

    private static readonly ReefDefaults[] _reefs =
    {
        new ReefDefaults
        {
            objectName = "Riff_gelb", assetName = "ReefTrade_Gelb", stationId = "reef_yellow",
            tagline = "Günstiger Einstieg – Plastik wird zu Blasenkorallen",
            offers = new[]
            {
                Offer("yellow_bubble_cups", CoralType.BubbleCoral, 1, Cost("becher", 2)),
                Offer("yellow_bubble_straws", CoralType.BubbleCoral, 1, Cost("strohhalm", 3)),
                Offer("yellow_bubble_bundle", CoralType.BubbleCoral, 3, Cost("becher", 2), Cost("strohhalm", 2), Cost("random", 1)),
                Offer("yellow_random", CoralType.RandomCoral, 1, Cost("becher", 2), Cost("strohhalm", 1)),
                Decor("yellow_decor_mushroom", "pilzkoralle", 1, Cost("stuhl", 1), Cost("becher", 1)),
                Decor("yellow_decor_euphyllia", "euphyllia_klein", 1, Cost("strohhalm", 2), Cost("random", 1)),
                Decor("yellow_decor_soft", "weichkoralle_4", 1, Cost("becher", 3), Cost("stuhl", 1)).With(State(ReefState.Restored)),
            },
        },
        new ReefDefaults
        {
            objectName = "Riff_blau", assetName = "ReefTrade_Blau", stationId = "reef_blue",
            tagline = "Schweres Metall – Fässer und Tische werden zu Tischkorallen",
            offers = new[]
            {
                Offer("blue_bubble_barrel", CoralType.BubbleCoral, 2, Cost("fass", 1)),
                Offer("blue_tree", CoralType.TreeCoral, 1, Cost("fass", 1), Cost("random", 2)),
                Offer("blue_tree_bundle", CoralType.TreeCoral, 3, Cost("fass", 2), Cost("tisch", 1)),
                Decor("blue_decor_sponge", "schwamm_kurz", 1, Cost("fass", 1), Cost("becher", 1)),
                Decor("blue_decor_plate", "plattenkoralle", 1, Cost("tisch", 1), Cost("fass", 1)).With(State(ReefState.Recovering)),
                Decor("blue_decor_fan", "seefaecher", 1, Cost("absperrung", 1), Cost("strohhalm", 2)).With(State(ReefState.Recovering)),
                Decor("blue_decor_soft", "weichkoralle_5", 1, Cost("fass", 2), Cost("tisch", 1)).With(State(ReefState.Restored)),
            },
        },
        new ReefDefaults
        {
            objectName = "Riff_lila", assetName = "ReefTrade_Violett", stationId = "reef_violet",
            tagline = "Baustellenriff – Pylonen und Absperrungen werden zu Geweihkorallen",
            offers = new[]
            {
                Offer("violet_random", CoralType.RandomCoral, 1, Cost("random", 3)),
                Offer("violet_staghorn", CoralType.StaghornCoral, 1, Cost("pylon", 1), Cost("absperrung", 1)),
                Offer("violet_staghorn_bundle", CoralType.StaghornCoral, 2, Cost("pylon", 2), Cost("absperrung", 1), Cost("becher", 2)),
                Decor("violet_decor_sponge", "schwamm_lang", 1, Cost("pylon", 1), Cost("random", 1)),
                Decor("violet_decor_brain", "gehirnkoralle", 1, Cost("stuhl", 1), Cost("pylon", 1)).With(State(ReefState.Recovering)),
                Decor("violet_decor_euphyllia", "euphyllia_spitze", 1, Cost("becher", 2), Cost("absperrung", 1)).With(State(ReefState.Recovering)),
                Decor("violet_decor_soft", "weichkoralle_6", 1, Cost("absperrung", 2), Cost("random", 2)).With(State(ReefState.Restored)),
            },
        },
        new ReefDefaults
        {
            objectName = "Riff_rosa", assetName = "ReefTrade_Rot", stationId = "reef_red",
            tagline = "Prestige – teuer, selten, nur für ein gesundes Riff",
            offers = new[]
            {
                Offer("red_coral", CoralType.RedCoral, 1, Cost("fass", 3), Cost("tisch", 1), Cost("stuhl", 1))
                    .With(Wellness(1.6f)).Stock(3),
                Offer("red_coral_rare", CoralType.RedCoral, 1, Cost("random", 4), Cost("fass", 2), Cost("pylon", 2))
                    .With(Wellness(1.6f)).Stock(2),
                Decor("red_decor_ivory", "elfenbeinbusch", 1, Cost("random", 2), Cost("tisch", 1)).With(State(ReefState.Recovering)),
                Decor("red_decor_soft_1", "weichkoralle_1", 1, Cost("stuhl", 1), Cost("tisch", 1)).With(State(ReefState.Restored)),
                Decor("red_decor_soft_2", "weichkoralle_2", 1, Cost("absperrung", 2), Cost("becher", 1)).With(State(ReefState.Restored)),
                Decor("red_decor_soft_3", "weichkoralle_3", 1, Cost("pylon", 2), Cost("strohhalm", 2)).With(State(ReefState.Restored)),
            },
        },
    };

    private static TMP_FontAsset _font;
    private static InventoryTheme _theme;

    [MenuItem("Riff/Reset Reef Trade Recipes…")]
    public static void ResetRecipes()
    {
        Directory.CreateDirectory(OffersFolder);
        var deviations = new List<string>();
        foreach (ReefDefaults reef in _reefs)
        {
            var existing = AssetDatabase.LoadAssetAtPath<ReefTradeOffers>($"{OffersFolder}/{reef.assetName}.asset");
            if (existing != null) deviations.AddRange(Deviations(reef, existing));
        }
        string message = deviations.Count == 0
            ? "Alle vier Rezept-Assets werden auf die Standard-Rezepte gesetzt (sie weichen derzeit nicht ab)."
            : "Diese Abweichungen gehen verloren:\n\n" + string.Join("\n", deviations.GetRange(0, System.Math.Min(25, deviations.Count))) +
              (deviations.Count > 25 ? $"\n… und {deviations.Count - 25} weitere (siehe Console)" : string.Empty);
        if (!EditorUtility.DisplayDialog("Rezepte zurücksetzen?", message, "Zurücksetzen", "Abbrechen")) return;

        var report = new List<string>(deviations);
        foreach (ReefDefaults reef in _reefs)
        {
            string path = $"{OffersFolder}/{reef.assetName}.asset";
            var offers = AssetDatabase.LoadAssetAtPath<ReefTradeOffers>(path);
            bool created = offers == null;
            if (created) offers = ScriptableObject.CreateInstance<ReefTradeOffers>();
            Undo.RecordObject(offers, "Reset reef trade recipes");
            Fill(offers, reef);
            if (created) AssetDatabase.CreateAsset(offers, path);
            else EditorUtility.SetDirty(offers);
            report.Add($"{path} {(created ? "created" : "reset")} ({offers.offers.Count} recipes)");
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[ReefTradeSetup] Recipes reset to the defaults.\n  " + string.Join("\n  ", report));
    }

    [MenuItem("Riff/Setup Reef Trade")]
    public static void Setup()
    {
        var report = new List<string>();
        Directory.CreateDirectory(OffersFolder);

        int stations = 0;
        foreach (ReefDefaults reef in _reefs)
        {
            ReefTradeOffers offers = LoadOrCreateOffers(reef, report);
            if (AttachStation(reef, offers, report)) stations++;
        }

        CoralSeedlingConfig seedlingConfig = LoadOrCreateSeedlingConfig(report);
        report.Add(AssignSeedlingConfig(seedlingConfig));

        HUDController hud = Object.FindObjectOfType<HUDController>(true);
        Canvas canvas = hud != null ? hud.GetComponentInParent<Canvas>() : null;
        if (canvas == null && hud != null) canvas = hud.GetComponentInChildren<Canvas>();
        if (canvas != null)
        {
            ReefTradePanel panel = BuildPanel((RectTransform)canvas.rootCanvas.transform, hud, report);
            BuildSystem(panel);
            report.Add("trade panel + ReefTradeSystem set up");
        }
        else report.Add("no HUDController with a Canvas — trade panel NOT built (open Riff.unity)");

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[ReefTradeSetup] {stations}/{_reefs.Length} reef trade stations. Next: Riff → Bake Reef Map (trade glyph), " +
                  "Riff → Setup Inventory Panel (legend + seedling list), then save the scene.\n  " + string.Join("\n  ", report));
    }

    // ── Assets ────────────────────────────────────────────────────────────────

    private static ReefTradeOffers LoadOrCreateOffers(ReefDefaults reef, List<string> report)
    {
        string path = $"{OffersFolder}/{reef.assetName}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<ReefTradeOffers>(path);
        if (existing != null)
        {
            List<string> deviations = Deviations(reef, existing);
            report.Add($"{path} kept ({existing.offers.Count} recipes)" + (deviations.Count == 0
                ? string.Empty
                : $" — {deviations.Count} deviation(s) from the defaults, Riff → Reset Reef Trade Recipes… rewrites it"));
            report.AddRange(deviations);
            return existing;
        }

        var offers = ScriptableObject.CreateInstance<ReefTradeOffers>();
        Fill(offers, reef);
        AssetDatabase.CreateAsset(offers, path);
        report.Add($"{path} created ({offers.offers.Count} recipes)");
        return offers;
    }

    private static void Fill(ReefTradeOffers offers, ReefDefaults reef)
    {
        offers.stationId = reef.stationId;
        offers.tagline = reef.tagline;
        offers.offers = new List<TradeOffer>();
        foreach (TradeOffer offer in reef.offers) offers.offers.Add(Clone(offer));
    }

    // Recipe by recipe (matched by offerId) what differs from the defaults.
    private static List<string> Deviations(ReefDefaults reef, ReefTradeOffers asset)
    {
        var result = new List<string>();
        string prefix = $"    {reef.assetName}: ";
        if (asset.tagline != reef.tagline) result.Add(prefix + $"tagline \"{asset.tagline}\"");
        var actual = new Dictionary<string, TradeOffer>();
        foreach (TradeOffer offer in asset.offers ?? new List<TradeOffer>())
            if (offer != null && !string.IsNullOrEmpty(offer.offerId)) actual[offer.offerId] = offer;
        var expectedIds = new HashSet<string>();
        foreach (TradeOffer expected in reef.offers)
        {
            expectedIds.Add(expected.offerId);
            if (!actual.TryGetValue(expected.offerId, out TradeOffer offer)) result.Add(prefix + $"{expected.offerId} missing");
            else if (Describe(offer) != Describe(expected))
                result.Add(prefix + $"{expected.offerId}: {Describe(offer)}  (default: {Describe(expected)})");
        }
        foreach (string id in actual.Keys)
            if (!expectedIds.Contains(id)) result.Add(prefix + $"{id} is not a default recipe");
        return result;
    }

    private static string Describe(TradeOffer offer)
    {
        var parts = new List<string>();
        foreach (TradeInput input in offer.inputs ?? new List<TradeInput>())
            if (input != null) parts.Add($"{input.amount} {input.trashId}");
        string reward = offer.IsDecor ? $"decor {offer.rewardDecorId}" : offer.rewardType.ToString();
        var conditions = new List<string>();
        foreach (TradeCondition condition in offer.conditions ?? new List<TradeCondition>())
        {
            if (condition == null) continue;
            switch (condition.type)
            {
                case TradeConditionType.WellnessAtLeast: conditions.Add($"wellness ≥ {condition.wellness:0.##}"); break;
                case TradeConditionType.ReefStateAtLeast: conditions.Add($"state ≥ {condition.reefState}"); break;
                default: conditions.Add($"unlocked {condition.coralType}"); break;
            }
        }
        string stock = offer.HasLimitedStock ? $", stock {offer.stockPerSession}" : string.Empty;
        string when = conditions.Count > 0 ? $" [{string.Join(", ", conditions)}]" : string.Empty;
        return $"{string.Join(" + ", parts)} → {offer.rewardAmount}× {reward}{when}{stock}";
    }

    private static CoralSeedlingConfig LoadOrCreateSeedlingConfig(List<string> report)
    {
        var config = AssetDatabase.LoadAssetAtPath<CoralSeedlingConfig>(SeedlingConfigPath);
        if (config != null) return config;

        config = ScriptableObject.CreateInstance<CoralSeedlingConfig>();
        config.startStock = new List<SeedlingStock>(CoralSeedlingConfig.DefaultStartStock);
        AssetDatabase.CreateAsset(config, SeedlingConfigPath);
        report.Add($"{SeedlingConfigPath} created (no start seedlings)");
        return config;
    }

    private static string AssignSeedlingConfig(CoralSeedlingConfig config)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        if (scope == null) return "no GameLifetimeScope in the scene — seedling config not assigned";
        var serialized = new SerializedObject(scope);
        serialized.FindProperty("_seedlingConfig").objectReferenceValue = config;
        serialized.ApplyModifiedProperties();
        return "seedling config assigned to the GameLifetimeScope";
    }

    private static bool AttachStation(ReefDefaults reef, ReefTradeOffers offers, List<string> report)
    {
        GameObject group = GameObject.Find(reef.objectName);
        if (group == null)
        {
            report.Add($"'{reef.objectName}' not found — add ReefTradeStation by hand if the group was renamed");
            return false;
        }
        if (group.GetComponent<MapLandmark>() == null)
        {
            report.Add($"'{reef.objectName}' has no MapLandmark — run Riff → Setup Map Landmarks first");
            return false;
        }

        ReefTradeStation station = group.GetComponent<ReefTradeStation>();
        if (station == null) station = Undo.AddComponent<ReefTradeStation>(group);
        var serialized = new SerializedObject(station);
        serialized.FindProperty("_offers").objectReferenceValue = offers;
        serialized.ApplyModifiedProperties();
        report.Add($"{reef.objectName} → ReefTradeStation ({offers.name})");
        return true;
    }

    // ── Panel ─────────────────────────────────────────────────────────────────

    private static ReefTradePanel BuildPanel(RectTransform canvas, HUDController hud, List<string> report)
    {
        var themeAsset = AssetDatabase.LoadAssetAtPath<InventoryTheme>(ThemePath);
        _theme = themeAsset;
        _font = ThemeText.FontOf(TextTier.Body, themeAsset);
        if (themeAsset == null) report.Add($"{ThemePath} missing — run Riff → Setup Inventory Panel first for the brass look");
        InventoryTheme theme = InventoryTheme.OrDefault(themeAsset);

        Transform existing = canvas.Find(PanelName);
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

        var rootObject = new GameObject(PanelName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(rootObject, "Setup Reef Trade");
        var root = (RectTransform)rootObject.transform;
        root.SetParent(canvas, false);
        Stretch(root);
        PlaceBelowEndScreen(root, canvas, hud);

        var group = rootObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        // Raycastable shade: clicks around the window never reach the world (pickup, planting).
        AddImage(rootObject, null, theme.tradeBackdrop, Image.Type.Simple).raycastTarget = true;

        var windowObject = new GameObject("Window", typeof(RectTransform));
        windowObject.transform.SetParent(root, false);
        var window = (RectTransform)windowObject.transform;
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.sizeDelta = new Vector2(theme.tradeWindowWidth, 400f);
        var windowLayout = windowObject.AddComponent<VerticalLayoutGroup>();
        windowLayout.padding = new RectOffset(40, 40, 30, 28);
        windowLayout.spacing = 10f;
        windowLayout.childAlignment = TextAnchor.UpperCenter;
        windowLayout.childControlWidth = true;
        windowLayout.childControlHeight = true;
        windowLayout.childForceExpandWidth = true;
        windowLayout.childForceExpandHeight = false;
        var fitter = windowObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Layer(window, "Background", theme.panelGradient, theme.panelGradient != null ? Color.white : theme.deepBottom,
            Image.Type.Simple, raycast: true);
        GameObject frame = Layer(window, "Frame", theme.frame, theme.brass, Image.Type.Sliced, raycast: false);

        RectTransform titleRow = Row("TitleRow", window, 18f, TextAnchor.MiddleCenter);
        Diamond(titleRow, theme);
        TMP_Text title = Text("Title", titleRow, "Gelbes Riff", TextTier.Heading, theme.tradeTitleFontSize, FontStyles.Bold | FontStyles.UpperCase,
            theme.text, TextAlignmentOptions.Center, 8f);
        Diamond(titleRow, theme);

        TMP_Text tagline = Text("Tagline", window, "Crafte aus gesammeltem Müll Setzlinge und Deko-Korallen", TextTier.Caption, theme.bodyFontSize * 0.9f,
            FontStyles.Italic, theme.textMuted, TextAlignmentOptions.Center);

        PearlLine(window, theme);

        var listObject = new GameObject("OfferList", typeof(RectTransform));
        listObject.transform.SetParent(window, false);
        var listRect = (RectTransform)listObject.transform;
        var listLayout = listObject.AddComponent<LayoutElement>();
        listLayout.minHeight = listLayout.preferredHeight = theme.tradeRowHeight;
        (ScrollRect scroll, RectTransform rowsContent) = EditorScrollView.Create(listRect, theme, Vector2.zero, Vector2.one, Vector4.zero);
        rowsContent.name = "Offers";
        var rows = rowsContent.gameObject.AddComponent<VerticalLayoutGroup>();
        rows.spacing = 8f;
        rows.childControlWidth = true;
        rows.childControlHeight = true;
        rows.childForceExpandWidth = true;
        rows.childForceExpandHeight = false;
        rowsContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        PearlLine(window, theme);
        RectTransform hints = Row("KeyHints", window, 8f, TextAnchor.MiddleCenter);
        foreach ((string key, string action) in new[] { ("W/S", "Wählen"), ("Leertaste", "Craften"), ("Esc", "Schließen") })
        {
            KeyChip(hints, key, theme);
            Text("Action", hints, action, TextTier.Caption, theme.bodyFontSize * 0.8f, FontStyles.Normal, theme.textMuted, TextAlignmentOptions.MidlineLeft)
                .margin = new Vector4(0f, 0f, 14f, 0f);
        }

        frame.transform.SetAsLastSibling();
        Button close = CloseButton(window, theme);

        var panel = rootObject.AddComponent<ReefTradePanel>();
        var serialized = new SerializedObject(panel);
        serialized.FindProperty("_theme").objectReferenceValue = themeAsset;
        serialized.FindProperty("_font").objectReferenceValue = _font;
        serialized.FindProperty("_group").objectReferenceValue = group;
        serialized.FindProperty("_title").objectReferenceValue = title;
        serialized.FindProperty("_tagline").objectReferenceValue = tagline;
        serialized.FindProperty("_rowParent").objectReferenceValue = rowsContent;
        serialized.FindProperty("_scroll").objectReferenceValue = scroll;
        serialized.FindProperty("_listLayout").objectReferenceValue = listLayout;
        serialized.FindProperty("_window").objectReferenceValue = window;
        serialized.FindProperty("_area").objectReferenceValue = root;
        serialized.FindProperty("_closeButton").objectReferenceValue = close;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return panel;
    }

    // Keeps the end screen drawn above the trade menu.
    private static void PlaceBelowEndScreen(RectTransform panel, RectTransform canvas, HUDController hud)
    {
        if (hud == null) return;
        var serializedHud = new SerializedObject(hud);
        var endScreen = serializedHud.FindProperty("endScreenPanel").objectReferenceValue as GameObject;
        if (endScreen != null && endScreen.transform.parent == canvas)
            panel.SetSiblingIndex(endScreen.transform.GetSiblingIndex());
    }

    private static void BuildSystem(ReefTradePanel panel)
    {
        ReefTradeController controller = Object.FindObjectOfType<ReefTradeController>(true);
        if (controller == null)
        {
            var system = new GameObject(SystemName);
            Undo.RegisterCreatedObjectUndo(system, "Setup Reef Trade");
            controller = Undo.AddComponent<ReefTradeController>(system);
        }
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("_panel").objectReferenceValue = panel;
        serialized.ApplyModifiedProperties();
    }

    // ── Default offers ────────────────────────────────────────────────────────

    private static TradeOffer Offer(string id, CoralType reward, int amount, params TradeInput[] inputs) => new TradeOffer
    {
        offerId = id,
        rewardType = reward,
        rewardAmount = amount,
        inputs = new List<TradeInput>(inputs),
        conditions = new List<TradeCondition>(),
    };

    private static TradeOffer Decor(string id, string decorId, int amount, params TradeInput[] inputs)
    {
        TradeOffer offer = Offer(id, CoralType.BubbleCoral, amount, inputs);
        offer.rewardKind = TradeRewardKind.Decor;
        offer.rewardDecorId = decorId;
        return offer;
    }

    private static TradeOffer With(this TradeOffer offer, params TradeCondition[] conditions)
    {
        offer.conditions.AddRange(conditions);
        return offer;
    }

    private static TradeOffer Stock(this TradeOffer offer, int stock)
    {
        offer.stockPerSession = stock;
        return offer;
    }

    private static TradeInput Cost(string trashId, int amount) => new TradeInput { trashId = trashId, amount = amount };

    private static TradeCondition State(ReefState state) => new TradeCondition { type = TradeConditionType.ReefStateAtLeast, reefState = state };

    private static TradeCondition Wellness(float score) => new TradeCondition { type = TradeConditionType.WellnessAtLeast, wellness = score };

    // The defaults are static; every asset gets its own copies.
    private static TradeOffer Clone(TradeOffer source)
    {
        var copy = new TradeOffer
        {
            offerId = source.offerId,
            rewardType = source.rewardType,
            rewardAmount = source.rewardAmount,
            rewardKind = source.rewardKind,
            rewardDecorId = source.rewardDecorId,
            stockPerSession = source.stockPerSession,
            inputs = new List<TradeInput>(),
            conditions = new List<TradeCondition>(),
        };
        foreach (TradeInput input in source.inputs) copy.inputs.Add(Cost(input.trashId, input.amount));
        foreach (TradeCondition condition in source.conditions)
            copy.conditions.Add(new TradeCondition
            {
                type = condition.type, coralType = condition.coralType, wellness = condition.wellness, reefState = condition.reefState,
            });
        return copy;
    }

    // ── UI helpers ────────────────────────────────────────────────────────────

    private static GameObject Layer(RectTransform window, string name, Sprite sprite, Color color, Image.Type type, bool raycast)
    {
        var layerObject = new GameObject(name, typeof(RectTransform));
        layerObject.transform.SetParent(window, false);
        Stretch((RectTransform)layerObject.transform);
        layerObject.AddComponent<LayoutElement>().ignoreLayout = true;
        AddImage(layerObject, sprite, color, sprite != null ? type : Image.Type.Simple).raycastTarget = raycast;
        return layerObject;
    }

    private static Button CloseButton(RectTransform window, InventoryTheme theme)
    {
        var buttonObject = new GameObject("CloseButton", typeof(RectTransform));
        buttonObject.transform.SetParent(window, false);
        buttonObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var rect = (RectTransform)buttonObject.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-14f, -12f);
        rect.sizeDelta = new Vector2(40f, 40f);
        Image image = AddImage(buttonObject, theme.card9, theme.card, Image.Type.Sliced);
        image.raycastTarget = true;
        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        TMP_Text label = Text("X", rect, "×", TextTier.Body, 30f, FontStyles.Bold, theme.text, TextAlignmentOptions.Center);
        Stretch(label.rectTransform);
        return button;
    }

    private static void KeyChip(RectTransform parent, string key, InventoryTheme theme)
    {
        var chipObject = new GameObject($"Key_{key}", typeof(RectTransform));
        chipObject.transform.SetParent(parent, false);
        AddImage(chipObject, theme.keyCapSprite != null ? theme.keyCapSprite : theme.card9, theme.keyCapSprite != null ? Color.white : theme.keyCap,
            Image.Type.Sliced);
        var layout = chipObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 3, 4);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        Text("Key", (RectTransform)chipObject.transform, key, TextTier.Caption, theme.bodyFontSize * 0.75f, FontStyles.Bold, theme.text, TextAlignmentOptions.Center);
    }

    private static void PearlLine(RectTransform parent, InventoryTheme theme)
    {
        var line = new GameObject("Rule", typeof(RectTransform));
        line.transform.SetParent(parent, false);
        Color tint = theme.brass;
        tint.a = 0.7f;
        AddImage(line, theme.dividerLine, tint, theme.dividerLine != null ? Image.Type.Tiled : Image.Type.Simple);
        var size = line.AddComponent<LayoutElement>();
        size.minHeight = size.preferredHeight = 16f;
    }

    private static void Diamond(RectTransform parent, InventoryTheme theme)
    {
        var diamond = new GameObject("Diamond", typeof(RectTransform));
        diamond.transform.SetParent(parent, false);
        Image image = AddImage(diamond, theme.diamondOrnament, theme.zoneBannerOrnamentColor, Image.Type.Simple);
        image.preserveAspect = true;
        var layout = diamond.AddComponent<LayoutElement>();
        layout.preferredWidth = layout.minWidth = theme.zoneBannerDiamondSize;
        layout.preferredHeight = layout.minHeight = theme.zoneBannerDiamondSize;
    }

    private static RectTransform Row(string name, RectTransform parent, float spacing, TextAnchor alignment)
    {
        var rowObject = new GameObject(name, typeof(RectTransform));
        rowObject.transform.SetParent(parent, false);
        var layout = rowObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = alignment;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return (RectTransform)rowObject.transform;
    }

    private static TMP_Text Text(string name, RectTransform parent, string value, TextTier tier, float size, FontStyles style,
                                 Color color, TextAlignmentOptions alignment, float spacing = 0f)
    {
        var textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        var label = textObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) label.font = _font;
        label.text = value;
        ThemeText.Apply(label, tier, size, color, style, spacing, _theme);
        label.alignment = alignment;
        label.raycastTarget = false;
        label.enableWordWrapping = false;
        return label;
    }

    private static Image AddImage(GameObject target, Sprite sprite, Color color, Image.Type type)
    {
        var image = target.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.type = type;
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
