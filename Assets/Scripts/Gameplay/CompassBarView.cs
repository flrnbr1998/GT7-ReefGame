using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive view of the compass bar (top centre of the HUD). Riff → Setup Compass Bar places the object and assigns
// theme + map glyphs; the view builds its own children in Awake (bar, ticks, direction letters, centre mark and a
// pool of markers) so the look is reproducible from code. Per frame it only moves pooled objects.
[RequireComponent(typeof(RectTransform))]
public class CompassBarView : MonoBehaviour, ICompassBarView
{
    private const float LetterLift = 4f;
    private static readonly string[] Directions = { "N", "NO", "O", "SO", "S", "SW", "W", "NW" };

    [SerializeField] private InventoryTheme _theme;
    [Tooltip("Baked by Riff → Bake Reef Map (ReefMap_QuestGiver.png): the \"!\" of a giver with a waiting quest.")]
    [SerializeField] private Sprite _questGiverSprite;
    [Tooltip("Baked by Riff → Bake Reef Map (ReefMap_Trade.png): the reefs (craft stations), tinted in their map colour.")]
    [SerializeField] private Sprite _landmarkSprite;
    [SerializeField] private int _initialMarkers = 16;

    private sealed class Tick
    {
        public RectTransform rect;
        public Image image;
        public float angle;
        public TMP_Text letter;
        public Color letterColor;
        public Color tickColor;
    }

    private sealed class Marker
    {
        public GameObject root;
        public RectTransform rect;
        public Image icon;
        public Image height;
        public TMP_Text count;
        public TMP_Text label;
        public TMP_Text distance;
        public CanvasGroup group;
    }

    private readonly List<Tick> _ticks = new List<Tick>();
    private readonly List<Marker> _markers = new List<Marker>();
    private RectTransform _rect;
    private RectTransform _strip;
    private RectTransform _markerLayer;
    private CanvasGroup _group;
    private float _tickSpacing = 15f;
    private float _edgeFadeFraction = 0.25f;
    private bool _built;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    public float HalfWidth
    {
        get
        {
            if (_rect == null) _rect = (RectTransform)transform;
            // Markers stay clear of the pointed ends.
            return Mathf.Max(10f, _rect.rect.width * 0.5f - Theme.compassHeight * 0.6f);
        }
    }

    private void Awake() => Build();

    public void SetVisible(bool visible)
    {
        Build();
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
    }

    public void SetAlpha(float alpha)
    {
        Build();
        _group.alpha = alpha;
    }

    public void SetHeading(float heading, float fieldOfView)
    {
        Build();
        float halfWidth = HalfWidth;
        foreach (Tick tick in _ticks)
        {
            float delta = CompassBarMath.DeltaAngle(heading, tick.angle);
            float fade = CompassBarMath.EdgeFade(delta, fieldOfView, _edgeFadeFraction);
            bool shown = fade > 0f;
            if (tick.rect.gameObject.activeSelf != shown) tick.rect.gameObject.SetActive(shown);
            if (!shown) continue;

            float x = CompassBarMath.BarPosition(delta, fieldOfView, halfWidth);
            tick.rect.anchoredPosition = new Vector2(x, tick.rect.anchoredPosition.y);
            tick.image.color = WithAlpha(tick.tickColor, tick.tickColor.a * fade);
            if (tick.letter == null) continue;
            tick.letter.rectTransform.anchoredPosition = new Vector2(x, LetterLift); // above the long tick
            tick.letter.color = WithAlpha(tick.letterColor, tick.letterColor.a * fade);
        }
    }

    public void Configure(float tickSpacing, float edgeFadeFraction)
    {
        _edgeFadeFraction = edgeFadeFraction;
        float spacing = Mathf.Clamp(tickSpacing, 5f, 45f);
        if (_built && Mathf.Approximately(spacing, _tickSpacing)) return;
        _tickSpacing = spacing;
        if (!_built) return;
        for (int i = _strip.childCount - 1; i >= 0; i--) Destroy(_strip.GetChild(i).gameObject);
        BuildTicks(Theme);
    }

    public void SetMarkers(IReadOnlyList<CompassMarkerLine> markers)
    {
        Build();
        InventoryTheme theme = Theme;
        int used = 0;
        for (int i = 0; i < markers.Count; i++)
        {
            CompassMarkerLine line = markers[i];
            if (!line.Visible) continue;
            Marker marker = MarkerAt(used++);
            Show(marker, line, theme);
        }
        for (int i = used; i < _markers.Count; i++)
            if (_markers[i].root.activeSelf) _markers[i].root.SetActive(false);
    }

