// A dialog participant that can speak about more than one quest in one dialog: the story crab that also carries a
// procedural offer. DialogAction.FocusOffer switches its IQuestGiver.CurrentQuest to the offer until the dialog ends.
public interface IDialogTopicHost
{
    void FocusOffer();
}
