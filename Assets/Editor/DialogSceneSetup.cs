using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Scene side of the dialog feature:
//   Riff → Setup Dialog UI        — DialogPanel (letterbox, gradient, subtitle + answer stack bottom left) on the HUD
//                                    canvas, plus a "DialogSystem" object with DialogController + DialogCameraDirector.
//   Riff → Move Crab Quest Npc    — moves the crab's QuestNpcHandler from the invisible QuestNpc_Test to the crab.
public static class DialogSceneSetup
{
    private const string PanelName = "DialogPanel";
    private const string SystemName = "DialogSystem";
    private const string ConfigPath = "Assets/Settings/DialogCameraConfig.asset";
    private const string ThemePath = "Assets/Settings/InventoryTheme.asset";
    private const string FontPath = "Assets/ThirdParty/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
    private const string TestNpcName = "QuestNpc_Test";
    private const string CrabName = "crab";
    private const float StackWidth = 900f;
    private const float StackGap = 28f;
    private const float WorldInteractRadius = 3f;

    private static TMP_FontAsset _font;
    private static InventoryTheme _theme;

    // ── Dialog UI ─────────────────────────────────────────────────────────────

    [MenuItem("Riff/Setup Dialog UI")]
    public static void SetupDialogUi()
    {
        HUDController hud = Object.FindObjectOfType<HUDController>(true);
        Canvas canvas = hud != null ? hud.GetComponentInParent<Canvas>() : null;
        if (canvas == null && hud != null) canvas = hud.GetComponentInChildren<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[DialogSceneSetup] No HUDController with a Canvas in the open scene — open Riff.unity first.");
            return;
        }

        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (_font == null) _font = TMP_Settings.defaultFontAsset;
        _theme = AssetDatabase.LoadAssetAtPath<InventoryTheme>(ThemePath);
        if (_theme == null) Debug.LogWarning($"[DialogSceneSetup] {ThemePath} missing — run Riff → Setup Inventory Panel; defaults are used.");
        InventoryTheme theme = InventoryTheme.OrDefault(_theme);

        Transform root = canvas.rootCanvas.transform;
        Transform existing = root.Find(PanelName);
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
        EnsureUiInput(canvas.rootCanvas);

