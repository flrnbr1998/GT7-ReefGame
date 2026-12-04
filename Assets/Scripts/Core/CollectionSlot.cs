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
    public readonly bool Discovered;

    // discovered: null = collected at least once; habitat residents pass their own (a species can come back with a
    // save before its first counted move-in).
    public CollectionSlot(CollectionCategory category, string displayName, Sprite icon, int count, string note = null,
                          bool? discovered = null)
    {
        Note = note ?? string.Empty;
        Discovered = discovered ?? count > 0;
        Category = category;
        DisplayName = displayName;
        Icon = icon;
        Count = count;
    }

    public string TooltipTitle => Discovered ? DisplayName : UndiscoveredTitle;
}
