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
        [Min(0.05f)] public float minScale = DecorPlacementMath.DefaultMinScale;
        [Min(0.05f)] public float maxScale = DecorPlacementMath.DefaultMaxScale;
        [Tooltip("Group in the build mode's strip. Empty = \"" + OtherCategory + "\".")]
        public string category;
    }

    public const string SoftCorals = "Weichkorallen";
    public const string StonyCorals = "Steinkorallen";
    public const string SpongesAndFans = "Schwämme & Fächer";
    public const string OtherCategory = "Sonstiges";
    private static readonly string[] KnownCategoryOrder = { SoftCorals, StonyCorals, SpongesAndFans };

    public List<Entry> entries = new List<Entry>();

    // The placeable entries (with id and prefab) grouped by category.
    public IReadOnlyList<DecorCategory> Categories =>
        GroupByCategory(entries, entry => entry.prefab != null);

    // Stable order: the known categories first (soft, stony, sponges & fans), then others as they first appear,
    // "Sonstiges" (empty category) last; entries keep their catalog order inside a category. Entries without id
    // or rejected by include are left out, empty categories never appear.
    public static List<DecorCategory> GroupByCategory(IEnumerable<Entry> source, Func<Entry, bool> include)
    {
        var categories = new List<DecorCategory>();
        DecorCategory other = null;
        if (source == null) return categories;
        foreach (Entry entry in source)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.id)) continue;
            if (include != null && !include(entry)) continue;
            string name = CategoryName(entry.category);
            DecorCategory category;
            if (name == OtherCategory)
                category = other ?? (other = new DecorCategory(OtherCategory, int.MaxValue));
            else
            {
                category = categories.Find(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
                if (category == null)
                {
                    category = new DecorCategory(name, categories.Count);
                    categories.Add(category);
                }
            }
            category.Add(entry);
        }
        categories.Sort((a, b) =>
        {
            int order = KnownIndex(a.Name).CompareTo(KnownIndex(b.Name));
            return order != 0 ? order : a.FirstSeen.CompareTo(b.FirstSeen);
        });
        if (other != null) categories.Add(other);
        return categories;
    }

    private static int KnownIndex(string name)
    {
        for (int i = 0; i < KnownCategoryOrder.Length; i++)
            if (string.Equals(KnownCategoryOrder[i], name, StringComparison.OrdinalIgnoreCase)) return i;
        return KnownCategoryOrder.Length;
    }

    public static string CategoryName(string category) =>
        string.IsNullOrWhiteSpace(category) ? OtherCategory : category.Trim();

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

public sealed class DecorCategory
{
    private readonly List<DecorCoralCatalog.Entry> _entries = new List<DecorCoralCatalog.Entry>();

    public string Name { get; }
    public IReadOnlyList<DecorCoralCatalog.Entry> Entries => _entries;
    // Position of the first entry in the catalog; keeps the order of unknown categories stable.
    public int FirstSeen { get; }

    public DecorCategory(string name, int firstSeen = 0)
    {
        Name = name;
        FirstSeen = firstSeen;
    }

    public void Add(DecorCoralCatalog.Entry entry) => _entries.Add(entry);
}

// The one comparison of decor ids (case-insensitive, trimmed), like TrashId for trash.
public static class DecorId
{
    public static bool Matches(string a, string b) =>
        !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) &&
        string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    public static string Normalize(string id) => string.IsNullOrWhiteSpace(id) ? string.Empty : id.Trim().ToLowerInvariant();
}
