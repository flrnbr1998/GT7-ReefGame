using System;
using UnityEngine;

public interface IAnimalSpawnService
{
    event Action<AnimalType> OnAnimalSpawned;
    event Action<AnimalType> OnAnimalDespawned;

    bool TryGetPosition(AnimalType type, out Vector3 position);
}
