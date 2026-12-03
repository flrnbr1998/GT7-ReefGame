using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// One row of the trade menu: inputs "held/needed" » reward × amount · button "Craften" with the reason it is off.
// Built at runtime by ReefTradePanel, which pools the rows.
public class ReefTradeOfferView : MonoBehaviour, IPointerEnterHandler
{
    private sealed class InputSlot
    {
        public GameObject root;
        public Image icon;
        public TMP_Text amount;
    }

    private readonly List<InputSlot> _inputs = new List<InputSlot>();
    private InventoryTheme _theme;
    private TMP_FontAsset _font;
    private Image _background;
    private Image _selectionFrame;
    private RectTransform _inputParent;
    private Image _rewardIcon;
    private TMP_Text _rewardAmount;
    private TMP_Text _rewardOwned;
    private RectTransform _decomposeRow;
    private TMP_Text _decomposeDetail;
    private readonly List<Image> _decomposeIcons = new List<Image>();
    private Button _button;
    private Image _buttonImage;
    private TMP_Text _buttonLabel;
    private TMP_Text _reason;
    private int _index;

    public event Action<int> OnHovered;
    public event Action<int> OnTradeClicked;

    public static ReefTradeOfferView Create(RectTransform parent, InventoryTheme theme, TMP_FontAsset font)
    {
        var rowObject = new GameObject("Offer", typeof(RectTransform));
        rowObject.transform.SetParent(parent, false);
        var view = rowObject.AddComponent<ReefTradeOfferView>();
        view.Build(theme, font);
        return view;
    }

    public void Apply(int index, TradeOfferLine line)
    {
        _index = index;
        if (!gameObject.activeSelf) gameObject.SetActive(true);

        int inputCount = line.Inputs != null ? line.Inputs.Count : 0;
        for (int i = 0; i < inputCount; i++)
        {
            InputSlot slot = i < _inputs.Count ? _inputs[i] : CreateInputSlot();
            TradeInputLine input = line.Inputs[i];
            slot.root.SetActive(true);
            slot.icon.sprite = input.Icon;
            slot.icon.enabled = input.Icon != null;
            slot.amount.text = input.Icon != null
                ? $"{input.Held}/{input.Needed}"
                : $"{input.DisplayName} {input.Held}/{input.Needed}";
            slot.amount.color = input.Enough ? _theme.text : _theme.tradeShortageColor;
        }
        for (int i = inputCount; i < _inputs.Count; i++) _inputs[i].root.SetActive(false);

        _rewardIcon.sprite = line.RewardIcon;
        _rewardIcon.enabled = line.RewardIcon != null;
        _rewardAmount.text = line.RewardIcon != null ? $"×{line.RewardAmount}" : $"{line.RewardName} ×{line.RewardAmount}";
        _rewardOwned.text = $"{line.RewardName} · Bestand {line.RewardOwned}";
        ApplyDecomposes(line);

        _button.interactable = line.CanTrade;
        _buttonImage.color = line.CanTrade ? _theme.tradeButtonColor : _theme.tradeButtonDisabled;
        _buttonLabel.color = line.CanTrade ? _theme.tradeButtonText : _theme.inactive;

        string reason = line.CanTrade ? line.StockText : line.BlockedReason;
        if (!line.CanTrade && !string.IsNullOrEmpty(line.StockText) && line.BlockedReason != line.StockText)
            reason = $"{line.BlockedReason} · {line.StockText}";
        _reason.text = reason;
        _reason.color = line.CanTrade ? _theme.textMuted : _theme.tradeShortageColor;
    }

    // "zersetzt:" + trash icons + "Strohhalm · 14 m" under the reward of coral seedlings.
    private void ApplyDecomposes(TradeOfferLine line)
    {
        bool show = !line.Decomposes.IsEmpty;
        _decomposeRow.gameObject.SetActive(show);
        if (!show) return;
        int count = line.DecomposeIcons != null ? line.DecomposeIcons.Count : 0;
        while (_decomposeIcons.Count < count)
        {
            Image icon = Icon(_decomposeRow, _theme.tradeIconSize * 0.5f);
            icon.transform.SetSiblingIndex(_decomposeRow.childCount - 2);
            _decomposeIcons.Add(icon);
        }
        for (int i = 0; i < _decomposeIcons.Count; i++)
        {
            bool used = i < count && line.DecomposeIcons[i] != null;
            _decomposeIcons[i].gameObject.SetActive(used);
            if (used) _decomposeIcons[i].sprite = line.DecomposeIcons[i];
        }
        _decomposeDetail.text = CoralPlanningText.Detail(line.Decomposes);
    }

    public void SetSelected(bool selected)
    {
        _selectionFrame.enabled = selected;
        _background.color = selected ? _theme.tradeRowSelected : _theme.card;
    }

    public void OnPointerEnter(PointerEventData eventData) => OnHovered?.Invoke(_index);

    private void OnDestroy()
    {
        if (_button != null) _button.onClick.RemoveAllListeners();
    }

    // ── Build ─────────────────────────────────────────────────────────────────

