using UnityEngine;
using VContainer.Unity;

// Ticks the habitat timers on HabitatRuleSettings.evaluateInterval (Core has no Unity loop). The first tick runs at
// once, so a garden that changed before the first frame is evaluated without waiting.
public sealed class HabitatDirector : ITickable
{
    private readonly IHabitatService _habitats;
    private float _accumulated;
    private bool _first = true;

    public HabitatDirector(IHabitatService habitats)
    {
        _habitats = habitats;
    }

    public void Tick()
    {
        _accumulated += Time.deltaTime;
        if (!_first && _accumulated < _habitats.Settings.evaluateInterval) return;
        _first = false;
        float deltaTime = _accumulated;
        _accumulated = 0f;
        _habitats.Tick(deltaTime);
    }
}
