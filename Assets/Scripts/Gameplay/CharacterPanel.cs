using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Header of the inventory: player name, rank (from ReefState) and the progress towards the next rank.
public class CharacterPanel : MonoBehaviour
{
    [SerializeField] private Image _portrait;
    [SerializeField] private Sprite _portraitSprite;
    [SerializeField] private TMP_Text _nameLabel;
    [SerializeField] private TMP_Text _titleLabel;
    [SerializeField] private TMP_Text _rankCaptionLabel;
    [SerializeField] private TMP_Text _rankValueLabel;
    [SerializeField] private Image _rankProgressFill;
    [SerializeField] private string _characterName = "Riff-Taucher:in";
    [SerializeField] private InventoryTheme _theme;

    private void Awake()
    {
        if (_portrait != null && _portraitSprite != null)
        {
            _portrait.sprite = _portraitSprite;
            _portrait.preserveAspect = true;
        }
        if (_nameLabel != null) _nameLabel.text = _characterName;
        if (_titleLabel != null) _titleLabel.color = InventoryTheme.OrDefault(_theme).accent;
        if (_rankProgressFill != null) _rankProgressFill.color = InventoryTheme.OrDefault(_theme).progress;
    }

    // portrait null = keep the serialized one.
    public void SetCharacter(string playerName, Sprite portrait)
    {
        if (_nameLabel != null && !string.IsNullOrEmpty(playerName)) _nameLabel.text = playerName;
        if (_portrait == null || portrait == null) return;
        _portrait.sprite = portrait;
        _portrait.preserveAspect = true;
    }

    public void SetReefState(ReefState state)
    {
        if (_titleLabel != null) _titleLabel.text = RankTitle(state);
    }

    // next == null means the highest rank is reached.
    public void SetRankProgress(ReefState current, ReefState? next, float progress, string valueText)
    {
        if (_rankProgressFill != null) _rankProgressFill.fillAmount = Mathf.Clamp01(progress);
        if (_rankValueLabel != null) _rankValueLabel.text = valueText;
        if (_rankCaptionLabel != null)
            _rankCaptionLabel.text = next.HasValue
                ? $"Riff-Rang: {RankTitle(current)}  ›  {RankTitle(next.Value)}"
                : $"Riff-Rang: {RankTitle(current)}  ·  höchster Rang";
    }

    private static string RankTitle(ReefState state) => state switch
    {
        ReefState.Restored   => "Hüter:in des Riffs",
        ReefState.Recovering => "Riff-Pfleger:in",
        _                    => "Neuling",
    };
}
