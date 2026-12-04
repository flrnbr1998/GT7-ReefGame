using System.Collections.Generic;
using UnityEngine;
using VContainer;

// Zone repository in the scene: feeds the pure ReefZoneService with the player position every frame and
// with trash positions whenever TrashPickupHandler.Active changes. Trash also sinks and drifts after spawning,
// so the count is refreshed on a slow interval as well — never every frame.
public class ReefZoneManager : MonoBehaviour
{
    [SerializeField] private Transform _player;
    [Tooltip("Seconds between recounts while nothing spawned or was collected; catches trash drifting across a border.")]
    [SerializeField, Min(0.5f)] private float _trashRefreshSeconds = 3f;

    // Coalesces bursts (a spawn wave, the wellness-0 reset destroying everything) into one recount.
    private const float MinRecountSeconds = 0.25f;

    private readonly List<Vector3> _trashPositions = new List<Vector3>();
    private IReefZoneTracking _tracking;
    private bool _hasZones;
    private bool _trashDirty = true;
    private float _sinceRecount;

    [Inject]
    public void Construct(IReefZoneTracking tracking, IReefZoneService zones)
    {
        _tracking = tracking;
        _hasZones = zones.HasZones;
    }

    private void OnEnable() => TrashPickupHandler.OnActiveChanged += MarkTrashDirty;

    private void OnDisable() => TrashPickupHandler.OnActiveChanged -= MarkTrashDirty;

    private void Start()
    {
        if (_player == null)
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null) _player = tagged.transform;
        }
        if (_tracking == null) Debug.LogWarning("[ReefZoneManager] Not injected — is it in the scene of the GameLifetimeScope?", this);
    }

    private void Update()
    {
        if (_tracking == null || !_hasZones) return;

        if (_player != null) _tracking.TrackPlayer(_player.position, Time.deltaTime);

        _sinceRecount += Time.deltaTime;
        bool due = _trashDirty ? _sinceRecount >= MinRecountSeconds : _sinceRecount >= _trashRefreshSeconds;
        if (due) RecountTrash();
    }

    private void RecountTrash()
    {
        _trashDirty = false;
        _sinceRecount = 0f;
        _trashPositions.Clear();
        foreach (TrashPickupHandler trash in TrashPickupHandler.Active)
            if (trash != null) _trashPositions.Add(trash.transform.position);
        _tracking.TrackTrash(_trashPositions);
    }

    private void MarkTrashDirty() => _trashDirty = true;
}
