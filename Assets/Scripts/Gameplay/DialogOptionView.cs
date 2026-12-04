using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// One answer row: diamond + text. Hover selects, click confirms (forwarded to DialogPanel).
public class DialogOptionView : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    [SerializeField] private Image _diamond;
    [SerializeField] private TMP_Text _label;

    public event Action<int> Hovered;
    public event Action<int> Clicked;

    public int Index { get; set; }

    public void SetState(string text, bool visited, bool selected, InventoryTheme theme)
    {
        _label.text = text;
        _label.color = selected ? theme.dialogOptionSelected
                     : visited  ? theme.dialogOptionVisited
                     : theme.dialogOptionColor;
        if (_diamond == null) return;
        _diamond.color = selected ? theme.dialogDiamondSelected : theme.dialogDiamondColor;
        // Filled vs. outline is shown by size and brightness — one sprite, no extra asset.
        _diamond.rectTransform.localScale = Vector3.one * (selected ? 1.15f : 0.75f);
    }

    public void Style(InventoryTheme theme)
    {
        if (_label == null) return;
        theme = InventoryTheme.OrDefault(theme);
        ThemeText.Apply(_label, TextTier.Body, theme.dialogOptionFontSize, _label.color, FontStyles.Normal, 0f, theme);
        ThemeText.Shadow(_label, theme.dialogShadowColor);
    }

    public void OnPointerEnter(PointerEventData eventData) => Hovered?.Invoke(Index);

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) Clicked?.Invoke(Index);
    }
}
