using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive view: a compact card (deep-sea gradient, brass frame, accent diamond) under the zone banner slot, plus
// the small "Gespeichert" hint in the lower right corner. Builds its children in Awake (Riff → Setup Notifications
// only places this component on the HUD canvas); all style comes from InventoryTheme, timing from the presenter.
[RequireComponent(typeof(RectTransform))]
public class NotificationToast : MonoBehaviour, INotificationView
{
    private const float RowSpacing = 16f;

    [SerializeField] private InventoryTheme _theme;

    private RectTransform _rect;
    private CanvasGroup _group;
    private Image _diamond;
    private TMP_Text _title;
    private TMP_Text _detail;
    private CanvasGroup _savedGroup;
    private float _top;
    private float _slideDistance;
    private bool _built;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private void Awake() => Build();

    private void OnDestroy()
    {
        if (_savedGroup != null) Destroy(_savedGroup.gameObject);
    }

    public void Present(NotificationLine line)
    {
        Build();
        InventoryTheme theme = Theme;
        _diamond.color = theme.NotificationAccent(line.Kind);

        if (line.TitleIsHeadline)
            Style(_title, TextTier.Heading, theme.notificationTitleFontSize, theme.notificationTitleColor, FontStyles.Normal, theme);
        else
            Style(_title, TextTier.Body, theme.notificationDetailFontSize, theme.notificationTitleColor, FontStyles.Normal, theme);
        _title.text = line.Title;

        _detail.gameObject.SetActive(line.HasDetail);
        _detail.text = line.Detail;
        _rect.sizeDelta = new Vector2(FitWidth(line.HasDetail, theme), _rect.sizeDelta.y);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_rect);
    }

    // Card hugs the longest line; only at notificationWidth does the text start to wrap.
    private float FitWidth(bool hasDetail, InventoryTheme theme)
    {
        float text = PreferredWidth(_title);
        if (hasDetail) text = Mathf.Max(text, PreferredWidth(_detail));
        float chrome = 2f * theme.notificationPadding.x + theme.notificationDiamondSize + RowSpacing;
        return Mathf.Clamp(Mathf.Ceil(text + chrome) + 2f, theme.notificationMinWidth, theme.notificationWidth);
    }

    private static float PreferredWidth(TMP_Text text) =>
        string.IsNullOrEmpty(text.text) ? 0f : text.GetPreferredValues(text.text, float.PositiveInfinity, float.PositiveInfinity).x;

    public void SetVisual(float alpha, float slide)
    {
        Build();
        _group.alpha = alpha;
        _rect.anchoredPosition = new Vector2(0f, -_top + (1f - slide) * _slideDistance);
    }

    public void SetSavedAlpha(float alpha)
    {
        Build();
        if (_savedGroup != null) _savedGroup.alpha = alpha;
    }

    private void Build()
    {
        if (_built) return;
        _built = true;

        InventoryTheme theme = Theme;
        _top = theme.NotificationTop;
        _slideDistance = theme.notificationSlideDistance;

        _rect = (RectTransform)transform;
        _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0.5f, 1f);
        _rect.sizeDelta = new Vector2(theme.notificationWidth, 0f);

        _group = gameObject.GetComponent<CanvasGroup>();
        if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
        _group.interactable = false;
        _group.blocksRaycasts = false;
        _group.alpha = 0f;

        // On its own child: an Image on the layout root reports its sprite's pixel size as preferred size and the
        // ContentSizeFitter would take that instead of the text height.
        var background = NewChild("Background", _rect);
        Stretch(background);
        AddImage(background.gameObject, theme.panelGradient != null ? theme.panelGradient : theme.card9, theme.notificationBackground,
                 theme.panelGradient != null ? Image.Type.Simple : Image.Type.Sliced);
        background.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        var stack = gameObject.AddComponent<VerticalLayoutGroup>();
        stack.padding = new RectOffset(Mathf.RoundToInt(theme.notificationPadding.x), Mathf.RoundToInt(theme.notificationPadding.x),
                                       Mathf.RoundToInt(theme.notificationPadding.y), Mathf.RoundToInt(theme.notificationPadding.y));
        stack.childAlignment = TextAnchor.MiddleCenter;
        stack.childControlWidth = true;
        stack.childControlHeight = true;
        stack.childForceExpandWidth = true;
        stack.childForceExpandHeight = false;
        var fitter = gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var frame = NewChild("Frame", _rect);
        Stretch(frame);
        Image frameImage = AddImage(frame.gameObject, theme.frame, theme.notificationFrameColor, Image.Type.Sliced);
        frameImage.pixelsPerUnitMultiplier = 2f;
        frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        var row = NewChild("Row", _rect);
        var rowLayout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = RowSpacing;
        rowLayout.childAlignment = TextAnchor.MiddleLeft;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        var diamond = NewChild("Diamond", row);
        _diamond = AddImage(diamond.gameObject, theme.diamondOrnament, theme.notificationInfoColor, Image.Type.Simple);
        _diamond.preserveAspect = true;
        var diamondSize = diamond.gameObject.AddComponent<LayoutElement>();
        diamondSize.minWidth = diamondSize.preferredWidth = theme.notificationDiamondSize;
        diamondSize.minHeight = diamondSize.preferredHeight = theme.notificationDiamondSize;

        var texts = NewChild("Texts", row);
        var textLayout = texts.gameObject.AddComponent<VerticalLayoutGroup>();
        textLayout.spacing = 2f;
        textLayout.childControlWidth = true;
        textLayout.childControlHeight = true;
        textLayout.childForceExpandWidth = true;
        textLayout.childForceExpandHeight = false;
        texts.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        _title = NewText("Title", texts, TextAlignmentOptions.Left);
        Style(_title, TextTier.Heading, theme.notificationTitleFontSize, theme.notificationTitleColor, FontStyles.Normal, theme);
        _detail = NewText("Detail", texts, TextAlignmentOptions.Left);
        Style(_detail, TextTier.Body, theme.notificationDetailFontSize, theme.notificationDetailColor, FontStyles.Normal, theme);

        BuildSavedHint(theme);
        SetVisual(0f, 0f);
    }

    private void BuildSavedHint(InventoryTheme theme)
    {
        Transform parent = transform.parent != null ? transform.parent : transform;
        var hint = NewChild("SavedHint", (RectTransform)parent);
        hint.anchorMin = hint.anchorMax = hint.pivot = new Vector2(1f, 0f);
        hint.anchoredPosition = new Vector2(-24f, 24f);
        hint.sizeDelta = new Vector2(260f, 30f);
        _savedGroup = hint.gameObject.AddComponent<CanvasGroup>();
        _savedGroup.interactable = false;
        _savedGroup.blocksRaycasts = false;
        _savedGroup.alpha = 0f;

        TMP_Text label = NewText("Label", hint, TextAlignmentOptions.Right);
        Stretch((RectTransform)label.transform);
        label.text = "Gespeichert";
        Style(label, TextTier.Caption, theme.notificationSavedFontSize, theme.notificationDetailColor, FontStyles.Italic, theme);
    }

    private static void Style(TMP_Text text, TextTier tier, float size, Color color, FontStyles style, InventoryTheme theme)
    {
        ThemeText.Apply(text, tier, size, color, style, 0f, theme);
        ThemeText.Shadow(text, theme.dialogShadowColor);
    }

    private static TMP_Text NewText(string name, RectTransform parent, TextAlignmentOptions alignment)
    {
        var text = NewChild(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        text.alignment = alignment;
        text.raycastTarget = false;
        text.enableWordWrapping = true;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    private static Image AddImage(GameObject target, Sprite sprite, Color color, Image.Type type)
    {
        var image = target.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        if (sprite != null) image.type = type;
        return image;
    }

    private static RectTransform NewChild(string name, RectTransform parent)
    {
        var child = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
