using UnityEngine;

// Append only. Markers are drawn in list order (ReefMapPresenter adds names first, moving markers last).
public enum MapMarkerKind { Zone, Landmark, TradeStation, Coral, TrashCluster, QuestGiver, Animal, Habitat }

// Map layers the player can switch on and off in the legend. Append only: the legend stores the index.
public enum MapLayer { Corals, Trash, Zones, Habitats }

public struct MapMarker
{
    public MapMarkerKind kind;
    public AnimalType animal;
    public Vector2 position;
    public bool highlighted;
    // Zone: target of an active zone quest, inked in the quest colour and shown even with the zone layer off.
    public bool questTarget;
    public int count;
    public string label;
    public Color tint;
    // Habitat: the species' icon (HabitatSpeciesCatalog); without one the panel draws the coral glyph in tint.
    public Sprite icon;

    public static MapMarker QuestGiver(Vector2 position, bool hasAvailableQuest) =>
        new MapMarker { kind = MapMarkerKind.QuestGiver, position = position, highlighted = hasAvailableQuest, count = 1 };

    public static MapMarker Animal(AnimalType animal, Vector2 position) =>
        new MapMarker { kind = MapMarkerKind.Animal, animal = animal, position = position, count = 1 };

    public static MapMarker Landmark(Vector2 position, string name, Color tint) =>
        new MapMarker { kind = MapMarkerKind.Landmark, position = position, label = name, tint = tint, count = 1 };

    // Hangs under the reef name (see ReefMapPanel), so it shares the landmark's label position.
    public static MapMarker TradeStation(Vector2 position) =>
        new MapMarker { kind = MapMarkerKind.TradeStation, position = position, count = 1 };

    public static MapMarker Zone(Vector2 position, string name, bool highlighted, bool questTarget = false) =>
        new MapMarker { kind = MapMarkerKind.Zone, position = position, label = name, highlighted = highlighted,
                        questTarget = questTarget, count = 1 };

    public static MapMarker Coral(Vector2 position, int count, string countLabel) =>
        new MapMarker { kind = MapMarkerKind.Coral, position = position, count = count, label = countLabel };

    public static MapMarker Habitat(Vector2 position, HabitatSpecies species, Sprite icon, int count, string countLabel) =>
        new MapMarker { kind = MapMarkerKind.Habitat, position = position, icon = icon, count = count, label = countLabel,
                        tint = HabitatSpeciesColors.Of(species) };

    public static MapMarker TrashCluster(Vector2 position, int count, string countLabel) =>
        new MapMarker { kind = MapMarkerKind.TrashCluster, position = position, count = count, label = countLabel };
}
