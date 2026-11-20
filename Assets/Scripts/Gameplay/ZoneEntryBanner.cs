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

    private Material _shadowMaterial;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private void Awake()
    {
        ApplyTheme();
        SetAlpha(0f);
    }

    private void OnDestroy()
    {
        if (_shadowMaterial != null) Destroy(_shadowMaterial);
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

        _shadowMaterial = TextShadow.CreateMaterial(_title, theme.dialogShadowColor, "ZoneBannerShadow");
        Style(_title, theme.zoneBannerTitleColor, theme.zoneBannerTitleFontSize, FontStyles.Bold | FontStyles.UpperCase);
        Style(_subtitle, theme.zoneBannerSubtitleColor, theme.zoneBannerSubtitleFontSize, FontStyles.Italic);
        if (_title != null) _title.characterSpacing = theme.zoneBannerLetterSpacing;

        if (_ornaments == null) return;
        foreach (Image ornament in _ornaments)
        {
            if (ornament == null) continue;
            if (theme.diamondOrnament != null) ornament.sprite = theme.diamondOrnament;
            ornament.color = theme.zoneBannerOrnamentColor;
        }
    }

    private void Style(TMP_Text text, Color color, float size, FontStyles style)
    {
        if (text == null) return;
        text.color = color;
        text.fontSize = size;
        text.fontStyle = style;
        if (_shadowMaterial != null) text.fontSharedMaterial = _shadowMaterial;
    }
}
