using System;
using System.Collections.Generic;
using UnityEngine;

// Shared fakes and builders for the dialog tests.
internal sealed class DialogFakeWellness : IWellnessService
{
    public float Score { get; set; } = 1f;
    public event Action<float> OnScoreChanged { add { } remove { } }
    public void Recalculate(float coralCount, float trashCount, float habitatBonus) { }
}

internal sealed class DialogFakeUnlocks : ICoralUnlockService
{
    public event Action<CoralType> OnCoralUnlocked { add { } remove { } }
    public event Action OnUnlocksRestored { add { } remove { } }
    public IReadOnlyCollection<CoralType> Unlocked => (CoralType[])Enum.GetValues(typeof(CoralType));
    public bool IsUnlocked(CoralType coralType) => true;
    public void Unlock(CoralType coralType) { }
    public void RestoreUnlocked(IEnumerable<CoralType> unlocked) { }
}

internal sealed class FakeDialogParticipant : IDialogParticipant, IQuestGiver
{
    public string DisplayName => "Krabbe Kalle";
    public Transform Anchor => null;
    public Transform LookTarget => null;
    public QuestDefinition CurrentQuest { get; set; }
    public readonly List<bool> TalkingCalls = new List<bool>();
    public void SetTalking(bool talking) => TalkingCalls.Add(talking);
}

internal sealed class DialogTestAssets : IDisposable
{
    private readonly List<ScriptableObject> _created = new List<ScriptableObject>();

    public QuestDefinition Quest(string id, int target = 1)
    {
        var quest = ScriptableObject.CreateInstance<QuestDefinition>();
        quest.questId = id;
        quest.questType = QuestType.TrashZoneClear;
        quest.targetAmount = target;
        quest.trashTag = string.Empty;
        _created.Add(quest);
        return quest;
    }

    public DialogGraph Graph(params DialogNode[] nodes)
    {
        var graph = ScriptableObject.CreateInstance<DialogGraph>();
        graph.nodes = new List<DialogNode>(nodes);
        _created.Add(graph);
        return graph;
    }

    public void Dispose()
    {
        foreach (ScriptableObject asset in _created) UnityEngine.Object.DestroyImmediate(asset);
        _created.Clear();
    }

    public static DialogNode Node(string id, string next = "", params DialogOption[] options) => new DialogNode
    {
        id = id,
        text = id,
        next = next,
        options = new List<DialogOption>(options),
    };

    public static DialogOption Option(string text, string target, DialogAction action = DialogAction.None,
                                      DialogConditionType condition = DialogConditionType.Always) => new DialogOption
    {
        text = text,
        targetNodeId = target,
        action = action,
        condition = new DialogCondition { type = condition },
    };
}
