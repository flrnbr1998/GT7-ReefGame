using UnityEngine;

public enum QuestType { TrashZoneClear, CoralPlant, TrashTypeCollect, WellnessHold }

[CreateAssetMenu(fileName = "QuestDefinition", menuName = "Riff/Quest Definition")]
public class QuestDefinition : ScriptableObject
{
    public string questId;
    public string displayText;
    public QuestType questType;
    public int targetAmount;
    public string trashTag;
    // CoralPlant only; existing assets default to counting every coral type.
    public bool anyCoralType = true;
    public CoralType coralType = CoralType.BubbleCoral;
    public string zoneId;
    public float wellnessThreshold = 1.3f;
    public CoralType rewardUnlock = CoralType.BubbleCoral;
    public string rewardText;
}
