using UnityEngine;
using VContainer;

// Builds the ZoneEntryBannerPresenter and tells it when the screen is covered (dialog, inventory or trade menu).
public class ZoneEntryBannerController : MonoBehaviour
{
    [SerializeField] private ZoneEntryBanner _banner;

    private IReefZoneService _zones;
    private IDialogService _dialogs;
    private IHUDService _hud;
    private IReefTradeService _trade;
    private ZoneEntryBannerPresenter _presenter;

    [Inject]
    public void Construct(IReefZoneService zones, IDialogService dialogs, IHUDService hud, IReefTradeService trade)
    {
        _trade = trade;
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
        bool covered = (_dialogs != null && _dialogs.IsActive) || (_hud != null && _hud.IsVisible) ||
                       (_trade != null && _trade.IsOpen);
        _presenter.Tick(Time.unscaledDeltaTime, covered);
    }
}
