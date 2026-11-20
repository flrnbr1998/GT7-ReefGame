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

    public event Action<int> OnOfferHovered;
    public event Action<int> OnTradeClicked;
    public event Action OnCloseClicked;

    private readonly List<ReefTradeOfferView> _rows = new List<ReefTradeOfferView>();
    private float _targetAlpha;
    private int _selected = -1;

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
    }

    public void SetSelectedOffer(int index)
    {
        _selected = index;
        for (int i = 0; i < _rows.Count; i++) _rows[i].SetSelected(i == index);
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

    private void HandleHovered(int index) => OnOfferHovered?.Invoke(index);
    private void HandleTradeClicked(int index) => OnTradeClicked?.Invoke(index);
    private void HandleCloseClicked() => OnCloseClicked?.Invoke();
}
