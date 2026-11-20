// Separate from IDialogParticipant: an animal can talk without handing out quests.
public interface IQuestGiver
{
    QuestDefinition CurrentQuest { get; }
}
