using System;
using System.Collections.Generic;
using UnityEngine;

// Passive view of the decor build mode HUD (bottom bar: category/item strip, name line, key hints).
// Driven by DecorBuildHudPresenter; knows nothing about input, camera or the decor service.
public interface IDecorBuildHudView
{
    void SetVisible(bool visible);
    void SetMode(DecorBuildSubMode mode);
    void SetCategories(IReadOnlyList<string> names, int selectedIndex);
    void SetItems(IReadOnlyList<DecorBuildItemLine> items, int selectedIndex);
    // title = name of the selected/carried piece, detail = e.g. "1,5× · ×3 im Lager · am Hang"
    void SetSelection(string title, string detail);
    void SetKeyHints(IReadOnlyList<DecorKeyHint> hints);
    // empty text hides the status line; warning = shortage colour ("Hier nicht möglich", "Zu weit weg")
    void SetStatus(string text, bool warning);
    // Habitat progress at the preview ("Clownfisch-Familie: noch 1 Schwamm"); empty hides the line.
    // fulfilled = the piece completes or joins a habitat (highlight colour).
    void SetHabitatHint(string text, bool fulfilled);

    // Tabs above the slots (name + pieces with stock); clickable while picking.
    void SetCategoryTabs(IReadOnlyList<DecorBuildCategoryLine> categories, int selectedIndex);
    // Picking state: the strip is highlighted and takes clicks, hover and the wheel (scrolls the slots).
    void SetPicking(bool picking);

    // Only raised while picking. Indices are into the current category's pieces / the categories.
    event Action<int> OnItemClicked;
    // -1 when the pointer leaves the pieces.
    event Action<int> OnItemHovered;
    event Action<int> OnCategoryClicked;
}

public readonly struct DecorBuildCategoryLine
{
    public string Name { get; }
    // Pieces of the category with stock > 0.
    public int Available { get; }

    public DecorBuildCategoryLine(string name, int available)
    {
        Name = name;
        Available = available;
    }
}

public enum DecorBuildSubMode
{
    Place,
    Edit
}

public readonly struct DecorBuildItemLine
{
    public string Id { get; }
    public string DisplayName { get; }
    public Sprite Icon { get; }
    public int Count { get; }
    public bool Available => Count > 0;

    public DecorBuildItemLine(string id, string displayName, Sprite icon, int count)
    {
        Id = id;
        DisplayName = displayName;
        Icon = icon;
        Count = count;
    }
}

public readonly struct DecorKeyHint
{
    // Keys as shown in the key caps, e.g. "W A S D", "Q / E", "Leertaste"
    public string Keys { get; }
    public string Label { get; }

    public DecorKeyHint(string keys, string label)
    {
        Keys = keys;
        Label = label;
    }
}
