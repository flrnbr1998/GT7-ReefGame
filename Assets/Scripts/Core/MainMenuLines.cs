public enum MenuScreen { Main, CharacterCreation, Load, Settings }

public enum MainMenuItem { Continue, NewGame, Load, Settings, Quit }

public enum SettingsRow { MasterVolume, MusicVolume, Fullscreen, MouseSensitivity, InvertY }

// View models of the main menu; the view only draws them.
public readonly struct MenuItemLine
{
    public readonly string Label;
    public readonly bool Enabled;
    // Extra space above (Quit sits apart from the rest).
    public readonly bool GapBefore;

    public MenuItemLine(string label, bool enabled, bool gapBefore)
    {
        Label = label;
        Enabled = enabled;
        GapBefore = gapBefore;
    }
}

public readonly struct MenuRowLine
{
    public readonly string Label;
    public readonly string Value;
    // 0–1, or -1 for rows without a slider.
    public readonly float Slider;
    public readonly bool IsTextInput;

    public MenuRowLine(string label, string value, float slider, bool isTextInput = false)
    {
        Label = label;
        Value = value;
        Slider = slider;
        IsTextInput = isTextInput;
    }
}

public readonly struct SaveSlotLine
{
    public readonly string SlotId;
    public readonly string PlayerName;
    public readonly PlayerAnimal Animal;
    public readonly string ReefStateWord;
    // Wellness 0–2 mapped to 0–1.
    public readonly float Wellness01;
    public readonly string PlayTime;
    public readonly string LastPlayed;
    public readonly bool Corrupted;
    public readonly string Problem;

    public SaveSlotLine(string slotId, string playerName, PlayerAnimal animal, string reefStateWord, float wellness01,
                        string playTime, string lastPlayed, bool corrupted, string problem)
    {
        SlotId = slotId;
        PlayerName = playerName;
        Animal = animal;
        ReefStateWord = reefStateWord;
        Wellness01 = wellness01;
        PlayTime = playTime;
        LastPlayed = lastPlayed;
        Corrupted = corrupted;
        Problem = problem;
    }
}