    private void Build(InventoryTheme theme, TMP_FontAsset font)
    {
        _theme = theme;
        _font = font;
        var rect = (RectTransform)transform;

        _background = gameObject.AddComponent<Image>();
        _background.sprite = theme.card9;
        _background.type = theme.card9 != null ? Image.Type.Sliced : Image.Type.Simple;
        _background.color = theme.card;
        _background.raycastTarget = true;
        gameObject.AddComponent<LayoutElement>().minHeight = theme.tradeRowHeight;

        var frameObject = new GameObject("SelectionFrame", typeof(RectTransform));
        frameObject.transform.SetParent(rect, false);
        _selectionFrame = frameObject.AddComponent<Image>();
        _selectionFrame.sprite = theme.slotFrame != null ? theme.slotFrame : theme.frame;
        _selectionFrame.type = Image.Type.Sliced;
        _selectionFrame.color = theme.slotFrameHover;
        _selectionFrame.raycastTarget = false;
        _selectionFrame.enabled = false;
        frameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var frameRect = (RectTransform)frameObject.transform;
        frameRect.anchorMin = Vector2.zero;
        frameRect.anchorMax = Vector2.one;
        frameRect.offsetMin = frameRect.offsetMax = Vector2.zero;

        var layout = gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(18, 18, 10, 10);
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        _inputParent = Horizontal("Inputs", rect, 12f);
        Label("Arrow", rect, "»", TextTier.Body, theme.tradeArrowFontSize, FontStyles.Bold, theme.brass, TextAlignmentOptions.Center);

        RectTransform reward = Vertical("Reward", rect, 0f, TextAnchor.MiddleLeft);
        RectTransform rewardRow = Horizontal("RewardRow", reward, 6f);
        _rewardIcon = Icon(rewardRow, theme.tradeIconSize);
        _rewardAmount = Label("Amount", rewardRow, "×1", TextTier.Body, theme.bodyFontSize, FontStyles.Bold, theme.accent, TextAlignmentOptions.MidlineLeft);
        _rewardOwned = Label("Owned", reward, "", TextTier.Caption, theme.headerFontSize * 0.85f, FontStyles.Italic, theme.textMuted, TextAlignmentOptions.MidlineLeft);
        _decomposeRow = Horizontal("Decomposes", reward, 4f);
        Label("Prefix", _decomposeRow, CoralPlanningText.Prefix, TextTier.Caption, theme.headerFontSize * 0.75f, FontStyles.Italic, theme.textMuted, TextAlignmentOptions.MidlineLeft);
        _decomposeDetail = Label("Detail", _decomposeRow, "", TextTier.Caption, theme.headerFontSize * 0.75f, FontStyles.Italic, theme.textMuted, TextAlignmentOptions.MidlineLeft);
        _decomposeRow.gameObject.SetActive(false);

        var spacer = new GameObject("Spacer", typeof(RectTransform));
        spacer.transform.SetParent(rect, false);
        spacer.AddComponent<LayoutElement>().flexibleWidth = 1f;

        RectTransform action = Vertical("Action", rect, 4f, TextAnchor.MiddleRight);
        var buttonObject = new GameObject("TradeButton", typeof(RectTransform));
        buttonObject.transform.SetParent(action, false);
        _buttonImage = buttonObject.AddComponent<Image>();
        _buttonImage.sprite = theme.card9;
        _buttonImage.type = theme.card9 != null ? Image.Type.Sliced : Image.Type.Simple;
        _button = buttonObject.AddComponent<Button>();
        _button.targetGraphic = _buttonImage;
        _button.transition = Selectable.Transition.None;
        _button.onClick.AddListener(() => OnTradeClicked?.Invoke(_index));
        var buttonLayout = buttonObject.AddComponent<LayoutElement>();
        buttonLayout.preferredWidth = buttonLayout.minWidth = 150f;
        buttonLayout.preferredHeight = buttonLayout.minHeight = 38f;
        _buttonLabel = Label("Caption", (RectTransform)buttonObject.transform, "Craften", TextTier.Heading, theme.bodyFontSize * 0.9f,
            FontStyles.Bold, theme.tradeButtonText, TextAlignmentOptions.Center);
        var captionRect = _buttonLabel.rectTransform;
        captionRect.anchorMin = Vector2.zero;
        captionRect.anchorMax = Vector2.one;
        captionRect.offsetMin = captionRect.offsetMax = Vector2.zero;

        _reason = Label("Reason", action, "", TextTier.Caption, theme.headerFontSize * 0.85f, FontStyles.Italic, theme.tradeShortageColor, TextAlignmentOptions.MidlineRight);
    }

    private InputSlot CreateInputSlot()
    {
        RectTransform root = Horizontal("Input", _inputParent, 4f);
        var slot = new InputSlot
        {
            root = root.gameObject,
            icon = Icon(root, _theme.tradeIconSize),
            amount = Label("Amount", root, "0/0", TextTier.Body, _theme.bodyFontSize, FontStyles.Bold, _theme.text, TextAlignmentOptions.MidlineLeft),
        };
        _inputs.Add(slot);
        return slot;
    }

    private Image Icon(RectTransform parent, float size)
    {
        var iconObject = new GameObject("Icon", typeof(RectTransform));
        iconObject.transform.SetParent(parent, false);
        var icon = iconObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        var layout = iconObject.AddComponent<LayoutElement>();
        layout.preferredWidth = layout.minWidth = size;
        layout.preferredHeight = layout.minHeight = size;
        return icon;
    }

    private TMP_Text Label(string objectName, RectTransform parent, string text, TextTier tier, float size, FontStyles style,
                           Color color, TextAlignmentOptions alignment)
    {
        var labelObject = new GameObject(objectName, typeof(RectTransform));
        labelObject.transform.SetParent(parent, false);
        var label = labelObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) label.font = _font;
        label.text = text;
        ThemeText.Apply(label, tier, size, color, style, 0f, _theme);
        label.alignment = alignment;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Horizontal(string objectName, RectTransform parent, float spacing)
    {
        var child = new GameObject(objectName, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        var layout = child.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return (RectTransform)child.transform;
    }

    private static RectTransform Vertical(string objectName, RectTransform parent, float spacing, TextAnchor alignment)
    {
        var child = new GameObject(objectName, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        var layout = child.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = alignment;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return (RectTransform)child.transform;
    }
}
