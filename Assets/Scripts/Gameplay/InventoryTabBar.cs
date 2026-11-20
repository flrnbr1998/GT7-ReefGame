using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Declaration order is the Q/E cycle order and the tab order in the bar.
public enum InventoryTab { Overview, Collection, Reef, Map, QuestLog }

public class InventoryTabBar : MonoBehaviour
{
    [Serializable]
    public class Tab
    {
        public InventoryTab tab;
        public Button button;
        public Image background;
        public Image icon;
        public TMP_Text label;
        public GameObject page;
    }

    [SerializeField] private Tab[] _tabs;
    [SerializeField] private InventoryTheme _theme;

    public event Action<InventoryTab> OnTabClicked;
    public InventoryTab Current { get; private set; }

    private static readonly int TabCount = Enum.GetValues(typeof(InventoryTab)).Length;

    private void Awake()
    {
        if (_tabs == null) return;
        foreach (Tab tab in _tabs)
        {
            if (tab.button == null) continue;
            InventoryTab target = tab.tab;
            tab.button.onClick.AddListener(() => OnTabClicked?.Invoke(target));
        }
    }

    public InventoryTab Next() => (InventoryTab)(((int)Current + 1) % TabCount);

    public InventoryTab Previous() => (InventoryTab)(((int)Current + TabCount - 1) % TabCount);

    public void Show(InventoryTab tab)
    {
        Current = tab;
        if (_tabs == null) return;

        InventoryTheme theme = InventoryTheme.OrDefault(_theme);
        foreach (Tab entry in _tabs)
        {
            bool selected = entry.tab == tab;
            if (entry.page != null) entry.page.SetActive(selected);
            if (entry.background != null) entry.background.color = selected ? theme.tabActive : theme.tabIdle;
            if (entry.icon != null) entry.icon.color = selected ? theme.accent : theme.inactive;
            if (entry.label != null) entry.label.color = selected ? theme.text : theme.inactive;
        }
    }
}
