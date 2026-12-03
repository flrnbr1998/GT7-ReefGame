using UnityEngine;

// Planting side of the coral repository. Corals no longer spawn on their own (Prompt 10): only SpawnCoralAt,
// called by CoralPlantHandler after spending a seedling, adds one.
public interface ICoralSpawnService
{
    GameObject SpawnCoralAt(Vector3 worldPosition);
    float GetScore();

    void SelectCoral(int index);
    int CoralCount { get; }
    string GetCoralName(int index);
    GameObject GetCoralPrefab(int index);
}
