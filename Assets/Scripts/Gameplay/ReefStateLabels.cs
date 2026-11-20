// German display names of the reef states, shared by every view that shows one.
public static class ReefStateLabels
{
    public static string Name(ReefState state) => state switch
    {
        ReefState.Restored   => "Wiederhergestellt",
        ReefState.Recovering => "Erholt sich",
        _                    => "Geschädigt",
    };
}
