// View model of one answer in the dialog option list.
public readonly struct DialogOptionLine
{
    public readonly string Text;
    // Chosen before (info question): shown greyed out, still selectable.
    public readonly bool Visited;

    public DialogOptionLine(string text, bool visited)
    {
        Text = text;
        Visited = visited;
    }
}
