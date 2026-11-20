using System;
using UnityEngine;

[CreateAssetMenu(fileName = "TrashCatalog", menuName = "Riff/Trash Catalog")]
public class TrashCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string trashId;
        public string displayName;
        public Sprite icon;
    }

    public Entry[] entries;

    public Entry Find(string trashId)
    {
        if (entries == null) return null;
        foreach (Entry entry in entries)
            if (TrashId.Matches(entry.trashId, trashId)) return entry;
        return null;
    }
}
