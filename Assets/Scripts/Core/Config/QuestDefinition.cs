using UnityEngine;

public enum QuestType { TrashZoneClear, CoralPlant, TrashTypeCollect, WellnessHold }

// Story quests come from the QuestDialog chains and share one slot; procedural ones are generated at runtime
// (ProceduralQuestGenerator) and share their own slots — see QuestSlots.
public enum QuestOrigin { Story, Procedural }

[CreateAssetMenu(fileName = "QuestDefinition", menuName = "Riff/Quest Definition")]
public class QuestDefinition : ScriptableObject
{
    public string questId;
    public string displayText;
    public QuestType questType;
    public QuestOrigin origin = QuestOrigin.Story;
    public int targetAmount;
    public string trashTag;
    // CoralPlant only; existing assets default to counting every coral type.
    public bool anyCoralType = true;
    public CoralType coralType = CoralType.BubbleCoral;
    [Tooltip("Only trash collected inside this reef zone counts (TrashZoneClear / TrashTypeCollect). Empty = everywhere.")]
    public string zoneId;
    public float wellnessThreshold = 1.3f;
    public CoralType rewardUnlock = CoralType.BubbleCoral;
    [Tooltip("Seedlings paid out on completion (ICoralSeedlingService.Add), in addition to rewardUnlock. 0 = none.")]
    public CoralType rewardSeedlingType = CoralType.BubbleCoral;
    public int rewardSeedlingAmount;
    public string rewardText;

    public bool HasZone => !string.IsNullOrEmpty(zoneId);
}
