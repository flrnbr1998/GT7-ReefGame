using System;
using UnityEngine;

[CreateAssetMenu(fileName = "CoralCatalog", menuName = "Riff/Coral Catalog")]
public class CoralCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public CoralType coralType;
        public string displayName;
        public Sprite icon;
    }

    public Entry[] entries;

    public Entry Find(CoralType coralType)
    {
        if (entries == null) return null;
        foreach (Entry entry in entries)
            if (entry.coralType == coralType) return entry;
        return null;
    }
}
