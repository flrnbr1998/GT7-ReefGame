using UnityEngine;
using VContainer;

// Builds the ZoneEntryBannerPresenter and tells it when the screen is covered (dialog or inventory).
public class ZoneEntryBannerController : MonoBehaviour
{
    [SerializeField] private ZoneEntryBanner _banner;

    private IReefZoneService _zones;
    private IDialogService _dialogs;
    private IHUDService _hud;
    private ZoneEntryBannerPresenter _presenter;

    [Inject]
    public void Construct(IReefZoneService zones, IDialogService dialogs, IHUDService hud)
    {
        _zones = zones;
        _dialogs = dialogs;
        _hud = hud;
    }

    private void Start()
    {
        if (_zones == null || _banner == null || !_zones.HasZones)
        {
            if (_banner != null) _banner.SetAlpha(0f);
            return;
        }
        _presenter = new ZoneEntryBannerPresenter(_banner, _zones);
    }

    private void OnDestroy() => _presenter?.Dispose();

    private void Update()
    {
        if (_presenter == null) return;
        bool covered = (_dialogs != null && _dialogs.IsActive) || (_hud != null && _hud.IsVisible);
        _presenter.Tick(Time.unscaledDeltaTime, covered);
    }
}
