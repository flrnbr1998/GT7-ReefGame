using System;
using System.Collections.Generic;
using UnityEngine;

// The animals the player can swim as: model, portrait and how big the model should be. Lives in
// Assets/Resources (created by Riff → Setup Save System) so the menu scene and the game both find it.
[CreateAssetMenu(fileName = "PlayerAnimalCatalog", menuName = "Riff/Player Animal Catalog")]
public class PlayerAnimalCatalog : ScriptableObject
{
    public const string ResourcesPath = "PlayerAnimalCatalog";

    [Serializable]
    public class Entry
    {
        public PlayerAnimal animal;
        [Tooltip("Animal prefab or imported model. Only its renderers are used; scripts, colliders and rigidbodies are stripped. Empty = the player's own model (fish).")]
        public GameObject model;
        [Tooltip("Off for the fish: the player keeps its own model in game, the model above is only used for previews and the portrait.")]
        public bool replacePlayerModel = true;
        public Sprite portrait;
        [Tooltip("Longest side of the model in metres after normalising.")]
        [Min(0.05f)] public float size = 1.2f;
        [Tooltip("Model rotation relative to the player (some models face +X or -Z).")]
        public Vector3 rotationOffset;
        [Tooltip("Multiplies the camera's distance to the player, so large animals stay in frame.")]
        [Min(0.1f)] public float cameraDistanceScale = 1f;
        [Tooltip("Walks on the ground instead of swimming (crab): looking up and down only turns the camera.")]
        public bool grounded;
    }

    public List<Entry> entries = new List<Entry>();

    public Entry Find(PlayerAnimal animal)
    {
        if (entries == null) return null;
        foreach (Entry entry in entries)
            if (entry != null && entry.animal == animal) return entry;
        return null;
    }

    public static PlayerAnimalCatalog Load() => Resources.Load<PlayerAnimalCatalog>(ResourcesPath);
}