        DialogPanel panel = BuildPanel((RectTransform)root, theme);
        DialogCameraConfig config = LoadOrCreateConfig();
        BuildSystem(panel, config);

        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = panel.gameObject;
        Debug.Log("[DialogSceneSetup] Dialog UI, DialogController and DialogCameraDirector set up. Save the scene with Ctrl+S.");
    }

    private static DialogPanel BuildPanel(RectTransform canvas, InventoryTheme theme)
    {
        RectTransform panelRect = Stretch(PanelName, canvas);
        panelRect.SetAsLastSibling();
        Undo.RegisterCreatedObjectUndo(panelRect.gameObject, "Setup Dialog UI");

        RectTransform top = Bar("LetterboxTop", panelRect, top: true);
        RectTransform bottom = Bar("LetterboxBottom", panelRect, top: false);

        RectTransform content = Stretch("Content", panelRect);
        var group = content.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        RectTransform gradientRect = Rect("BottomGradient", content, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
        gradientRect.sizeDelta = new Vector2(0f, theme.dialogGradientHeight);
        var gradient = gradientRect.gameObject.AddComponent<Image>();
        gradient.raycastTarget = false;
        gradient.color = theme.dialogGradientColor;

        // One stack bottom left: speaker, line, answers, continue hint — the line sits above the answers.
        RectTransform stack = Rect("DialogStack", content, Vector2.zero, Vector2.zero, Vector2.zero);
        stack.anchoredPosition = new Vector2(theme.dialogMargin, theme.dialogLetterboxHeight + StackGap);
        stack.sizeDelta = new Vector2(StackWidth, 0f);
        var stackLayout = stack.gameObject.AddComponent<VerticalLayoutGroup>();
        stackLayout.childAlignment = TextAnchor.LowerLeft;
        stackLayout.spacing = 12f;
        stackLayout.childControlWidth = true;
        stackLayout.childControlHeight = true;
        stackLayout.childForceExpandWidth = true;
        stackLayout.childForceExpandHeight = false;
        stack.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text speaker = Text("Speaker", stack, "Krabbe Kalle:", theme.dialogSpeakerFontSize, FontStyles.Bold, theme.dialogSpeakerColor);
        TMP_Text line = Text("Line", stack, "He, du da! Pass auf, wo du hinschwimmst.", theme.dialogLineFontSize, FontStyles.Normal, theme.dialogTextColor);
        line.enableWordWrapping = true;

        RectTransform options = Rect("Options", stack, Vector2.zero, Vector2.zero, new Vector2(0f, 0f));
        var optionsLayout = options.gameObject.AddComponent<VerticalLayoutGroup>();
        optionsLayout.childAlignment = TextAnchor.LowerLeft;
        optionsLayout.spacing = theme.dialogOptionSpacing;
        optionsLayout.childControlWidth = true;
        optionsLayout.childControlHeight = true;
        optionsLayout.childForceExpandWidth = true;
        optionsLayout.childForceExpandHeight = false;
        optionsLayout.padding = new RectOffset(0, 0, 8, 0);

        DialogOptionView template = BuildOptionTemplate(options, theme);

        TMP_Text hint = Text("ContinueHint", stack, "Weiter  [E]", theme.dialogOptionFontSize * 0.75f, FontStyles.Normal, theme.dialogOptionColor);
        hint.alignment = TextAlignmentOptions.Right;

        var panel = panelRect.gameObject.AddComponent<DialogPanel>();
        var serialized = new SerializedObject(panel);
        serialized.FindProperty("_theme").objectReferenceValue = _theme;
        serialized.FindProperty("_letterboxTop").objectReferenceValue = top;
        serialized.FindProperty("_letterboxBottom").objectReferenceValue = bottom;
        serialized.FindProperty("_content").objectReferenceValue = group;
        serialized.FindProperty("_gradient").objectReferenceValue = gradient;
        serialized.FindProperty("_speaker").objectReferenceValue = speaker;
        serialized.FindProperty("_line").objectReferenceValue = line;
        serialized.FindProperty("_continueHint").objectReferenceValue = hint;
        serialized.FindProperty("_optionsRoot").objectReferenceValue = options;
        serialized.FindProperty("_optionTemplate").objectReferenceValue = template;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return panel;
    }

    private static DialogOptionView BuildOptionTemplate(RectTransform parent, InventoryTheme theme)
    {
        RectTransform row = Rect("OptionTemplate", parent, Vector2.zero, Vector2.zero, Vector2.zero);
        var hitArea = row.gameObject.AddComponent<Image>();
        hitArea.color = new Color(0f, 0f, 0f, 0f);
        hitArea.raycastTarget = true;
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.spacing = 14f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        RectTransform diamondRect = Rect("Diamond", row, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
        var diamond = diamondRect.gameObject.AddComponent<Image>();
        diamond.raycastTarget = false;
        diamond.sprite = theme.diamondOrnament;
        diamond.preserveAspect = true;
        diamond.color = theme.dialogDiamondColor;
        // Without the generated ornament a rotated square stands in for the diamond.
        if (diamond.sprite == null) diamondRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        var diamondLayout = diamondRect.gameObject.AddComponent<LayoutElement>();
        diamondLayout.preferredWidth = theme.dialogDiamondSize;
        diamondLayout.preferredHeight = theme.dialogDiamondSize;

        TMP_Text label = Text("Label", row, "Antwort", theme.dialogOptionFontSize, FontStyles.Normal, theme.dialogOptionColor);
        label.enableWordWrapping = true;
        label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        var view = row.gameObject.AddComponent<DialogOptionView>();
        var serialized = new SerializedObject(view);
        serialized.FindProperty("_diamond").objectReferenceValue = diamond;
        serialized.FindProperty("_label").objectReferenceValue = label;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        row.gameObject.SetActive(false);
        return view;
    }

    private static void BuildSystem(DialogPanel panel, DialogCameraConfig config)
    {
        DialogController controller = Object.FindObjectOfType<DialogController>(true);
        GameObject system = controller != null ? controller.gameObject : null;
        if (system == null)
        {
            system = new GameObject(SystemName);
            Undo.RegisterCreatedObjectUndo(system, "Setup Dialog UI");
            controller = Undo.AddComponent<DialogController>(system);
        }
        DialogCameraDirector director = system.GetComponent<DialogCameraDirector>();
        if (director == null) director = Undo.AddComponent<DialogCameraDirector>(system);

        var serializedController = new SerializedObject(controller);
        serializedController.FindProperty("_panel").objectReferenceValue = panel;
        serializedController.FindProperty("_theme").objectReferenceValue = _theme;
        serializedController.FindProperty("_wellnessIcon").objectReferenceValue =
            AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        serializedController.ApplyModifiedProperties();

        var serializedDirector = new SerializedObject(director);
        serializedDirector.FindProperty("_config").objectReferenceValue = config;
        GameObject mainCamera = GameObject.FindWithTag("MainCamera");
        if (mainCamera != null)
            serializedDirector.FindProperty("_camera").objectReferenceValue = mainCamera.GetComponent<Camera>();
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null) serializedDirector.FindProperty("_player").objectReferenceValue = player.transform;
        serializedDirector.ApplyModifiedProperties();
    }

    private static DialogCameraConfig LoadOrCreateConfig()
    {
        var config = AssetDatabase.LoadAssetAtPath<DialogCameraConfig>(ConfigPath);
        if (config != null) return config;
        config = ScriptableObject.CreateInstance<DialogCameraConfig>();
        AssetDatabase.CreateAsset(config, ConfigPath);
        AssetDatabase.SaveAssets();
        return config;
    }

    // ── Crab quest NPC ────────────────────────────────────────────────────────

    [MenuItem("Riff/Move Crab Quest Npc")]
    public static void MoveCrabQuestNpc()
    {
        GameObject testNpc = GameObject.Find(TestNpcName);
        QuestNpcHandler source = testNpc != null ? testNpc.GetComponent<QuestNpcHandler>() : null;
        CrabMovement crab = FindCrab();
        if (crab == null)
        {
            Debug.LogError($"[DialogSceneSetup] No CrabMovement named '{CrabName}' in the open scene.");
            return;
        }

        QuestNpcHandler target = crab.GetComponent<QuestNpcHandler>();
        if (target == null)
        {
            if (source == null)
            {
                Debug.LogError($"[DialogSceneSetup] Neither '{TestNpcName}' nor the crab has a QuestNpcHandler.");
                return;
            }
            target = Undo.AddComponent<QuestNpcHandler>(crab.gameObject);
            CopyNpcSettings(source, target);
        }

        float scale = MaxScale(crab.transform);
        var serialized = new SerializedObject(target);
        // The trigger radius is local, the crab is scaled — keep the 3 m world range the quest was designed for.
        serialized.FindProperty("_interactRadius").floatValue = WorldInteractRadius / scale;
        if (serialized.FindProperty("_label").objectReferenceValue == null)
            serialized.FindProperty("_label").objectReferenceValue = BuildLabel(crab.transform, scale);
        serialized.ApplyModifiedProperties();
        EnsureTrigger(crab.gameObject, WorldInteractRadius / scale);

        // Read before destroying: a destroyed Unity object compares equal to null afterwards.
        bool deletedTestNpc = testNpc != null;
        if (deletedTestNpc) Undo.DestroyObjectImmediate(testNpc);

        EditorSceneManager.MarkSceneDirty(crab.gameObject.scene);
        Selection.activeGameObject = crab.gameObject;
        Debug.Log($"[DialogSceneSetup] QuestNpcHandler is on '{crab.name}'" +
                  (deletedTestNpc ? $", '{TestNpcName}' deleted" : string.Empty) + ". Save the scene with Ctrl+S.");
    }

    private static CrabMovement FindCrab()
    {
        CrabMovement[] crabs = Object.FindObjectsOfType<CrabMovement>(true);
        foreach (CrabMovement crab in crabs)
            if (crab.name == CrabName) return crab;
        return crabs.Length > 0 ? crabs[0] : null;
    }

    private static void CopyNpcSettings(QuestNpcHandler source, QuestNpcHandler target)
    {
        var from = new SerializedObject(source);
        var to = new SerializedObject(target);
        to.FindProperty("_dialog").objectReferenceValue = from.FindProperty("_dialog").objectReferenceValue;
        to.FindProperty("_rewardDisplaySeconds").floatValue = from.FindProperty("_rewardDisplaySeconds").floatValue;
        to.ApplyModifiedProperties();
    }

    private static void EnsureTrigger(GameObject crab, float radius)
    {
        foreach (SphereCollider sphere in crab.GetComponents<SphereCollider>())
            if (sphere.isTrigger)
            {
                Undo.RecordObject(sphere, "Move Crab Quest Npc");
                sphere.radius = radius;
                EnsureKinematicBody(crab);
                return;
            }

        var trigger = Undo.AddComponent<SphereCollider>(crab);
        trigger.isTrigger = true;
        trigger.radius = radius;
        EnsureKinematicBody(crab);
    }

    // The crab moves its transform; a kinematic body makes the trigger report a player standing still too.
    private static void EnsureKinematicBody(GameObject crab)
    {
        if (crab.GetComponent<Rigidbody>() != null) return;
        var body = Undo.AddComponent<Rigidbody>(crab);
        body.isKinematic = true;
        body.useGravity = false;
    }

    // Built here rather than at runtime: the runtime fallback would inherit the crab's scale.
    private static TMP_Text BuildLabel(Transform crab, float scale)
    {
        var labelObject = new GameObject("QuestLabel");
        Undo.RegisterCreatedObjectUndo(labelObject, "Move Crab Quest Npc");
        labelObject.transform.SetParent(crab, false);
        float top = crab.position.y + 0.6f;
        foreach (Renderer renderer in crab.GetComponentsInChildren<Renderer>())
            top = Mathf.Max(top, renderer.bounds.max.y + 0.6f);
        labelObject.transform.position = new Vector3(crab.position.x, top, crab.position.z);
        labelObject.transform.localScale = Vector3.one / scale;

        var text = labelObject.AddComponent<TextMeshPro>();
        if (_font != null || (_font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath)) != null) text.font = _font;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 3f;
        text.rectTransform.sizeDelta = new Vector2(8f, 3f);
        return text;
    }

    private static float MaxScale(Transform transform)
    {
        Vector3 scale = transform.lossyScale;
        return Mathf.Max(1e-4f, Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z))));
    }

    // ── UI helpers ────────────────────────────────────────────────────────────

    private static void EnsureUiInput(Canvas canvas)
    {
        if (canvas.GetComponent<GraphicRaycaster>() == null) Undo.AddComponent<GraphicRaycaster>(canvas.gameObject);
        if (Object.FindObjectOfType<EventSystem>(true) != null) return;
        var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        Undo.RegisterCreatedObjectUndo(eventSystem, "Create EventSystem");
    }

    private static RectTransform Rect(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
    {
        var rectObject = new GameObject(name, typeof(RectTransform));
        rectObject.transform.SetParent(parent, false);
        var rect = (RectTransform)rectObject.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
        return rect;
    }

    private static RectTransform Stretch(string name, RectTransform parent)
    {
        RectTransform rect = Rect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    // Height 0 here; DialogPanel slides the bars to InventoryTheme.dialogLetterboxHeight when a dialog starts.
    private static RectTransform Bar(string name, RectTransform parent, bool top)
    {
        float y = top ? 1f : 0f;
        RectTransform bar = Rect(name, parent, new Vector2(0f, y), new Vector2(1f, y), new Vector2(0.5f, y));
        var image = bar.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = InventoryTheme.OrDefault(_theme).dialogLetterboxColor;
        return bar;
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
        label.alignment = TextAlignmentOptions.BottomLeft;
        label.raycastTarget = false;
        label.enableWordWrapping = false;
        return label;
    }
}
