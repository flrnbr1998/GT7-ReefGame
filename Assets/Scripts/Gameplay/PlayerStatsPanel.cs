using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerStatsPanel : MonoBehaviour
{
    [SerializeField] private TMP_Text _coralsPlantedLabel;
    [SerializeField] private TMP_Text _coralsUnlockedLabel;
    [SerializeField] private TMP_Text _questsCompletedLabel;
    [SerializeField] private TMP_Text _activeQuestLabel;
    [SerializeField] private Image _activeQuestProgressFill;
    [SerializeField] private RectTransform _trashListParent;
    [SerializeField] private RectTransform _seedlingListParent;
    [SerializeField] private TMP_FontAsset _font;
    [SerializeField] private InventoryTheme _theme;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private class CountRow
    {
        public Image icon;
        public TMP_Text name;
        public TMP_Text value;
    }

    private readonly Dictionary<string, CountRow> _trashRows = new Dictionary<string, CountRow>();
    private readonly Dictionary<CoralType, CountRow> _seedlingRows = new Dictionary<CoralType, CountRow>();

    public void BuildTrashList(TrashCatalog catalog)
    {
        if (_trashListParent == null || catalog == null || catalog.entries == null) return;

        foreach (TrashCatalog.Entry entry in catalog.entries)
        {
            if (string.IsNullOrEmpty(entry.trashId) || _trashRows.ContainsKey(entry.trashId)) continue;
            string displayName = string.IsNullOrEmpty(entry.displayName) ? entry.trashId : entry.displayName;
            _trashRows.Add(entry.trashId, BuildRow(_trashListParent, $"Trash_{entry.trashId}", entry.icon, displayName));
        }
    }

    // One row per coral type of the catalog, in catalog order.
    public void BuildSeedlingList(CoralCatalog catalog)
    {
        if (_seedlingListParent == null || catalog == null || catalog.entries == null) return;

        foreach (CoralCatalog.Entry entry in catalog.entries)
        {
            if (_seedlingRows.ContainsKey(entry.coralType)) continue;
            string displayName = string.IsNullOrEmpty(entry.displayName) ? entry.coralType.ToString() : entry.displayName;
            _seedlingRows.Add(entry.coralType, BuildRow(_seedlingListParent, $"Seedling_{entry.coralType}", entry.icon, displayName));
        }
    }

    public void SetSeedlingCount(CoralType coralType, int count)
    {
        if (_seedlingRows.TryGetValue(coralType, out CountRow row)) ShowCount(row, count);
    }

    public void SetTrashCount(string trashId, int count)
    {
        if (_trashRows.TryGetValue(trashId, out CountRow row)) ShowCount(row, count);
    }

    private void ShowCount(CountRow row, int count)
    {
        bool any = count > 0;
        row.value.text = count.ToString();
        row.value.color = any ? Theme.accent : Theme.inactive;
        row.name.color = any ? Theme.text : Theme.inactive;
        if (row.icon != null) row.icon.color = new Color(1f, 1f, 1f, any ? 1f : 0.3f);
    }

    public void SetCoralsPlanted(int count)
    {
        if (_coralsPlantedLabel != null) _coralsPlantedLabel.text = count.ToString();
    }

    public void SetCoralsUnlocked(int unlocked, int total)
    {
        if (_coralsUnlockedLabel != null) _coralsUnlockedLabel.text = $"{unlocked}/{total}";
    }

    public void SetQuestsCompleted(int count)
    {
        if (_questsCompletedLabel != null) _questsCompletedLabel.text = count.ToString();
    }

    public void SetActiveQuest(QuestDefinition quest, int progress)
    {
        if (_activeQuestLabel != null)
        {
            string accent = ColorUtility.ToHtmlStringRGB(Theme.accent);
            _activeQuestLabel.text = quest != null
                ? $"{quest.displayText}  <color=#{accent}>{progress}/{quest.targetAmount}</color>"
                : "Keine aktive Quest – sprich mit den Tieren (E)";
            _activeQuestLabel.color = quest != null ? Theme.text : Theme.inactive;
        }

        if (_activeQuestProgressFill != null)
        {
            _activeQuestProgressFill.fillAmount = quest != null && quest.targetAmount > 0
                ? Mathf.Clamp01((float)progress / quest.targetAmount)
                : 0f;
            _activeQuestProgressFill.color = Theme.progress;
        }
    }

    // icon · name · value (right-aligned), the same row shape the setup builds for the fixed stats.
    private CountRow BuildRow(RectTransform parent, string objectName, Sprite iconSprite, string displayName)
    {
        InventoryTheme theme = Theme;
        var rowObject = new GameObject(objectName, typeof(RectTransform));
        rowObject.transform.SetParent(parent, false);
        rowObject.AddComponent<LayoutElement>().minHeight = theme.rowHeight;
        var layout = rowObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        var iconObject = new GameObject("Icon", typeof(RectTransform));
        iconObject.transform.SetParent(rowObject.transform, false);
        var icon = iconObject.AddComponent<Image>();
        icon.sprite = iconSprite;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        var iconLayout = iconObject.AddComponent<LayoutElement>();
        iconLayout.preferredWidth = iconLayout.minWidth = theme.rowIconSize;
        iconLayout.preferredHeight = iconLayout.minHeight = theme.rowIconSize;

        TMP_Text name = CreateLabel(rowObject.transform, "Name", displayName, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        TMP_Text value = CreateLabel(rowObject.transform, "Value", "0", FontStyles.Bold, TextAlignmentOptions.MidlineRight);

        return new CountRow { icon = icon, name = name, value = value };
    }

    private TMP_Text CreateLabel(Transform parent, string objectName, string text, FontStyles style, TextAlignmentOptions alignment)
    {
        var labelObject = new GameObject(objectName, typeof(RectTransform));
        labelObject.transform.SetParent(parent, false);
        var label = labelObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) label.font = _font;
        label.text = text;
        label.fontSize = Theme.bodyFontSize;
        label.fontStyle = style;
        label.alignment = alignment;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        return label;
    }
}
