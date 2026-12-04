using System;
using System.Collections.Generic;

// Passive view of the dialog UI (subtitle, option list, letterbox); DialogPresenter drives it.
public interface IDialogView
{
    event Action<int> OnOptionHovered;
    event Action<int> OnOptionClicked;

    void SetVisible(bool visible);
    // Returns the number of visible characters, so the presenter knows when the typewriter is done.
    int SetLine(string speaker, string text);
    void SetVisibleCharacters(int count);
    void SetOptions(IReadOnlyList<DialogOptionLine> options);
    void SetSelectedOption(int index);
    void SetContinueHintVisible(bool visible);
}
