using UnityEngine;

// View model of one collection slot: a trash or coral kind and how often it was collected.
public readonly struct CollectionSlot
{
    public const string UndiscoveredTitle = "???";

    public readonly CollectionCategory Category;
    public readonly string DisplayName;
    public readonly Sprite Icon;
    public readonly int Count;
    // Extra tooltip line, e.g. "zersetzt: Strohhalm · 14 m" for corals; empty for most slots.
    public readonly string Note;

    public CollectionSlot(CollectionCategory category, string displayName, Sprite icon, int count, string note = null)
    {
        Note = note ?? string.Empty;
        Category = category;
        DisplayName = displayName;
        Icon = icon;
        Count = count;
    }

    public bool Discovered => Count > 0;
    public string TooltipTitle => Discovered ? DisplayName : UndiscoveredTitle;
}
