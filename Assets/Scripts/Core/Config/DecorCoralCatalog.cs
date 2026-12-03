using System;
using System.Collections.Generic;
using UnityEngine;

// The decor corals the stations can craft: pure decoration, no wellness, no decomposition, no seeds.
// Built by Riff → Setup Decor Corals (prefabs in Assets/Art/DecorCorals/, icons in Assets/Sprites/DecorIcons/).
[CreateAssetMenu(fileName = "DecorCoralCatalog", menuName = "Riff/Decor Coral Catalog")]
public class DecorCoralCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string id;
        public string displayName;
        [Tooltip("Pivot at the bottom, normalised base size, trigger collider for taking it back.")]
        public GameObject prefab;
        public Sprite icon;
        [Min(0.05f)] public float minScale = 0.5f;
        [Min(0.05f)] public float maxScale = 2f;
    }

    public List<Entry> entries = new List<Entry>();

    public Entry Find(string id)
    {
        if (entries == null || string.IsNullOrWhiteSpace(id)) return null;
        foreach (Entry entry in entries)
            if (entry != null && DecorId.Matches(entry.id, id)) return entry;
        return null;
    }

    public string DisplayName(string id)
    {
        Entry entry = Find(id);
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : id;
    }
}

// The one comparison of decor ids (case-insensitive, trimmed), like TrashId for trash.
public static class DecorId
{
    public static bool Matches(string a, string b) =>
        !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) &&
        string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    public static string Normalize(string id) => string.IsNullOrWhiteSpace(id) ? string.Empty : id.Trim().ToLowerInvariant();
}
