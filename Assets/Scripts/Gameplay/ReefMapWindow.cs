using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive view of the pop-out sea chart: a large brass-framed window over the inventory with its own map
// (ReefMapPanel) on the left and a side bar with the Notizen / Filter tabs on the right. Built by
// Riff → Setup Inventory Panel; the rules live in ReefMapWindowState, the wiring in ReefMapWindowPresenter.
public class ReefMapWindow : MonoBehaviour
{
    [Serializable]
    public class SidebarTab
    {
        public MapSidebarTab tab;
        public Button button;
        public Image background;
        public TMP_Text label;
        public GameObject page;
    }

    [SerializeField] private InventoryTheme _theme;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private ReefMapPanel _map;
    [SerializeField] private Button _closeButton;
    [SerializeField] private SidebarTab[] _tabs;
    [SerializeField, Min(0.01f)] private float _fadeSeconds = 0.15f;

    public event Action OnCloseRequested;
    public event Action<MapSidebarTab> OnSidebarTabClicked;

    private float _targetAlpha;

    public ReefMapPanel Map => _map;
    public bool IsOpen { get; private set; }

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private void Awake()
    {
        if (_closeButton != null) _closeButton.onClick.AddListener(HandleCloseClicked);
        if (_tabs != null)
            foreach (SidebarTab entry in _tabs)
            {
                if (entry.button == null) continue;
                MapSidebarTab tab = entry.tab;
                entry.button.onClick.AddListener(() => OnSidebarTabClicked?.Invoke(tab));
            }
        ApplyAlpha(0f);
    }

    private void OnDestroy()
    {
        if (_closeButton != null) _closeButton.onClick.RemoveListener(HandleCloseClicked);
        if (_tabs == null) return;
        foreach (SidebarTab entry in _tabs)
            if (entry.button != null) entry.button.onClick.RemoveAllListeners();
    }

    // Unscaled, like the inventory fade.
    private void Update()
    {
        if (_group == null || Mathf.Approximately(_group.alpha, _targetAlpha)) return;
        _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, Time.unscaledDeltaTime / _fadeSeconds);
    }

    public void SetOpen(bool open)
    {
        IsOpen = open;
        _targetAlpha = open ? 1f : 0f;
        if (_group == null) return;
        _group.interactable = open;
        _group.blocksRaycasts = open;
    }

    public void ShowSidebarTab(MapSidebarTab tab)
    {
        if (_tabs == null) return;
        InventoryTheme theme = Theme;
        foreach (SidebarTab entry in _tabs)
        {
            bool selected = entry.tab == tab;
            if (entry.page != null && entry.page.activeSelf != selected) entry.page.SetActive(selected);
            if (entry.background != null) entry.background.color = selected ? theme.tabActive : theme.tabIdle;
            if (entry.label != null) entry.label.color = selected ? theme.text : theme.inactive;
        }
    }

    private void ApplyAlpha(float alpha)
    {
        _targetAlpha = alpha;
        if (_group == null) return;
        _group.alpha = alpha;
        _group.interactable = alpha > 0f;
        _group.blocksRaycasts = alpha > 0f;
    }

    private void HandleCloseClicked() => OnCloseRequested?.Invoke();
}