    private void Show(Marker marker, CompassMarkerLine line, InventoryTheme theme)
    {
        if (!marker.root.activeSelf) marker.root.SetActive(true);

        Sprite sprite;
        Color color;
        float size = theme.compassMarkerSize;
        switch (line.kind)
        {
            case CompassMarkerKind.Trash:
                (sprite, color, size) = (theme.compassDot, theme.compassTrashColor, theme.compassTrashSize);
                break;
            case CompassMarkerKind.Landmark:
                (sprite, color) = (_landmarkSprite != null ? _landmarkSprite : theme.diamondOrnament, Brighten(line.color));
                break;
            case CompassMarkerKind.QuestZone:
                (sprite, color) = (theme.compassQuestZone, theme.mapQuestZoneInk);
                break;
            default:
                bool waiting = line.giverState == QuestGiverMarkerState.Available;
                sprite = waiting ? _questGiverSprite : theme.compassQuestActive;
                color = waiting ? theme.compassQuestGiverColor : theme.compassQuestActiveColor;
                break;
        }

        float y = -line.row * theme.compassRowOffset;
        marker.rect.anchoredPosition = new Vector2(line.x, y);
        marker.group.alpha = line.alpha;
        if (marker.icon.sprite != sprite) marker.icon.sprite = sprite;
        marker.icon.enabled = sprite != null;
        marker.icon.color = color;
        marker.icon.rectTransform.sizeDelta = new Vector2(size, size);

        bool hint = line.heightHint != 0 && theme.compassTriangle != null;
        if (marker.height.gameObject.activeSelf != hint) marker.height.gameObject.SetActive(hint);
        if (hint)
        {
            marker.height.color = color;
            RectTransform h = marker.height.rectTransform;
            h.anchoredPosition = new Vector2(size * 0.5f + 4f, line.heightHint > 0 ? size * 0.3f : -size * 0.3f);
            h.localScale = new Vector3(1f, line.heightHint > 0 ? 1f : -1f, 1f);
        }

        SetText(marker.count, line.countLabel, new Vector2(size * 0.5f + 2f, -size * 0.25f));
        SetText(marker.label, line.label, new Vector2(0f, -size * 0.5f - 2f));
        float distanceY = -size * 0.5f - 2f - (line.label != null ? theme.compassLabelFontSize + 2f : 0f);
        SetText(marker.distance, line.distanceLabel, new Vector2(0f, distanceY));
    }

    private static void SetText(TMP_Text text, string value, Vector2 position)
    {
        bool shown = value != null;
        if (text.gameObject.activeSelf != shown) text.gameObject.SetActive(shown);
        if (!shown) return;
        text.text = value;
        text.rectTransform.anchoredPosition = position;
    }

    // Map colours are muted watercolour tones for parchment; on the dark bar they need more light.
    private static Color Brighten(Color color)
    {
        Color.RGBToHSV(color, out float h, out float s, out float v);
        Color bright = Color.HSVToRGB(h, Mathf.Clamp01(s * 0.9f), Mathf.Max(v, 0.85f));
        bright.a = 1f;
        return bright;
    }

    private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

    // ── Building ──────────────────────────────────────────────────────────────

    private void Build()
    {
        if (_built) return;
        _built = true;
        InventoryTheme theme = Theme;
        _rect = (RectTransform)transform;
        _group = GetComponent<CanvasGroup>();
        if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
        _group.interactable = false;
        _group.blocksRaycasts = false;

        for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);

        RectTransform bar = NewRect("Bar", _rect);
        Stretch(bar, theme.compassHeight);
        AddImage(bar, theme.compassBar, theme.compassBarColor, true);
        RectTransform frame = NewRect("Frame", _rect);
        Stretch(frame, theme.compassHeight);
        AddImage(frame, theme.compassBarFrame, theme.compassFrameColor, true);

        _strip = NewRect("Directions", _rect);
        Stretch(_strip, theme.compassHeight);
        BuildTicks(theme);

        BuildCentreMark(theme);

