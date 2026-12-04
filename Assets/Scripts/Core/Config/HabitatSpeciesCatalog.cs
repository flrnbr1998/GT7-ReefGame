using System;
using System.Collections.Generic;
using UnityEngine;

// Visual + movement data per habitat species (prefab, group size, how they swim). The rules for *when* a species
// moves in live in HabitatRuleConfig (Agent A), not here. Filled by Riff → Setup Habitat Animals.
[CreateAssetMenu(menuName = "Riff/Habitat Species Catalog")]
public class HabitatSpeciesCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public HabitatSpecies species;
        public string displayName;
        // Visual-only prefab: pivot at the body centre, facing +Z, normalized to targetLength, no colliders, no scripts.
        public GameObject prefab;
        // Optional second look (e.g. the glowing firefly squid); residents pick it with alternatePrefabChance.
        public GameObject alternatePrefab;
        [Range(0f, 1f)] public float alternatePrefabChance;
        public Sprite icon;
        public HabitatMovementStyle movementStyle;
        [Min(1)] public int groupSizeMin = 1;
        [Min(1)] public int groupSizeMax = 1;
        // Body length in metres after normalization (varies ±sizeVariance per resident).
        [Min(0.05f)] public float targetLength = 0.3f;
        [Range(0f, 0.5f)] public float sizeVariance = 0.1f;
        // Residents stay within this horizontal radius around their habitat centre.
        [Min(0.5f)] public float homeRadius = 4f;
        // Swimming band above the ground inside the habitat.
        public float minHeightAboveGround = 0.5f;
        public float maxHeightAboveGround = 3f;
        [Min(0.05f)] public float swimSpeed = 1.2f;
        // Name of a looping swim clip on the prefab's Animator/Animation, empty = no animation.
        public string swimClip;
        // Emission pulse for glowing species (0 = none).
        [Min(0f)] public float glowIntensity;
    }

    public List<Entry> entries = new List<Entry>();

    public Entry Find(HabitatSpecies species)
    {
        for (int i = 0; i < entries.Count; i++)
            if (entries[i] != null && entries[i].species == species) return entries[i];
        return null;
    }
}
