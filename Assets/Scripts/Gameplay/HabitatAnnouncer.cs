using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

// Notifications of the decor habitats: a move-in names the group, its host decor and the zone, the first move-in of
// a species adds "Neue Art entdeckt" + feedback, a move-out is quiet and throttled. Nothing for habitats that come
// back with a save (restored). Texts: HabitatText, spacing: HabitatAnnouncementQueue.
public sealed class HabitatAnnouncer : ITickable, IDisposable
{
    private sealed class PendingMoveIn
    {
        public Habitat Habitat;
        public bool Discovered;
    }

    private readonly IHabitatService _habitats;
    private readonly IHUDService _hud;
    private readonly IDecorCoralService _decor;
    private readonly IReefZoneService _zones;
    private readonly IFeedbackService _feedback;
    private readonly DecorCoralCatalog _catalog;
    private readonly HabitatAnnouncementQueue _queue = new HabitatAnnouncementQueue();
    // OnSpeciesDiscovered follows OnHabitatInhabited in the same call; both are joined into one message on the next tick.
    private readonly List<PendingMoveIn> _pending = new List<PendingMoveIn>();

    public HabitatAnnouncer(IHabitatService habitats, IDecorCoralService decor, IObjectResolver resolver)
    {
        _habitats = habitats;
        _decor = decor;
        resolver.TryResolve(out _hud);
        resolver.TryResolve(out _zones);
        resolver.TryResolve(out _feedback);
        resolver.TryResolve(out _catalog);
        _habitats.OnHabitatInhabited += HandleInhabited;
        _habitats.OnSpeciesDiscovered += HandleDiscovered;
        _habitats.OnHabitatVacated += HandleVacated;
    }

    public void Dispose()
    {
        _habitats.OnHabitatInhabited -= HandleInhabited;
        _habitats.OnSpeciesDiscovered -= HandleDiscovered;
        _habitats.OnHabitatVacated -= HandleVacated;
    }

    public void Tick()
    {
        foreach (PendingMoveIn moveIn in _pending)
        {
            string text = HabitatText.MovedIn(moveIn.Habitat.Species, AnchorName(moveIn.Habitat), ZoneName(moveIn.Habitat));
            if (moveIn.Discovered)
            {
                text = HabitatText.DiscoveredMovedIn(moveIn.Habitat.Species, text);
                _feedback?.PlayPickupFeedback(moveIn.Habitat.Center);
            }
            _queue.MovedIn(text);
        }
        _pending.Clear();

        string message = _queue.Tick(Time.unscaledDeltaTime);
        if (message != null) _hud?.ShowNotification(message, NotificationKind.Habitat);
    }

    private void HandleInhabited(Habitat habitat, bool restored)
    {
        if (restored || habitat == null) return;
        _pending.Add(new PendingMoveIn { Habitat = habitat });
    }

    private void HandleDiscovered(HabitatSpecies species)
    {
        for (int i = _pending.Count - 1; i >= 0; i--)
            if (_pending[i].Habitat.Species == species)
            {
                _pending[i].Discovered = true;
                return;
            }
    }

    private void HandleVacated(Habitat habitat)
    {
        if (habitat != null) _queue.Vacated(HabitatText.Vacated(habitat.Species));
    }

    private string AnchorName(Habitat habitat)
    {
        DecorPlacement anchor = _decor?.Find(habitat.AnchorHandle);
        if (anchor == null) return null;
        return _catalog != null ? _catalog.DisplayName(anchor.Id) : anchor.Id;
    }

    private string ZoneName(Habitat habitat) =>
        _zones != null && _zones.TryGetZoneAt(habitat.Center, out IReefZone zone) && zone != null ? zone.DisplayName : null;
}