        _markerLayer = NewRect("Markers", _rect);
        Stretch(_markerLayer, theme.compassHeight);
        for (int i = 0; i < _initialMarkers; i++) MarkerAt(i).root.SetActive(false);
    }

    private void BuildTicks(InventoryTheme theme)
    {
        _ticks.Clear();
        // Fine ticks on the spacing grid, long ticks with a letter on every 45° (also when the grid misses them).
        for (float angle = 0f; angle < 359.99f; angle += _tickSpacing)
            if (!IsMajor(angle)) AddTick(angle, false, theme);
        for (int i = 0; i < Directions.Length; i++) AddTick(i * 45f, true, theme);
    }

    private static bool IsMajor(float angle) => Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 45f) * 45f)) < 0.5f;

    private void AddTick(float angle, bool major, InventoryTheme theme)
    {
        float height = major ? theme.compassLongTickHeight : theme.compassTickHeight;

        RectTransform rect = NewRect(major ? "Tick45" : "Tick", _strip);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(major ? 2f : 1.5f, height);
        rect.anchoredPosition = new Vector2(0f, 3f);
        var tick = new Tick
        {
            rect = rect,
            image = AddImage(rect, theme.fill, theme.compassTickColor, false),
            angle = angle,
            tickColor = theme.compassTickColor,
        };

        if (major)
        {
            int index = Mathf.RoundToInt(angle / 45f) % Directions.Length;
            bool cardinal = index % 2 == 0;
            bool north = index == 0;
            tick.letterColor = north ? theme.compassNorthColor : cardinal ? theme.compassLetterColor : theme.compassMinorLetterColor;
            tick.letter = NewText(Directions[index], _strip, cardinal ? TextTier.Heading : TextTier.Caption,
                cardinal ? theme.compassLetterFontSize : theme.compassMinorLetterFontSize, tick.letterColor,
                cardinal ? FontStyles.Bold : FontStyles.Normal, theme);
            RectTransform letter = tick.letter.rectTransform;
            letter.anchorMin = letter.anchorMax = new Vector2(0.5f, 0.5f);
            letter.pivot = new Vector2(0.5f, 0.5f);
            letter.sizeDelta = new Vector2(48f, theme.compassHeight);
            tick.letter.alignment = TextAlignmentOptions.Center;
            // North stays readable in front of bright water.
            if (north) ThemeText.Shadow(tick.letter, theme.dialogShadowColor);
        }
        _ticks.Add(tick);
    }

    // Fixed "this is where you look" mark: a small diamond above and below the bar.
    private void BuildCentreMark(InventoryTheme theme)
    {
        foreach (bool top in new[] { true, false })
        {
            RectTransform mark = NewRect(top ? "CentreTop" : "CentreBottom", _rect);
            mark.anchorMin = mark.anchorMax = new Vector2(0.5f, 1f);
            mark.pivot = new Vector2(0.5f, 0.5f);
            mark.sizeDelta = new Vector2(12f, 12f);
            mark.anchoredPosition = new Vector2(0f, top ? 0f : -theme.compassHeight);
            AddImage(mark, theme.diamondOrnament, theme.compassCenterColor, false);
        }
    }

    private Marker MarkerAt(int index)
    {
        while (_markers.Count <= index) _markers.Add(NewMarker(_markers.Count));
        return _markers[index];
    }

    private Marker NewMarker(int index)
    {
        InventoryTheme theme = Theme;
        RectTransform rect = NewRect("Marker" + index, _markerLayer);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = Vector2.zero;
        var marker = new Marker { root = rect.gameObject, rect = rect, group = rect.gameObject.AddComponent<CanvasGroup>() };
        marker.group.interactable = false;
        marker.group.blocksRaycasts = false;

        RectTransform icon = NewRect("Icon", rect);
        icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0.5f, 0.5f);
        marker.icon = AddImage(icon, null, Color.white, false);
        marker.icon.preserveAspect = true;

        RectTransform height = NewRect("Height", rect);
        height.anchorMin = height.anchorMax = height.pivot = new Vector2(0.5f, 0.5f);
        height.sizeDelta = new Vector2(8f, 8f);
        marker.height = AddImage(height, theme.compassTriangle, Color.white, false);
        height.gameObject.SetActive(false);

        marker.count = NewLabel("Count", rect, TextTier.Caption, theme.compassLabelFontSize, theme.compassLabelColor,
                                new Vector2(0f, 0.5f), TextAlignmentOptions.Left, theme);
        marker.label = NewLabel("Name", rect, TextTier.Caption, theme.compassLabelFontSize, theme.compassLabelColor,
                                new Vector2(0.5f, 1f), TextAlignmentOptions.Top, theme);
        marker.distance = NewLabel("Distance", rect, TextTier.Caption, theme.compassLabelFontSize, theme.compassDistanceColor,
                                   new Vector2(0.5f, 1f), TextAlignmentOptions.Top, theme);
        return marker;
    }

    private static TMP_Text NewLabel(string name, RectTransform parent, TextTier tier, float size, Color color,
                                     Vector2 pivot, TextAlignmentOptions alignment, InventoryTheme theme)
    {
        TMP_Text text = NewText(string.Empty, parent, tier, size, color, FontStyles.Normal, theme);
        text.name = name;
        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = pivot;
        rect.sizeDelta = new Vector2(220f, size + 6f);
        text.alignment = alignment;
        ThemeText.Shadow(text, theme.dialogShadowColor);
        text.gameObject.SetActive(false);
        return text;
    }

    private static TMP_Text NewText(string value, RectTransform parent, TextTier tier, float size, Color color,
                                    FontStyles style, InventoryTheme theme)
    {
        RectTransform rect = NewRect("Text", parent);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset font = ThemeText.FontOf(TextTier.Body, theme);
        if (font != null) text.font = font;
        ThemeText.Apply(text, tier, size, color, style, 0f, theme);
        text.text = value;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    // Full width, fixed height, hanging from the top edge of the bar object.
    private static void Stretch(RectTransform rect, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(0f, height);
        rect.anchoredPosition = Vector2.zero;
    }

    private static Image AddImage(RectTransform rect, Sprite sprite, Color color, bool sliced)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        if (sliced && sprite != null) image.type = Image.Type.Sliced;
        return image;
    }
}
