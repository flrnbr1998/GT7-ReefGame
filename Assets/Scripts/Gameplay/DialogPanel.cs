using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive dialog UI: letterbox bars, bottom gradient, subtitle with speaker name and the answer list bottom left.
// Built by Riff → Setup Dialog UI; all colours and sizes come from InventoryTheme. Animates in unscaled time.
public class DialogPanel : MonoBehaviour, IDialogView
{
    [SerializeField] private InventoryTheme _theme;
    [SerializeField] private RectTransform _letterboxTop;
    [SerializeField] private RectTransform _letterboxBottom;
    [SerializeField] private CanvasGroup _content;
    [SerializeField] private Image _gradient;
    [SerializeField] private TMP_Text _speaker;
    [SerializeField] private TMP_Text _line;
    [SerializeField] private TMP_Text _continueHint;
    [SerializeField] private RectTransform _optionsRoot;
    [SerializeField] private DialogOptionView _optionTemplate;

    private readonly List<DialogOptionView> _optionViews = new List<DialogOptionView>();
    private readonly List<DialogOptionLine> _options = new List<DialogOptionLine>();
    private Material _shadowMaterial;
    private Texture2D _gradientTexture;
    private float _progress;
    private bool _visible;
    private int _selected = -1;

    public event Action<int> OnOptionHovered;
    public event Action<int> OnOptionClicked;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private void Awake()
    {
        if (_optionTemplate != null) _optionTemplate.gameObject.SetActive(false);
        ApplyTheme();
        ApplyProgress(0f);
    }

    private void OnDestroy()
    {
        if (_shadowMaterial != null) Destroy(_shadowMaterial);
        if (_gradientTexture != null) Destroy(_gradientTexture);
    }

    private void Update()
    {
        float target = _visible ? 1f : 0f;
        if (Mathf.Approximately(_progress, target)) return;
        _progress = Mathf.MoveTowards(_progress, target, Time.unscaledDeltaTime / Theme.dialogTransitionSeconds);
        ApplyProgress(_progress);
    }

    // ── IDialogView ───────────────────────────────────────────────────────────

    public void SetVisible(bool visible)
    {
        _visible = visible;
        if (_content == null) return;
        _content.interactable = visible;
        _content.blocksRaycasts = visible;
    }

    public int SetLine(string speaker, string text)
    {
        bool hasSpeaker = !string.IsNullOrEmpty(speaker);
        if (_speaker != null)
        {
            _speaker.gameObject.SetActive(hasSpeaker);
            _speaker.text = hasSpeaker ? speaker + ":" : string.Empty;
        }
        if (_line == null) return 0;

        _line.text = text ?? string.Empty;
        _line.maxVisibleCharacters = int.MaxValue;
        _line.ForceMeshUpdate();
        return _line.textInfo.characterCount;
    }

    public void SetVisibleCharacters(int count)
    {
        if (_line != null) _line.maxVisibleCharacters = Mathf.Max(0, count);
    }

    public void SetOptions(IReadOnlyList<DialogOptionLine> options)
    {
        _options.Clear();
        for (int i = 0; i < options.Count; i++) _options.Add(options[i]);
        _selected = -1;

        EnsureOptionViews(_options.Count);
        for (int i = 0; i < _optionViews.Count; i++)
        {
            bool used = i < _options.Count;
            _optionViews[i].gameObject.SetActive(used);
            if (used) RefreshOption(i);
        }
    }

    public void SetSelectedOption(int index)
    {
        int previous = _selected;
        _selected = index;
        if (previous >= 0 && previous < _options.Count) RefreshOption(previous);
        if (index >= 0 && index < _options.Count) RefreshOption(index);
    }

    public void SetContinueHintVisible(bool visible)
    {
        if (_continueHint != null) _continueHint.gameObject.SetActive(visible);
    }

    // ── Internals ─────────────────────────────────────────────────────────────

