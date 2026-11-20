using UnityEngine;

public sealed class QuestLogEntry
{
    public QuestDefinition Quest { get; }
    public string GiverId { get; internal set; }
    public QuestStatus Status { get; internal set; }
    public int Progress { get; internal set; }

    public float NormalizedProgress =>
        Quest.targetAmount > 0 ? Mathf.Clamp01((float)Progress / Quest.targetAmount) : 0f;

    internal QuestLogEntry(QuestDefinition quest, string giverId)
    {
        Quest = quest;
        GiverId = giverId ?? string.Empty;
        Status = QuestStatus.Available;
    }
}
