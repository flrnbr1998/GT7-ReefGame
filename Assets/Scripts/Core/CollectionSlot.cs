using UnityEngine;

// View model of one collection slot: a trash or coral kind and how often it was collected.
public readonly struct CollectionSlot
{
    public const string UndiscoveredTitle = "???";

    public readonly CollectionCategory Category;
    public readonly string DisplayName;
    public readonly Sprite Icon;
    public readonly int Count;

    public CollectionSlot(CollectionCategory category, string displayName, Sprite icon, int count)
    {
        Category = category;
        DisplayName = displayName;
        Icon = icon;
        Count = count;
    }

    public bool Discovered => Count > 0;
    public string TooltipTitle => Discovered ? DisplayName : UndiscoveredTitle;
}
