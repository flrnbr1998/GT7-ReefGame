using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// One pooled slot of the collection grid; built and owned by CollectionPanel.
public class CollectionSlotView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const int MaxBadgeCount = 999;

    private Image _frame;
    private Image _icon;
    private GameObject _badge;
    private TMP_Text _badgeLabel;
    private InventoryTheme _theme;
    private Sprite _fallbackIcon;
    private bool _hovered;

    public event Action<CollectionSlotView> OnHoverStarted;
    public event Action<CollectionSlotView> OnHoverEnded;

    public CollectionSlot Data { get; private set; }
    public RectTransform Rect => (RectTransform)transform;

    public void Initialize(Image frame, Image icon, GameObject badge, TMP_Text badgeLabel, InventoryTheme theme, Sprite fallbackIcon)
    {
        _frame = frame;
        _icon = icon;
        _badge = badge;
        _badgeLabel = badgeLabel;
        _theme = theme;
        _fallbackIcon = fallbackIcon;
    }

    public void Show(CollectionSlot data)
    {
        Data = data;
        bool discovered = data.Discovered;

        _icon.sprite = data.Icon != null ? data.Icon : _fallbackIcon;
        _icon.color = discovered ? Color.white : _theme.silhouetteTint;
        _icon.enabled = _icon.sprite != null;

        _badge.SetActive(discovered);
        if (discovered) _badgeLabel.text = data.Count > MaxBadgeCount ? $"{MaxBadgeCount}+" : data.Count.ToString();

        ApplyFrame();
        // A rebuild under a resting mouse pointer refreshes the tooltip with the new data.
        if (_hovered) OnHoverStarted?.Invoke(this);
    }

    public void OnPointerEnter(PointerEventData eventData) => SetHovered(true);

    public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

    private void OnDisable() => SetHovered(false);

    private void SetHovered(bool hovered)
    {
        if (hovered == _hovered) return;
        _hovered = hovered;
        ApplyFrame();
        if (hovered) OnHoverStarted?.Invoke(this);
        else OnHoverEnded?.Invoke(this);
    }

    private void ApplyFrame()
    {
        if (_frame != null) _frame.color = _hovered ? _theme.slotFrameHover : _theme.slotFrameColor;
    }
}
