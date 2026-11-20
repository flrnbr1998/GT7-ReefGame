using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class QuestLogPanel : MonoBehaviour
{
    [SerializeField] private GameObject _activeSection;
    [SerializeField] private GameObject _availableSection;
    [SerializeField] private GameObject _completedSection;
    [SerializeField] private RectTransform _activeList;
    [SerializeField] private RectTransform _availableList;
    [SerializeField] private RectTransform _completedList;
    [SerializeField] private GameObject _emptyLabel;

    [SerializeField] private TMP_FontAsset _font;
    [SerializeField] private InventoryTheme _theme;
    [SerializeField] private float _objectiveIconSize = 36f;
    [SerializeField] private float _rewardIconSize = 30f;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private class Row
    {
        public GameObject root;
        public QuestStatus status;
        public TMP_Text objectiveLabel;
        public Image progressFill;
    }

    private readonly Dictionary<QuestDefinition, Row> _rows = new Dictionary<QuestDefinition, Row>();

    public void SetItems(IReadOnlyList<QuestLogItem> items)
    {
        foreach (Row row in _rows.Values) Destroy(row.root);
        _rows.Clear();

        int active = 0, available = 0, completed = 0;
        foreach (QuestLogItem item in items)
        {
            if (item.quest == null || _rows.ContainsKey(item.quest)) continue;
            _rows.Add(item.quest, BuildRow(item, ListFor(item.status)));

            if (item.status == QuestStatus.Active) active++;
            else if (item.status == QuestStatus.Available) available++;
            else completed++;
        }

        SetActive(_activeSection, active > 0);
        SetActive(_availableSection, available > 0);
        SetActive(_completedSection, completed > 0);
        SetActive(_emptyLabel, items.Count == 0);
    }

    // Returns false when the row is missing or changed section, so the presenter knows to call SetItems.
    public bool UpdateItem(QuestLogItem item)
    {
        if (item.quest == null || !_rows.TryGetValue(item.quest, out Row row) || row.status != item.status)
            return false;

        row.objectiveLabel.text = item.objectiveLabel;
        if (row.progressFill != null) row.progressFill.fillAmount = item.progress;
        return true;
    }

    private RectTransform ListFor(QuestStatus status) => status switch
    {
        QuestStatus.Active    => _activeList,
        QuestStatus.Available => _availableList,
        _                     => _completedList,
    };

    // ── Row construction ──────────────────────────────────────────────────────

    private Row BuildRow(QuestLogItem item, RectTransform parent)
    {
        InventoryTheme theme = Theme;
        bool completed = item.status == QuestStatus.Completed;
        Color textColor = completed ? theme.inactive : theme.text;
        Color accentColor = item.status switch
        {
            QuestStatus.Active    => theme.accent,
            QuestStatus.Available => theme.progress,
            _                     => theme.inactive,
        };

        RectTransform root = CreateRect($"Quest_{item.quest.questId}", parent);
        AddImage(root.gameObject, theme.card9, theme.card, sliced: true);
        HorizontalLayoutGroup rootLayout = AddHorizontal(root.gameObject, 12f);
        rootLayout.padding = new RectOffset(0, 16, 0, 0);
        rootLayout.childForceExpandHeight = true;
        if (completed) root.gameObject.AddComponent<CanvasGroup>().alpha = 0.6f;

        RectTransform accent = CreateRect("Accent", root);
        AddImage(accent.gameObject, theme.card9, accentColor, sliced: true);
        accent.gameObject.AddComponent<LayoutElement>().preferredWidth = 6f;

        RectTransform body = CreateRect("Body", root);
        VerticalLayoutGroup bodyLayout = AddVertical(body.gameObject, 6f);
        bodyLayout.padding = new RectOffset(0, 0, 12, 12);
        body.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        BuildHeader(body, item, accentColor);

        TMP_Text description = CreateText("Description", body, item.description, theme.bodyFontSize, FontStyles.Normal, textColor);
        description.enableWordWrapping = true;
        if (!string.IsNullOrEmpty(item.zoneName))
            CreateText("Zone", body, $"Zone: {item.zoneName}", 16f, FontStyles.Italic, accentColor);

        var row = new Row { root = root.gameObject, status = item.status };
        BuildObjective(body, item, textColor, row);
        BuildReward(body, item, textColor);
        return row;
    }

    private void BuildHeader(RectTransform body, QuestLogItem item, Color accentColor)
    {
        RectTransform header = CreateRect("Header", body);
        AddHorizontal(header.gameObject, 8f);

        if (item.status == QuestStatus.Completed && Theme.iconCheck != null)
        {
            Image check = AddImage(CreateRect("Check", header).gameObject, Theme.iconCheck, Theme.progress, sliced: false);
            SetSize(check.gameObject, 20f, 20f);
        }
        else if (item.isProcedural && Theme.iconMap != null)
        {
            // Compass = generated from the reef state, not part of an animal's story chain.
            Image compass = AddImage(CreateRect("Procedural", header).gameObject, Theme.iconMap, accentColor, sliced: false);
            compass.preserveAspect = true;
            SetSize(compass.gameObject, 20f, 20f);
        }

        TMP_Text giver = CreateText("Giver", header, item.giverName, 18f, FontStyles.Bold, accentColor);
        giver.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        string statusText = item.status switch
        {
            QuestStatus.Active    => "Aktiv",
            // Until courier animals present the offers, they are accepted with J (ProceduralQuestOfferFallback).
            QuestStatus.Available when item.isProcedural => "Angebot · [J] annehmen",
            QuestStatus.Available => $"[E] bei {item.giverName} annehmen",
            _                     => "Abgeschlossen",
        };
        TMP_Text status = CreateText("Status", header, statusText, 16f, FontStyles.Italic, Theme.inactive);
        status.alignment = TextAlignmentOptions.MidlineRight;
    }

    private void BuildObjective(RectTransform body, QuestLogItem item, Color textColor, Row row)
    {
        RectTransform objective = CreateRect("Objective", body);
        HorizontalLayoutGroup layout = AddHorizontal(objective.gameObject, 10f);
        layout.childAlignment = TextAnchor.MiddleLeft;

        if (item.objectiveIcon != null)
        {
            Image icon = AddImage(CreateRect("Icon", objective).gameObject, item.objectiveIcon, item.objectiveTint, sliced: false);
            icon.preserveAspect = true;
            SetSize(icon.gameObject, _objectiveIconSize, _objectiveIconSize);
        }

        RectTransform column = CreateRect("Progress", objective);
        AddVertical(column.gameObject, 4f);
        column.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        row.objectiveLabel = CreateText("Label", column, item.objectiveLabel, 18f, FontStyles.Normal, textColor);

        if (item.status == QuestStatus.Available) return;

        RectTransform track = CreateRect("Track", column);
        AddImage(track.gameObject, Theme.card9, Theme.track, sliced: true);
        track.gameObject.AddComponent<LayoutElement>().preferredHeight = 8f;

        RectTransform fillRect = CreateRect("Fill", track);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
        Sprite fillSprite = Theme.fill != null ? Theme.fill : Theme.card9;
        Image fill = AddImage(fillRect.gameObject, fillSprite, item.status == QuestStatus.Completed ? Theme.inactive : Theme.progress, sliced: false);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillAmount = item.progress;
        row.progressFill = fill;
    }

    private void BuildReward(RectTransform body, QuestLogItem item, Color textColor)
    {
        if (item.rewardIcon == null && string.IsNullOrEmpty(item.rewardText)) return;

        RectTransform reward = CreateRect("Reward", body);
        HorizontalLayoutGroup layout = AddHorizontal(reward.gameObject, 8f);
        layout.childAlignment = TextAnchor.MiddleLeft;

        CreateText("Caption", reward, "Belohnung:", 16f, FontStyles.Normal, Theme.inactive);

        if (item.rewardIcon != null)
        {
            Image icon = AddImage(CreateRect("Icon", reward).gameObject, item.rewardIcon, Color.white, sliced: false);
            icon.preserveAspect = true;
            SetSize(icon.gameObject, _rewardIconSize, _rewardIconSize);
        }

        TMP_Text text = CreateText("Text", reward, item.rewardText, 16f, FontStyles.Normal,
            item.status == QuestStatus.Completed ? textColor : Theme.accent);
        text.enableWordWrapping = true;
        text.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
    }

    // ── UI helpers ────────────────────────────────────────────────────────────

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var rectObject = new GameObject(name, typeof(RectTransform));
        rectObject.transform.SetParent(parent, false);
        return (RectTransform)rectObject.transform;
    }

    private static Image AddImage(GameObject target, Sprite sprite, Color color, bool sliced)
    {
        var image = target.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sliced && sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static HorizontalLayoutGroup AddHorizontal(GameObject target, float spacing)
    {
        var layout = target.AddComponent<HorizontalLayoutGroup>();
        ConfigureLayout(layout, spacing);
        return layout;
    }

    private static VerticalLayoutGroup AddVertical(GameObject target, float spacing)
    {
        var layout = target.AddComponent<VerticalLayoutGroup>();
        ConfigureLayout(layout, spacing);
        layout.childForceExpandWidth = true;
        return layout;
    }

    private static void ConfigureLayout(HorizontalOrVerticalLayoutGroup layout, float spacing)
    {
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
    }

    private static void SetSize(GameObject target, float width, float height)
    {
        var element = target.AddComponent<LayoutElement>();
        element.preferredWidth = element.minWidth = width;
        element.preferredHeight = element.minHeight = height;
    }

    private TMP_Text CreateText(string name, Transform parent, string text, float size, FontStyles style, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) label.font = _font;
        label.text = text ?? string.Empty;
        label.fontSize = size;
        label.fontStyle = style;
        label.color = color;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        return label;
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null) target.SetActive(active);
    }
}
