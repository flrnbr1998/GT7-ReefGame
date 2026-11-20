using System;
using System.Collections.Generic;
using UnityEngine;

public enum DialogSpeaker { Npc, Player }

public enum DialogCameraShot { OverShoulder, NpcCloseUp, PlayerCloseUp, Wide }

// Quest conditions refer to the speaking NPC's current quest unless a questId is given.
public enum DialogConditionType { Always, QuestAvailable, QuestActive, QuestCompleted, NoActiveQuest, WellnessAtLeast }

// New actions get a new value here plus one handler in DialogService; nodes and options stay untouched.
// AcceptOffer / DeclineOffer act on the procedural offer of the speaker's current quest (IProceduralQuestService);
// FocusOffer switches a story NPC that also carries an offer to that offer (IDialogTopicHost). Append only:
// graphs store the index.
public enum DialogAction { None, StartCurrentQuest, EndDialog, AcceptOffer, DeclineOffer, FocusOffer }

// Which of the graph's entry nodes fits the state of the NPC's quest chain.
public enum DialogEntry { Available, Active, Done }

[Serializable]
public struct DialogCondition
{
    public DialogConditionType type;
    [Tooltip("Optional; empty = the NPC's current quest (QuestCompleted then means: the whole chain is done).")]
    public string questId;
    [Tooltip("WellnessAtLeast only.")]
    public float wellness;

    public static DialogCondition Always => new DialogCondition { type = DialogConditionType.Always };
}

[Serializable]
public class DialogOption
{
    public string text;
    [Tooltip("Empty = the dialog ends after this option.")]
    public string targetNodeId;
    public DialogCondition condition;
    public DialogAction action;
}

[Serializable]
public class DialogNode
{
    public string id;
    public DialogSpeaker speaker;
    [Tooltip("Placeholders: {quest} quest text, {objective} objective + progress, {reward} reward text, {name} NPC name.")]
    [TextArea(2, 6)] public string text;
    public DialogCameraShot cameraShot;
    public List<DialogOption> options = new List<DialogOption>();
    [Tooltip("Used when no option is visible; empty = the dialog ends on advance.")]
    public string next;
    [Tooltip("Escape leaves the dialog on this node.")]
    public bool allowCancel = true;
}

[CreateAssetMenu(fileName = "DialogGraph", menuName = "Riff/Dialog Graph")]
public class DialogGraph : ScriptableObject
{
    public const string DefaultEntryAvailable = "entry_available";
    public const string DefaultEntryActive = "entry_active";
    public const string DefaultEntryDone = "entry_done";

    public string entryAvailable = DefaultEntryAvailable;
    public string entryActive = DefaultEntryActive;
    public string entryDone = DefaultEntryDone;
    public List<DialogNode> nodes = new List<DialogNode>();

    public DialogNode Find(string nodeId)
    {
        if (string.IsNullOrEmpty(nodeId) || nodes == null) return null;
        foreach (DialogNode node in nodes)
            if (node != null && node.id == nodeId) return node;
        return null;
    }

    public string EntryNodeId(DialogEntry entry) => entry switch
    {
        DialogEntry.Active => entryActive,
        DialogEntry.Done   => entryDone,
        _                  => entryAvailable,
    };

    // Another NPC's active quest still opens the "available" entry; its accept option is hidden by QuestAvailable.
    public static DialogEntry SelectEntry(QuestDefinition currentQuest, QuestDefinition activeQuest)
    {
        if (currentQuest == null) return DialogEntry.Done;
        return activeQuest == currentQuest ? DialogEntry.Active : DialogEntry.Available;
    }
}
