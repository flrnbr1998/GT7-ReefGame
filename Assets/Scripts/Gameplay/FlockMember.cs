using UnityEngine;
using UnityEngine.Serialization;

// Per-prefab tuning, read once at spawn; FlockManager moves all members centrally, so a member has no Update of its own.
public class FlockMember : MonoBehaviour
{
    [FormerlySerializedAs("speed")] [SerializeField] private float _speedMultiplier = 1f;

    public float SpeedMultiplier => _speedMultiplier;
}
