using System;
using System.Collections.Generic;
using UnityEngine;

// Shows the zone name when the player enters a zone: fade in → hold → fade out. Never while a dialog or the
// inventory covers the screen; a zone entered meanwhile is shown afterwards, but only if the player is still in it.
// The same zone stays quiet for RepeatCooldownSeconds so swimming back and forth across a border is not noisy.
public sealed class ZoneEntryBannerPresenter : IDisposable
{
    public const float FadeInSeconds = 0.6f;
    public const float HoldSeconds = 2.5f;
    public const float FadeOutSeconds = 0.8f;
    public const float RepeatCooldownSeconds = 20f;

    private const float TotalSeconds = FadeInSeconds + HoldSeconds + FadeOutSeconds;

    private readonly IZoneEntryBannerView _view;
    private readonly IReefZoneService _zones;
    private readonly Dictionary<string, float> _lastShown = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

    private IReefZone _pending;
    private float _clock;
    private bool _showing;
    private float _elapsed;
    private float _alpha;

    public ZoneEntryBannerPresenter(IZoneEntryBannerView view, IReefZoneService zones)
    {
        _view = view;
        _zones = zones;
        _zones.OnPlayerZoneChanged += HandlePlayerZoneChanged;
        _pending = _zones.PlayerZone; // the start zone, if the service already knows it
        SetAlpha(0f);
    }

    public bool IsShowing => _showing;

    public void Dispose() => _zones.OnPlayerZoneChanged -= HandlePlayerZoneChanged;

    // Unscaled delta: the banner also fades while the game is paused.
    public void Tick(float deltaTime, bool blocked)
    {
        _clock += deltaTime;

        if (blocked)
        {
            if (_showing) Hide();
            return;
        }

        if (_pending != null)
        {
            IReefZone zone = _pending;
            _pending = null;
            if (zone == _zones.PlayerZone && !RecentlyShown(zone)) Show(zone);
        }

        if (!_showing) return;
        _elapsed += deltaTime;
        if (_elapsed >= TotalSeconds) Hide();
        else SetAlpha(AlphaAt(_elapsed));
    }

    public static float AlphaAt(float elapsed)
    {
        if (elapsed < FadeInSeconds) return elapsed / FadeInSeconds;
        if (elapsed < FadeInSeconds + HoldSeconds) return 1f;
        return Mathf.Clamp01(1f - (elapsed - FadeInSeconds - HoldSeconds) / FadeOutSeconds);
    }

    public static string Subtitle(IReefZone zone)
    {
        int depth = Mathf.RoundToInt(zone.AverageDepth);
        return depth > 0 ? $"{zone.GeologyName} · {depth} m Tiefe" : zone.GeologyName;
    }

    // Leaving every zone clears a pending name too: there is nothing current to catch up on.
    private void HandlePlayerZoneChanged(IReefZone previous, IReefZone current) => _pending = current;

    private bool RecentlyShown(IReefZone zone) =>
        _lastShown.TryGetValue(zone.ZoneId ?? string.Empty, out float shownAt) && _clock - shownAt < RepeatCooldownSeconds;

    private void Show(IReefZone zone)
    {
        _view.SetText(zone.DisplayName, Subtitle(zone));
        _lastShown[zone.ZoneId ?? string.Empty] = _clock;
        // A banner still on screen continues from its current brightness instead of blinking out.
        _elapsed = _showing ? _alpha * FadeInSeconds : 0f;
        _showing = true;
        SetAlpha(AlphaAt(_elapsed));
    }

    private void Hide()
    {
        _showing = false;
        SetAlpha(0f);
    }

    private void SetAlpha(float alpha)
    {
        _alpha = alpha;
        _view.SetAlpha(alpha);
    }
}
