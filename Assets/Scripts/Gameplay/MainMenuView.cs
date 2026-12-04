using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

// Passive view of MainMenu.unity. The whole UI is built from code in Awake (reproducible, no prefab to keep in
// sync): letterbox, title with ornament, plain text list on the 3D scene, load list, settings, character
// creation panel with rows and preview, confirm box, fade transition. Colours and sprites from InventoryTheme.
public class MainMenuView : MonoBehaviour, IMainMenuView
{
    private const float Letterbox = 64f;
    private const float LeftMargin = 150f;
    private const float RowHeight = 64f;
    private const float PanelWidth = 520f;
    private const float FadeSeconds = 0.7f;
    private const int BubbleCount = 14;

    [SerializeField] private InventoryTheme _theme;
    [Tooltip("Shown as the big title on the left. Open design question: final game title.")]
    [SerializeField] private string _title = "RIFF";
    [SerializeField] private string _subtitle = "Ein Riff kehrt zurück";
    [Tooltip("Active on the title, load and settings screens.")]
    [SerializeField] private GameObject _menuCamera;
    [Tooltip("Active during character creation; looks at the preview stage.")]
    [SerializeField] private GameObject _previewCamera;
    [SerializeField] private AnimalModelPreview _preview;
    [Tooltip("Degrees the preview turns per pixel dragged.")]
    [SerializeField] private float _dragDegreesPerPixel = 0.4f;

    public event Action<int> OnItemHovered;
    public event Action<int> OnItemClicked;
    public event Action<int> OnSlotHovered;
    public event Action<int> OnSlotClicked;
    public event Action<int> OnSlotDeleteClicked;
    public event Action<int> OnRowHovered;
    public event Action<int> OnRowClicked;
    public event Action<int, int> OnRowStepClicked;
    public event Action<string> OnNameChanged;
    public event Action<bool> OnConfirmAnswered;
    public event Action OnBackClicked;
    public event Action OnStartClicked;
    public event Action<float> OnPreviewDragged;
    public event Action<float> OnPreviewScrolled;

    private InventoryTheme _t;
    private PlayerAnimalCatalog _catalog;
    private RectTransform _root;
    private RectTransform _mainScreen, _loadScreen, _settingsScreen, _characterScreen;
    private RectTransform _itemList, _slotList, _settingsRows, _characterRows;
    private readonly List<TMP_Text> _items = new List<TMP_Text>();
    private readonly List<Image> _itemMarkers = new List<Image>();
    private readonly List<MenuItemLine> _itemLines = new List<MenuItemLine>();
    private readonly List<Image> _slotCards = new List<Image>();
    private readonly List<RowWidgets> _rows = new List<RowWidgets>();
    private RectTransform _activeRows;
    private TMP_InputField _nameInput;
    private RectTransform _confirm;
    private TMP_Text _confirmText;
    private TMP_Text _status;
    private Image _fade;
    private readonly List<Image> _bubbles = new List<Image>();
    private int _selectedItem = -1;

    private sealed class RowWidgets
    {
        public Image Background;
        public Outline Glow;
        public TMP_Text Label;
        public TMP_Text Value;
        public RectTransform SliderTrack;
        public RectTransform SliderFill;
        public RectTransform SliderMarker;
    }

    [Inject]
    public void Construct(IObjectResolver resolver) => resolver.TryResolve(out _catalog);

    public bool IsTextInputFocused => _nameInput != null && _nameInput.isFocused;

    private void Awake()
    {
        _t = InventoryTheme.OrDefault(_theme);
        Build();
    }

    // ── IMainMenuView ─────────────────────────────────────────────────────────

    public void ShowScreen(MenuScreen screen)
    {
        _mainScreen.gameObject.SetActive(screen == MenuScreen.Main);
        _loadScreen.gameObject.SetActive(screen == MenuScreen.Load);
        _settingsScreen.gameObject.SetActive(screen == MenuScreen.Settings);
        _characterScreen.gameObject.SetActive(screen == MenuScreen.CharacterCreation);
        _activeRows = screen == MenuScreen.Settings ? _settingsRows : screen == MenuScreen.CharacterCreation ? _characterRows : null;
        if (_menuCamera != null) _menuCamera.SetActive(screen != MenuScreen.CharacterCreation || _previewCamera == null);
        if (_previewCamera != null) _previewCamera.SetActive(screen == MenuScreen.CharacterCreation);
        if (screen != MenuScreen.CharacterCreation) FocusNameInput(false);
    }

