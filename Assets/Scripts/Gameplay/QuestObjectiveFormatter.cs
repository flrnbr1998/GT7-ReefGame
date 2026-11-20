using UnityEngine;

public struct QuestLogItem
{
    public QuestDefinition quest;
    public QuestStatus status;
    public string giverName;
    public string description;

    public Sprite objectiveIcon;
    public Color objectiveTint;
    public string objectiveLabel;
    public float progress;

    public Sprite rewardIcon;
    public string rewardText;
}

// The single place that knows how each QuestType is described and which icon represents it.
public class QuestObjectiveFormatter
{
    private readonly TrashCatalog _trashCatalog;
    private readonly CoralCatalog _coralCatalog;
    private readonly Sprite _wellnessIcon;
    private readonly Color _wellnessTint;

    public QuestObjectiveFormatter(TrashCatalog trashCatalog, CoralCatalog coralCatalog, Sprite wellnessIcon, Color wellnessTint)
    {
        _trashCatalog = trashCatalog;
        _coralCatalog = coralCatalog;
        _wellnessIcon = wellnessIcon;
        _wellnessTint = wellnessTint;
    }

    public QuestLogItem Format(QuestLogEntry entry)
    {
        QuestDefinition quest = entry.Quest;
        var item = new QuestLogItem
        {
            quest = quest,
            status = entry.Status,
            giverName = string.IsNullOrEmpty(entry.GiverId) ? "Unbekannt" : entry.GiverId,
            description = quest.displayText,
            objectiveTint = Color.white,
            progress = entry.Status == QuestStatus.Completed ? 1f : entry.NormalizedProgress,
            rewardText = quest.rewardText,
        };

        int shownProgress = entry.Status == QuestStatus.Completed ? quest.targetAmount : entry.Progress;
        string count = $"{shownProgress}/{quest.targetAmount}";

        switch (quest.questType)
        {
            case QuestType.TrashTypeCollect:
            case QuestType.TrashZoneClear:
                TrashCatalog.Entry trash = FindTrash(quest.trashTag);
                item.objectiveIcon = trash?.icon;
                item.objectiveLabel = $"{TrashName(trash, quest.trashTag)}  {count}";
                break;

            case QuestType.CoralPlant:
                CoralCatalog.Entry coral = _coralCatalog != null
                    ? _coralCatalog.Find(quest.anyCoralType ? CoralType.BubbleCoral : quest.coralType)
                    : null;
                item.objectiveIcon = coral?.icon;
                item.objectiveLabel = $"{(quest.anyCoralType ? "Korallen" : CoralName(coral, quest.coralType))}  {count}";
                break;

            case QuestType.WellnessHold:
                item.objectiveIcon = _wellnessIcon;
                item.objectiveTint = _wellnessTint;
                item.objectiveLabel = $"Wellness ≥ {quest.wellnessThreshold:0.00}  ·  {HoldText(entry)}";
                break;
        }

        if (quest.rewardUnlock != CoralType.BubbleCoral && _coralCatalog != null)
            item.rewardIcon = _coralCatalog.Find(quest.rewardUnlock)?.icon;

        return item;
    }

    private static string HoldText(QuestLogEntry entry)
    {
        int target = entry.Quest.targetAmount;
        return entry.Status switch
        {
            QuestStatus.Completed => $"{target} s gehalten",
            QuestStatus.Active    => $"noch {Mathf.Max(0, target - entry.Progress)} s",
            _                     => $"{target} s halten",
        };
    }

    // An empty trashTag means any trash counts, so the first catalog icon stands in for "Müll".
    private TrashCatalog.Entry FindTrash(string trashTag)
    {
        if (_trashCatalog == null || _trashCatalog.entries == null) return null;
        if (!string.IsNullOrEmpty(trashTag)) return _trashCatalog.Find(trashTag);
        return _trashCatalog.entries.Length > 0 ? _trashCatalog.entries[0] : null;
    }

    private static string TrashName(TrashCatalog.Entry trash, string trashTag)
    {
        if (string.IsNullOrEmpty(trashTag)) return "Müll";
        return trash != null && !string.IsNullOrEmpty(trash.displayName) ? trash.displayName : trashTag;
    }

    private static string CoralName(CoralCatalog.Entry coral, CoralType type) =>
        coral != null && !string.IsNullOrEmpty(coral.displayName) ? coral.displayName : type.ToString();
}
