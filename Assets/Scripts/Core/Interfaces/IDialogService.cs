using System;
using System.Collections.Generic;

// Walks a DialogGraph; knows neither camera nor UI — those listen to the events.
public interface IDialogService
{
    bool IsActive { get; }
    DialogNode CurrentNode { get; }
    IReadOnlyList<DialogOption> VisibleOptions { get; }
    IDialogParticipant Participant { get; }
    bool CanCancel { get; }

    event Action<IDialogParticipant> OnDialogStarted;
    event Action<DialogNode, IReadOnlyList<DialogOption>> OnNodeEntered;
    event Action OnDialogEnded;

    bool StartDialog(DialogGraph graph, string entryNodeId, IDialogParticipant npc);
    void Choose(int visibleOptionIndex);
    void Advance();
    void Cancel();
    void EndDialog();

    // Already chosen options (info questions) are greyed out but stay selectable.
    bool WasChosen(DialogOption option);
}