    public void SetItems(IReadOnlyList<MenuItemLine> items)
    {
        Clear(_itemList);
        _items.Clear();
        _itemMarkers.Clear();
        _itemLines.Clear();
        float y = 0f;
        for (int i = 0; i < items.Count; i++)
        {
            MenuItemLine line = items[i];
            _itemLines.Add(line);
            if (line.GapBefore) y -= 28f;
            int index = i;
            TMP_Text text = Text(_itemList, line.Label, TextTier.Heading, 26f, line.Enabled ? _t.text : _t.inactive,
                                 TextAlignmentOptions.Left, spacing: 6f);
            Place(text.rectTransform, new Vector2(28f, y), new Vector2(420f, 40f), new Vector2(0f, 1f));
            Image marker = Img(_itemList, _t.diamondOrnament, _t.accent);
            Place(marker.rectTransform, new Vector2(0f, y - 12f), new Vector2(16f, 16f), new Vector2(0f, 1f));
            marker.enabled = false;
            text.raycastTarget = true;
            MenuPointerTarget target = text.gameObject.AddComponent<MenuPointerTarget>();
            target.Entered = () => OnItemHovered?.Invoke(index);
            target.Clicked = () => OnItemClicked?.Invoke(index);
            _items.Add(text);
            _itemMarkers.Add(marker);
            y -= 44f;
        }
        _selectedItem = -1;
    }

    public void SelectItem(int index)
    {
        _selectedItem = index;
        for (int i = 0; i < _items.Count; i++)
        {
            bool selected = i == index;
            _items[i].color = !_itemLines[i].Enabled ? _t.inactive : selected ? Color.white : _t.textMuted;
            _itemMarkers[i].enabled = selected;
        }
    }

