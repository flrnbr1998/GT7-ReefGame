using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive view: close button plus the two slim status bars and the session clock at the foot of the inventory.
public class InventoryFooter : MonoBehaviour
{
    [SerializeField] private Button _closeButton;
    [SerializeField] private Image _wellnessFill;
    [SerializeField] private TMP_Text _wellnessValue;
    [SerializeField] private Image _reefFill;
    [SerializeField] private TMP_Text _reefValue;
    [SerializeField] private TMP_Text _sessionTimeLabel;
    [SerializeField] private InventoryTheme _theme;

    public event Action OnCloseClicked;

    private int _shownSeconds = -1;

    private void Awake()
    {
        InventoryTheme theme = InventoryTheme.OrDefault(_theme);
        if (_wellnessFill != null) _wellnessFill.color = theme.progress;
        if (_reefFill != null) _reefFill.color = theme.accent;
        if (_closeButton != null) _closeButton.onClick.AddListener(HandleCloseClicked);
    }

    private void OnDestroy()
    {
        if (_closeButton != null) _closeButton.onClick.RemoveListener(HandleCloseClicked);
    }

    public void SetWellness(float score)
    {
        if (_wellnessFill != null) _wellnessFill.fillAmount = Mathf.Clamp01(score * 0.5f);
        if (_wellnessValue != null) _wellnessValue.text = score.ToString("0.00");
    }

    // overallProgress spans all reef states: 0 = fully degraded, 1 = wellness maximum.
    public void SetReefProgress(ReefState state, float overallProgress)
    {
        if (_reefFill != null) _reefFill.fillAmount = Mathf.Clamp01(overallProgress);
        if (_reefValue != null) _reefValue.text = ReefStateLabels.Name(state);
    }

    public void SetSessionTime(float seconds)
    {
        int whole = Mathf.FloorToInt(seconds);
        if (whole == _shownSeconds || _sessionTimeLabel == null) return;
        _shownSeconds = whole;
        _sessionTimeLabel.text = $"Sitzung {whole / 60:00}:{whole % 60:00}";
    }

    private void HandleCloseClicked() => OnCloseClicked?.Invoke();
}
