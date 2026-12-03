using UnityEngine;

// spawnCoralBase is gone: corals no longer grow on their own (Prompt 10), only planted ones count.
[CreateAssetMenu(fileName = "WellnessConfig", menuName = "ReefGame/WellnessConfig")]
public class WellnessConfig : ScriptableObject
{
    [Range(0.1f, 10f)] public float coralValue = WellnessBalance.DefaultCoralValue;
    [Range(0.1f, 10f)] public float trashValue = WellnessBalance.DefaultTrashValue;
    [Range(0f, 2f)]    public float bleachThreshold = 0.8f;
    [Range(0f, 2f)]    public float recolorThreshold = 1.1f;
    public float spawnTrashBase = 16f;
}