    public void SetSlots(IReadOnlyList<SaveSlotLine> slots)
    {
        Clear(_slotList);
        _slotCards.Clear();
        for (int i = 0; i < slots.Count; i++)
        {
            SaveSlotLine slot = slots[i];
            int index = i;
            Image card = Img(_slotList, _t.card9, new Color(1f, 1f, 1f, 0.06f));
            card.type = _t.card9 != null ? Image.Type.Sliced : Image.Type.Simple;
            Place(card.rectTransform, new Vector2(0f, -i * 108f), new Vector2(PanelWidth - 40f, 96f), new Vector2(0f, 1f));
            card.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0f);
            MenuPointerTarget target = card.gameObject.AddComponent<MenuPointerTarget>();
            target.Entered = () => OnSlotHovered?.Invoke(index);
            target.Clicked = () => OnSlotClicked?.Invoke(index);

            Image portrait = Img(card.rectTransform, PortraitOf(slot.Animal), Color.white);
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            Place(portrait.rectTransform, new Vector2(12f, -12f), new Vector2(72f, 72f), new Vector2(0f, 1f));

            TMP_Text name = Text(card.rectTransform, slot.PlayerName, TextTier.Heading, 24f, slot.Corrupted ? _t.accent : _t.text, TextAlignmentOptions.Left);
            Place(name.rectTransform, new Vector2(100f, -10f), new Vector2(300f, 30f), new Vector2(0f, 1f));
            string details = slot.Corrupted
                ? slot.Problem
                : $"{PlayerAnimalNames.DisplayName(slot.Animal)} · {slot.ReefStateWord}\n{slot.PlayTime} · {slot.LastPlayed}";
            TMP_Text info = Text(card.rectTransform, details, TextTier.Caption, 16f, _t.textMuted, TextAlignmentOptions.TopLeft);
            Place(info.rectTransform, new Vector2(100f, -42f), new Vector2(300f, 48f), new Vector2(0f, 1f));

            if (!slot.Corrupted)
            {
                Image track = Img(card.rectTransform, null, _t.track);
                Place(track.rectTransform, new Vector2(-50f, -20f), new Vector2(90f, 6f), new Vector2(1f, 1f));
                Image fill = Img(track.rectTransform, null, _t.progress);
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = new Vector2(slot.Wellness01, 1f);
                fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            }

            TMP_Text delete = Text(card.rectTransform, "×", TextTier.Body, 30f, _t.textMuted, TextAlignmentOptions.Center);
            delete.raycastTarget = true;
            Place(delete.rectTransform, new Vector2(-10f, -48f), new Vector2(36f, 36f), new Vector2(1f, 1f));
            MenuPointerTarget deleteTarget = delete.gameObject.AddComponent<MenuPointerTarget>();
            deleteTarget.Clicked = () => OnSlotDeleteClicked?.Invoke(index);
            _slotCards.Add(card);
        }
    }

    public void SelectSlot(int index)
    {
        for (int i = 0; i < _slotCards.Count; i++)
        {
            bool selected = i == index;
            _slotCards[i].color = selected ? new Color(1f, 1f, 1f, 0.14f) : new Color(1f, 1f, 1f, 0.06f);
            _slotCards[i].GetComponent<Outline>().effectColor = selected ? _t.brass : new Color(0f, 0f, 0f, 0f);
        }
    }

    public void SetRows(IReadOnlyList<MenuRowLine> rows)
    {
        if (_activeRows == null) return;
        bool rebuild = _rows.Count != rows.Count || _rows.Count == 0 || _rows[0].Background.transform.parent != _activeRows;
        if (rebuild) BuildRows(rows);
        for (int i = 0; i < rows.Count; i++)
        {
            RowWidgets row = _rows[i];
            row.Label.text = rows[i].Label;
            if (!rows[i].IsTextInput) row.Value.text = rows[i].Value;
            bool slider = rows[i].Slider >= 0f;
            row.SliderTrack.gameObject.SetActive(slider);
            if (!slider) continue;
            float v = Mathf.Clamp01(rows[i].Slider);
            row.SliderFill.anchorMax = new Vector2(v, 1f);
            row.SliderMarker.anchorMin = row.SliderMarker.anchorMax = new Vector2(v, 0.5f);
        }
    }

    public void SelectRow(int index)
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            bool selected = i == index;
            _rows[i].Background.color = selected ? new Color(1f, 1f, 1f, 0.12f) : new Color(1f, 1f, 1f, 0.05f);
            _rows[i].Glow.effectColor = selected ? new Color(_t.bleached.r, _t.bleached.g, _t.bleached.b, 0.9f) : new Color(0f, 0f, 0f, 0f);
        }
    }

    public void SetNameInput(string name)
    {
        if (_nameInput != null) _nameInput.SetTextWithoutNotify(name ?? string.Empty);
    }

    public void FocusNameInput(bool focused)
    {
        if (_nameInput == null || _nameInput.gameObject == null) return;
        if (focused && _nameInput.gameObject.activeInHierarchy) _nameInput.ActivateInputField();
        else if (!focused && _nameInput.isFocused) _nameInput.DeactivateInputField();
    }

    public void ShowConfirm(string question)
    {
        _confirmText.text = question;
        _confirm.gameObject.SetActive(true);
        _confirm.SetAsLastSibling();
    }

    public void HideConfirm() => _confirm.gameObject.SetActive(false);

    public void SetStatus(string text) => _status.text = text ?? string.Empty;

    public void ShowPreview(PlayerAnimal animal, PlayerLook look)
    {
        if (_preview != null) _preview.Show(animal, look, _catalog);
    }

    public void RotatePreview(float degrees)
    {
        if (_preview != null) _preview.Rotate(degrees);
    }

    public void ZoomPreview(float steps)
    {
        if (_preview != null) _preview.Zoom(steps * 0.25f);
    }

    public void PlayTransition(Action whenDark) => StartCoroutine(Transition(whenDark));

    // ── Building ──────────────────────────────────────────────────────────────

    private void Build()
    {
        // Explicit checks: in the editor GetComponent returns a fake null that ?? does not see.
        Canvas canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        if (gameObject.GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
        _root = (RectTransform)transform;

        BuildPreviewDragArea();
        BuildLetterbox();
        _mainScreen = NewScreen("Main");
        BuildTitle(_mainScreen);
        _itemList = Area(_mainScreen, "Items", new Vector2(LeftMargin, -560f), new Vector2(460f, 320f));

        _loadScreen = NewScreen("Load");
        RectTransform loadPanel = Panel(_loadScreen, "LADEN", "SPIELSTÄNDE");
        _slotList = Area(loadPanel, "Slots", new Vector2(20f, -130f), new Vector2(PanelWidth - 40f, 680f));

        _settingsScreen = NewScreen("Settings");
        RectTransform settingsPanel = Panel(_settingsScreen, "EINSTELLUNGEN", "SPIEL");
        _settingsRows = Area(settingsPanel, "Rows", new Vector2(20f, -130f), new Vector2(PanelWidth - 40f, 400f));

        _characterScreen = NewScreen("Character");
        BuildCharacterScreen();

        _status = Text(_root, string.Empty, TextTier.Caption, 20f, _t.textMuted, TextAlignmentOptions.Center, FontStyles.Italic);
        Place(_status.rectTransform, new Vector2(0f, Letterbox + 70f), new Vector2(1200f, 34f), new Vector2(0.5f, 0f));

        BuildConfirm();
        BuildFade();
        ShowScreen(MenuScreen.Main);
    }

    private void BuildLetterbox()
    {
        foreach (float y in new[] { 0f, 1f })
        {
            Image bar = Img(_root, null, Color.black);
            bar.raycastTarget = false;
            RectTransform rect = bar.rectTransform;
            rect.anchorMin = new Vector2(0f, y);
            rect.anchorMax = new Vector2(1f, y);
            rect.pivot = new Vector2(0.5f, y);
            rect.sizeDelta = new Vector2(0f, Letterbox);
            rect.anchoredPosition = Vector2.zero;
        }
    }

    private void BuildTitle(RectTransform parent)
    {
        TMP_Text title = Text(parent, _title, TextTier.Title, 120f, _t.brass, TextAlignmentOptions.Left, FontStyles.Bold, 18f);
        ThemeText.Shadow(title, new Color(0f, 0f, 0f, 0.8f));
        Place(title.rectTransform, new Vector2(LeftMargin, -230f), new Vector2(700f, 140f), new Vector2(0f, 1f));

        Image left = Img(parent, _t.diamondOrnament, _t.brass);
        Place(left.rectTransform, new Vector2(LeftMargin + 4f, -386f), new Vector2(14f, 14f), new Vector2(0f, 1f));
        TMP_Text subtitle = Text(parent, _subtitle.ToUpperInvariant(), TextTier.Caption, 20f, _t.text, TextAlignmentOptions.Left,
                                 spacing: 8f);
        Place(subtitle.rectTransform, new Vector2(LeftMargin + 30f, -376f), new Vector2(520f, 34f), new Vector2(0f, 1f));
        Image line = Img(parent, _t.dividerLine, _t.brass);
        Place(line.rectTransform, new Vector2(LeftMargin, -416f), new Vector2(420f, 3f), new Vector2(0f, 1f));
    }

    private void BuildCharacterScreen()
    {
        TMP_Text heading = Text(_characterScreen, "ERSCHEINUNG", TextTier.Title, 52f, _t.text, TextAlignmentOptions.Left,
                                FontStyles.Bold, 10f);
        Place(heading.rectTransform, new Vector2(70f, -Letterbox - 20f), new Vector2(520f, 64f), new Vector2(0f, 1f));
        TMP_Text sub = Text(_characterScreen, "CHARAKTERERSTELLUNG", TextTier.Heading, 22f, _t.textMuted,
                            TextAlignmentOptions.Left, spacing: 6f);
        Place(sub.rectTransform, new Vector2(600f, -Letterbox - 40f), new Vector2(520f, 34f), new Vector2(0f, 1f));

        RectTransform panel = Panel(_characterScreen, null, null);
        Image tab = Img(panel, null, _t.tabActive);
        Place(tab.rectTransform, new Vector2(20f, -20f), new Vector2(PanelWidth - 40f, 40f), new Vector2(0f, 1f));
        TMP_Text tabLabel = Text(tab.rectTransform, "BASIS", TextTier.Heading, 20f, _t.text, TextAlignmentOptions.Center,
                                 spacing: 6f);
        Stretch(tabLabel.rectTransform);
        TMP_Text hint = Text(tab.rectTransform, "Q  E", TextTier.Caption, 16f, _t.textMuted, TextAlignmentOptions.Right);
        Stretch(hint.rectTransform, 12f);
        _characterRows = Area(panel, "Rows", new Vector2(20f, -80f), new Vector2(PanelWidth - 40f, 400f));

        Pill(_characterScreen, "INS RIFF  ⏎", new Vector2(0f, Letterbox + 120f), _t.progress).Clicked =
            () => OnStartClicked?.Invoke();
        Pill(_characterScreen, "Weitere Einstellungen (bald)", new Vector2(0f, Letterbox + 170f), _t.textMuted);

        TMP_Text keys = Text(_characterScreen,
            "<b>↑↓</b> Auswahl   ·   <b>←→</b> Ändern   ·   <b>Mausrad</b> Zoom   ·   <b>Ziehen / A D</b> Drehen   ·   <b>Enter</b> Ins Riff   ·   <b>Esc</b> Zurück",
            TextTier.Caption, 18f, _t.text, TextAlignmentOptions.Center);
        Place(keys.rectTransform, new Vector2(0f, Letterbox + 18f), new Vector2(1500f, 32f), new Vector2(0.5f, 0f));
    }

    private void BuildRows(IReadOnlyList<MenuRowLine> lines)
    {
        Clear(_activeRows);
        _rows.Clear();
        _nameInput = null;
        for (int i = 0; i < lines.Count; i++)
        {
            int index = i;
            var row = new RowWidgets();
            row.Background = Img(_activeRows, null, new Color(1f, 1f, 1f, 0.05f));
            Place(row.Background.rectTransform, new Vector2(0f, -i * (RowHeight + 10f)), new Vector2(PanelWidth - 40f, RowHeight), new Vector2(0f, 1f));
            row.Glow = row.Background.gameObject.AddComponent<Outline>();
            row.Glow.effectDistance = new Vector2(2f, -2f);
            MenuPointerTarget target = row.Background.gameObject.AddComponent<MenuPointerTarget>();
            target.Entered = () => OnRowHovered?.Invoke(index);
            target.Clicked = () => OnRowClicked?.Invoke(index);

            row.Label = Text(row.Background.rectTransform, lines[i].Label, TextTier.Heading, 15f, _t.textMuted,
                             TextAlignmentOptions.TopLeft, spacing: 4f);
            Place(row.Label.rectTransform, new Vector2(14f, -6f), new Vector2(300f, 22f), new Vector2(0f, 1f));

            if (lines[i].IsTextInput) BuildNameInput(row);
            else
            {
                row.Value = Text(row.Background.rectTransform, lines[i].Value, TextTier.Body, 22f, _t.text,
                                 TextAlignmentOptions.BottomRight, FontStyles.Bold);
                Place(row.Value.rectTransform, new Vector2(-40f, 6f), new Vector2(280f, 30f), new Vector2(1f, 0f));
            }

            row.SliderTrack = Img(row.Background.rectTransform, null, _t.track).rectTransform;
            Place(row.SliderTrack, new Vector2(14f, 12f), new Vector2(180f, 4f), new Vector2(0f, 0f));
            Image fill = Img(row.SliderTrack, null, _t.accent);
            row.SliderFill = fill.rectTransform;
            row.SliderFill.anchorMin = Vector2.zero;
            row.SliderFill.offsetMin = row.SliderFill.offsetMax = Vector2.zero;
            Image marker = Img(row.SliderTrack, _t.diamondOrnament, _t.bleached);
            row.SliderMarker = marker.rectTransform;
            row.SliderMarker.sizeDelta = new Vector2(12f, 12f);

            if (!lines[i].IsTextInput)
            {
                TMP_Text less = Arrow(row.Background.rectTransform, "‹", new Vector2(-330f, 0f));
                less.GetComponent<MenuPointerTarget>().Clicked = () => OnRowStepClicked?.Invoke(index, -1);
                TMP_Text more = Arrow(row.Background.rectTransform, "›", new Vector2(-10f, 0f));
                more.GetComponent<MenuPointerTarget>().Clicked = () => OnRowStepClicked?.Invoke(index, 1);
            }
            _rows.Add(row);
        }
    }

    private void BuildNameInput(RowWidgets row)
    {
        var go = new GameObject("NameInput", typeof(RectTransform));
        go.transform.SetParent(row.Background.transform, false);
        var rect = (RectTransform)go.transform;
        Place(rect, new Vector2(-14f, 6f), new Vector2(320f, 32f), new Vector2(1f, 0f));
        var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
        area.transform.SetParent(go.transform, false);
        Stretch((RectTransform)area.transform);
        TMP_Text text = Text((RectTransform)area.transform, string.Empty, TextTier.Body, 22f, _t.text, TextAlignmentOptions.Right);
        Stretch(text.rectTransform);
        TMP_Text placeholder = Text((RectTransform)area.transform, "Name eingeben …", TextTier.Body, 22f, _t.inactive,
                                    TextAlignmentOptions.Right, FontStyles.Italic);
        Stretch(placeholder.rectTransform);

        _nameInput = go.AddComponent<TMP_InputField>();
        _nameInput.textViewport = (RectTransform)area.transform;
        _nameInput.textComponent = (TextMeshProUGUI)text;
        _nameInput.placeholder = placeholder;
        _nameInput.characterLimit = PlayerAnimalNames.MaxNameLength;
        _nameInput.onValueChanged.AddListener(value => OnNameChanged?.Invoke(value));
        row.Value = text;
    }

    private void BuildPreviewDragArea()
    {
        Image area = Img(_root, null, new Color(0f, 0f, 0f, 0f));
        area.rectTransform.anchorMin = new Vector2(0.35f, 0f);
        area.rectTransform.anchorMax = Vector2.one;
        area.rectTransform.offsetMin = area.rectTransform.offsetMax = Vector2.zero;
        MenuPointerTarget target = area.gameObject.AddComponent<MenuPointerTarget>();
        target.Dragged = delta => OnPreviewDragged?.Invoke(-delta.x * _dragDegreesPerPixel);
        target.Scrolled = steps => OnPreviewScrolled?.Invoke(steps);
    }

    private void BuildConfirm()
    {
        Image shade = Img(_root, null, _t.worldShade);
        _confirm = shade.rectTransform;
        Stretch(_confirm);
        Image box = Img(_confirm, _t.panelGradient, _t.deepTop);
        Place(box.rectTransform, Vector2.zero, new Vector2(640f, 220f), new Vector2(0.5f, 0.5f));
        box.gameObject.AddComponent<Outline>().effectColor = _t.brass;
        _confirmText = Text(box.rectTransform, string.Empty, TextTier.Body, 24f, _t.text, TextAlignmentOptions.Center);
        Place(_confirmText.rectTransform, new Vector2(0f, -24f), new Vector2(580f, 110f), new Vector2(0.5f, 1f));
        TMP_Text yes = Arrow(box.rectTransform, "JA  ⏎", new Vector2(-120f, 24f));
        yes.GetComponent<MenuPointerTarget>().Clicked = () => OnConfirmAnswered?.Invoke(true);
        TMP_Text no = Arrow(box.rectTransform, "NEIN  Esc", new Vector2(120f, 24f));
        no.GetComponent<MenuPointerTarget>().Clicked = () => OnConfirmAnswered?.Invoke(false);
        foreach (TMP_Text option in new[] { yes, no })
        {
            option.rectTransform.anchorMin = option.rectTransform.anchorMax = option.rectTransform.pivot = new Vector2(0.5f, 0f);
            option.rectTransform.sizeDelta = new Vector2(200f, 40f);
        }
        _confirm.gameObject.SetActive(false);
    }

    private void BuildFade()
    {
        _fade = Img(_root, null, new Color(0f, 0f, 0f, 0f));
        Stretch(_fade.rectTransform);
        _fade.raycastTarget = false;
        for (int i = 0; i < BubbleCount; i++)
        {
            Image bubble = Img(_fade.rectTransform, _t.bubble, new Color(1f, 1f, 1f, 0f));
            bubble.raycastTarget = false;
            _bubbles.Add(bubble);
        }
    }

    private IEnumerator Transition(Action whenDark)
    {
        _fade.raycastTarget = true;
        _fade.transform.SetAsLastSibling();
        var random = new System.Random();
        var starts = new Vector2[_bubbles.Count];
        for (int i = 0; i < _bubbles.Count; i++)
        {
            float size = 16f + (float)random.NextDouble() * 40f;
            _bubbles[i].rectTransform.sizeDelta = new Vector2(size, size);
            starts[i] = new Vector2((float)random.NextDouble() * 1800f - 900f, -600f - (float)random.NextDouble() * 300f);
        }
        for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
        {
            float k = t / FadeSeconds;
            _fade.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, k));
            for (int i = 0; i < _bubbles.Count; i++)
            {
                _bubbles[i].rectTransform.anchoredPosition = starts[i] + new Vector2(0f, k * 1300f);
                _bubbles[i].color = new Color(1f, 1f, 1f, 0.6f * Mathf.Sin(k * Mathf.PI));
            }
            yield return null;
        }
        _fade.color = Color.black;
        yield return null;
        whenDark?.Invoke();
    }

    // ── Small builders ────────────────────────────────────────────────────────

    private RectTransform NewScreen(string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(_root, false);
        var rect = (RectTransform)go.transform;
        Stretch(rect);
        return rect;
    }

    // Dark deep-sea panel on the left with brass outline; optional heading + caption.
    private RectTransform Panel(RectTransform screen, string heading, string caption)
    {
        Image panel = Img(screen, _t.panelGradient, _t.deepBottom);
        panel.rectTransform.anchorMin = new Vector2(0f, 0f);
        panel.rectTransform.anchorMax = new Vector2(0f, 1f);
        panel.rectTransform.pivot = new Vector2(0f, 1f);
        panel.rectTransform.sizeDelta = new Vector2(PanelWidth, -2f * Letterbox - 260f);
        panel.rectTransform.anchoredPosition = new Vector2(70f, -Letterbox - 110f);
        var outline = panel.gameObject.AddComponent<Outline>();
        outline.effectColor = _t.brass;
        outline.effectDistance = new Vector2(2f, -2f);
        if (heading != null)
        {
            TMP_Text title = Text(panel.rectTransform, heading, TextTier.Heading, 34f, _t.text, TextAlignmentOptions.Left,
                                  spacing: 8f);
            Place(title.rectTransform, new Vector2(20f, -24f), new Vector2(PanelWidth - 40f, 44f), new Vector2(0f, 1f));
            TMP_Text sub = Text(panel.rectTransform, caption, TextTier.Caption, 16f, _t.textMuted, TextAlignmentOptions.Left,
                                spacing: 6f);
            Place(sub.rectTransform, new Vector2(20f, -72f), new Vector2(PanelWidth - 40f, 24f), new Vector2(0f, 1f));
            TMP_Text back = Arrow(panel.rectTransform, "‹ ZURÜCK  Esc", new Vector2(-20f, -28f));
            back.alignment = TextAlignmentOptions.Right;
            back.rectTransform.anchorMin = back.rectTransform.anchorMax = back.rectTransform.pivot = new Vector2(1f, 1f);
            back.rectTransform.sizeDelta = new Vector2(200f, 30f);
            back.GetComponent<MenuPointerTarget>().Clicked = () => OnBackClicked?.Invoke();
        }
        return panel.rectTransform;
    }

    private static RectTransform Area(RectTransform parent, string name, Vector2 topLeft, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        Place(rect, topLeft, size, new Vector2(0f, 1f));
        return rect;
    }

    private MenuPointerTarget Pill(RectTransform parent, string label, Vector2 bottomCentre, Color color)
    {
        Image pill = Img(parent, _t.keyCapSprite, _t.keyCap);
        pill.type = _t.keyCapSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        Place(pill.rectTransform, bottomCentre, new Vector2(320f, 40f), new Vector2(0.5f, 0f));
        TMP_Text text = Text(pill.rectTransform, label, TextTier.Heading, 18f, color, TextAlignmentOptions.Center, spacing: 3f);
        Stretch(text.rectTransform);
        return pill.gameObject.AddComponent<MenuPointerTarget>();
    }

    private TMP_Text Arrow(RectTransform parent, string label, Vector2 anchoredPosition)
    {
        TMP_Text text = Text(parent, label, TextTier.Heading, 26f, _t.text, TextAlignmentOptions.Center);
        text.raycastTarget = true;
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = new Vector2(1f, 0.5f);
        text.rectTransform.sizeDelta = new Vector2(30f, 40f);
        text.rectTransform.anchoredPosition = anchoredPosition;
        text.gameObject.AddComponent<MenuPointerTarget>();
        return text;
    }

    private Sprite PortraitOf(PlayerAnimal animal)
    {
        PlayerAnimalCatalog.Entry entry = _catalog != null ? _catalog.Find(animal) : null;
        return entry != null ? entry.portrait : null;
    }

    private TMP_Text Text(RectTransform parent, string text, TextTier tier, float size, Color color,
                          TextAlignmentOptions alignment, FontStyles style = FontStyles.Normal, float spacing = 0f)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var label = go.AddComponent<TextMeshProUGUI>();
        label.text = text;
        ThemeText.Apply(label, tier, size, color, style, spacing, _t);
        label.alignment = alignment;
        label.raycastTarget = false;
        label.enableWordWrapping = true;
        return label;
    }

    private static Image Img(RectTransform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(sprite != null ? sprite.name : "Image", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        return image;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size, Vector2 anchor)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect, float padding = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, 0f);
        rect.offsetMax = new Vector2(-padding, 0f);
    }

    private static void Clear(RectTransform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--) Destroy(parent.GetChild(i).gameObject);
    }
}
