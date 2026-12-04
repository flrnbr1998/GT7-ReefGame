using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive view: ◇ ZONE NAME ◇ top centre with the geology line below, built by Riff → Setup Zone UI.
// Style (colours, sizes, capitals, letter spacing) comes from InventoryTheme; timing from the presenter.
public class ZoneEntryBanner : MonoBehaviour, IZoneEntryBannerView
{
    [SerializeField] private InventoryTheme _theme;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _subtitle;
    [SerializeField] private Image[] _ornaments;


    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private void Awake()
    {
        ApplyTheme();
        SetAlpha(0f);
    }

    public void SetText(string zoneName, string subtitle)
    {
        if (_title != null) _title.text = zoneName;
        if (_subtitle != null) _subtitle.text = subtitle;
    }

    public void SetAlpha(float alpha)
    {
        if (_group != null) _group.alpha = alpha;
    }

    private void ApplyTheme()
    {
        InventoryTheme theme = Theme;
        if (_group != null)
        {
            _group.interactable = false;
            _group.blocksRaycasts = false;
        }

        Style(_title, TextTier.Title, theme.zoneBannerTitleColor, theme.zoneBannerTitleFontSize,
              FontStyles.Bold | FontStyles.UpperCase, theme.zoneBannerLetterSpacing);
        Style(_subtitle, TextTier.Caption, theme.zoneBannerSubtitleColor, theme.zoneBannerSubtitleFontSize,
              FontStyles.Italic, 0f);

        if (_ornaments == null) return;
        foreach (Image ornament in _ornaments)
        {
            if (ornament == null) continue;
            if (theme.diamondOrnament != null) ornament.sprite = theme.diamondOrnament;
            ornament.color = theme.zoneBannerOrnamentColor;
        }
    }

    private void Style(TMP_Text text, TextTier tier, Color color, float size, FontStyles style, float spacing)
    {
        if (text == null) return;
        ThemeText.Apply(text, tier, size, color, style, spacing, Theme);
        ThemeText.Shadow(text, Theme.dialogShadowColor);
    }
}
