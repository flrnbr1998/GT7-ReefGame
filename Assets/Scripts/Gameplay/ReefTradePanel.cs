using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive view of the trade menu at a reef (brass-framed deep-sea window like the inventory). The frame,
// title and key hints are built by Riff → Setup Reef Trade; the offer rows are pooled here at runtime.
public class ReefTradePanel : MonoBehaviour, IReefTradeView
{
    [SerializeField] private InventoryTheme _theme;
    [SerializeField] private TMP_FontAsset _font;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _tagline;
    [SerializeField] private RectTransform _rowParent;
    [SerializeField] private Button _closeButton;
    [SerializeField, Min(0.01f)] private float _fadeSeconds = 0.15f;
    [Header("Fit to screen (optional — without them the window grows with its rows)")]
    [SerializeField] private ScrollRect _scroll;
    [SerializeField] private LayoutElement _listLayout;
    [SerializeField] private RectTransform _window;
    [SerializeField] private RectTransform _area;

    public event Action<int> OnOfferHovered;
    public event Action<int> OnTradeClicked;
    public event Action OnCloseClicked;

    private readonly List<ReefTradeOfferView> _rows = new List<ReefTradeOfferView>();
    private float _targetAlpha;
    private int _selected = -1;
    private int _hoveredIndex = -1;
    private bool _revealPending;
    private Vector2 _fittedAreaSize;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private void Awake()
    {
        if (_closeButton != null) _closeButton.onClick.AddListener(HandleCloseClicked);
        ApplyAlpha(0f);
    }

    private void OnDestroy()
    {
        if (_closeButton != null) _closeButton.onClick.RemoveListener(HandleCloseClicked);
        foreach (ReefTradeOfferView row in _rows)
        {
            if (row == null) continue;
            row.OnHovered -= HandleHovered;
            row.OnTradeClicked -= HandleTradeClicked;
        }
    }

    // Unscaled: the menu also fades while the end screen has paused the game.
    private void Update()
    {
        if (_area != null && _area.rect.size != _fittedAreaSize) Fit();
        if (_group == null || Mathf.Approximately(_group.alpha, _targetAlpha)) return;
        _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, Time.unscaledDeltaTime / _fadeSeconds);
    }

    public void SetVisible(bool visible)
    {
        _targetAlpha = visible ? 1f : 0f;
        if (_group == null) return;
        _group.interactable = visible;
        _group.blocksRaycasts = visible;
    }

    public void SetTitle(string title, string tagline)
    {
        if (_title != null) _title.text = title;
        _hoveredIndex = -1;
        _revealPending = true;
        if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
        if (_tagline == null) return;
        _tagline.text = tagline;
        _tagline.gameObject.SetActive(!string.IsNullOrEmpty(tagline));
    }

    public void SetOffers(IReadOnlyList<TradeOfferLine> offers)
    {
        if (_rowParent == null) return;
        for (int i = 0; i < offers.Count; i++)
        {
            ReefTradeOfferView row = i < _rows.Count ? _rows[i] : CreateRow();
            row.Apply(i, offers[i]);
            row.SetSelected(i == _selected);
        }
        for (int i = offers.Count; i < _rows.Count; i++)
            if (_rows[i].gameObject.activeSelf) _rows[i].gameObject.SetActive(false);
        Fit();
    }

    public void SetSelectedOffer(int index)
    {
        _selected = index;
        for (int i = 0; i < _rows.Count; i++) _rows[i].SetSelected(i == index);

        // Hover must never scroll: the list would slide under the mouse and the next row would be hovered.
        bool fromHover = index == _hoveredIndex && !_revealPending;
        _hoveredIndex = -1;
        if (fromHover) return;
        _revealPending = false;
        RevealRow(index);
    }

    private void RevealRow(int index)
    {
        if (_scroll == null || _rowParent == null || index < 0 || index >= _rows.Count) return;
        RectTransform row = (RectTransform)_rows[index].transform;
        if (!row.gameObject.activeSelf) return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(_rowParent);
        float viewport = _scroll.viewport != null ? _scroll.viewport.rect.height : _scroll.GetComponent<RectTransform>().rect.height;
        float content = _rowParent.rect.height;
        float rowTop = -(row.localPosition.y + row.rect.yMax);
        float offset = TradeWindowFit.ScrollToShow(_rowParent.anchoredPosition.y, rowTop, row.rect.height, viewport, content);
        _rowParent.anchoredPosition = new Vector2(_rowParent.anchoredPosition.x, offset);
    }

    private void Fit()
    {
        if (_area == null || _window == null || _listLayout == null || _rowParent == null) return;
        InventoryTheme theme = Theme;
        _fittedAreaSize = _area.rect.size;

        LayoutRebuilder.ForceRebuildLayoutImmediate(_rowParent);
        float content = LayoutUtility.GetPreferredHeight(_rowParent);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_window);
        float chrome = LayoutUtility.GetPreferredHeight(_window) - _listLayout.preferredHeight;
        float list = TradeWindowFit.ListHeight(content, _area.rect.height, chrome, theme.tradeMaxHeightFraction, theme.tradeRowHeight);
        _listLayout.preferredHeight = _listLayout.minHeight = list;
        _window.sizeDelta = new Vector2(
            TradeWindowFit.WindowWidth(theme.tradeWindowWidth, _area.rect.width, theme.tradeMaxWidthFraction), _window.sizeDelta.y);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_window);
    }

    private ReefTradeOfferView CreateRow()
    {
        ReefTradeOfferView row = ReefTradeOfferView.Create(_rowParent, Theme, _font);
        row.name = $"Offer_{_rows.Count}";
        row.OnHovered += HandleHovered;
        row.OnTradeClicked += HandleTradeClicked;
        _rows.Add(row);
        return row;
    }

    private void ApplyAlpha(float alpha)
    {
        _targetAlpha = alpha;
        if (_group == null) return;
        _group.alpha = alpha;
        _group.interactable = alpha > 0f;
        _group.blocksRaycasts = alpha > 0f;
    }

    private void HandleHovered(int index)
    {
        _hoveredIndex = index;
        OnOfferHovered?.Invoke(index);
    }
    private void HandleTradeClicked(int index) => OnTradeClicked?.Invoke(index);
    private void HandleCloseClicked() => OnCloseClicked?.Invoke();
}