    private void RefreshOption(int index) =>
        _optionViews[index].SetState(_options[index].Text, _options[index].Visited, index == _selected, Theme);

    private void EnsureOptionViews(int count)
    {
        if (_optionTemplate == null || _optionsRoot == null) return;
        InventoryTheme theme = Theme;
        while (_optionViews.Count < count)
        {
            DialogOptionView view = Instantiate(_optionTemplate, _optionsRoot);
            view.name = $"Option_{_optionViews.Count + 1}";
            view.Index = _optionViews.Count;
            view.SetFont(null, _shadowMaterial, theme.dialogOptionFontSize);
            view.Hovered += index => OnOptionHovered?.Invoke(index);
            view.Clicked += index => OnOptionClicked?.Invoke(index);
            _optionViews.Add(view);
        }
    }

    private void ApplyProgress(float progress)
    {
        float eased = progress * progress * (3f - 2f * progress);
        float barHeight = Theme.dialogLetterboxHeight * eased;
        if (_letterboxTop != null) _letterboxTop.sizeDelta = new Vector2(_letterboxTop.sizeDelta.x, barHeight);
        if (_letterboxBottom != null) _letterboxBottom.sizeDelta = new Vector2(_letterboxBottom.sizeDelta.x, barHeight);
        if (_content != null) _content.alpha = eased;
    }

    private void ApplyTheme()
    {
        InventoryTheme theme = Theme;
        SetBarColor(_letterboxTop, theme.dialogLetterboxColor);
        SetBarColor(_letterboxBottom, theme.dialogLetterboxColor);

        if (_gradient != null)
        {
            _gradient.sprite = BuildGradientSprite();
            _gradient.color = theme.dialogGradientColor;
            _gradient.rectTransform.sizeDelta = new Vector2(_gradient.rectTransform.sizeDelta.x, theme.dialogGradientHeight);
        }

        _shadowMaterial = BuildShadowMaterial(_line != null ? _line : _speaker, theme.dialogShadowColor);
        StyleText(_speaker, theme.dialogSpeakerColor, theme.dialogSpeakerFontSize);
        StyleText(_line, theme.dialogTextColor, theme.dialogLineFontSize);
        StyleText(_continueHint, theme.dialogOptionColor, theme.dialogOptionFontSize * 0.75f);

        var layout = _optionsRoot != null ? _optionsRoot.GetComponent<VerticalLayoutGroup>() : null;
        if (layout != null) layout.spacing = theme.dialogOptionSpacing;
    }

    private void StyleText(TMP_Text text, Color color, float size)
    {
        if (text == null) return;
        text.color = color;
        text.fontSize = size;
        if (_shadowMaterial != null) text.fontSharedMaterial = _shadowMaterial;
    }

    private static void SetBarColor(RectTransform bar, Color color)
    {
        if (bar == null) return;
        Image image = bar.GetComponent<Image>();
        if (image != null) image.color = color;
    }

    // A soft underlay instead of a box keeps the subtitle readable over bright water.
    private static Material BuildShadowMaterial(TMP_Text source, Color shadow)
    {
        if (source == null || source.fontSharedMaterial == null) return null;
        var material = new Material(source.fontSharedMaterial) { name = "DialogTextShadow (runtime)" };
        material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        material.SetColor(ShaderUtilities.ID_UnderlayColor, shadow);
        material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.4f);
        material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.4f);
        material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.3f);
        material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.5f);
        return material;
    }

    private Sprite BuildGradientSprite()
    {
        const int height = 64;
        _gradientTexture = new Texture2D(1, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            name = "DialogGradient (runtime)",
        };
        for (int y = 0; y < height; y++)
        {
            float t = 1f - y / (height - 1f);
            _gradientTexture.SetPixel(0, y, new Color(1f, 1f, 1f, t * t));
        }
        _gradientTexture.Apply();
        return Sprite.Create(_gradientTexture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0f));
    }
}
