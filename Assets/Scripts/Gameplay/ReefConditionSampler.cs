using System.Collections.Generic;

// Gameplay adapter for the procedural quests: the zones come from IReefZoneService, the lying trash from
// TrashPickupHandler.Active (a Gameplay registry Core cannot see).
public sealed class ReefConditionSampler : IReefConditionSource
{
    private readonly IReefZoneService _zones;
    private readonly IWellnessService _wellness;
    private readonly List<LyingTrash> _trash = new List<LyingTrash>();

    public ReefConditionSampler(IReefZoneService zones, IWellnessService wellness)
    {
        _zones = zones;
        _wellness = wellness;
    }

    public ReefConditionSnapshot Capture()
    {
        _trash.Clear();
        foreach (TrashPickupHandler trash in TrashPickupHandler.Active)
        {
            if (trash == null) continue;
            string zoneId = _zones != null ? _zones.GetZoneIdAt(trash.transform.position) : string.Empty;
            _trash.Add(new LyingTrash(trash.TrashId, zoneId));
        }

        return ReefConditionSnapshot.Capture(_zones?.Zones, _trash, _wellness != null ? _wellness.Score : 1f);
    }
}
