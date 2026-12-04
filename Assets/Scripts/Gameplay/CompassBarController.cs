using UnityEngine;
using VContainer;

// Builds the CompassBarPresenter (injected in GameLifetimeScope's build callback) and ticks it with the camera's
// view direction — not the body's — so the bar matches the picture, and with what currently covers the screen.
public class CompassBarController : MonoBehaviour
{
    [SerializeField] private CompassBarView _view;

    private IWorldMarkerSource _source;
    private CompassBarConfig _config;
    private IDialogService _dialogs;
    private IHUDService _hud;
    private IReefTradeService _trade;
    private PauseMenuController _pause;
    private IDecorBuildMode _decorBuild;
    private Transform _player;
    private CompassBarPresenter _presenter;

    [Inject]
    public void Construct(IWorldMarkerSource source, CompassBarConfig config, IDialogService dialogs, IHUDService hud,
                          IReefTradeService trade, PauseMenuController pause, PlayerController player,
                          IDecorBuildMode decorBuild)
    {
        _source = source;
        _config = config;
        _dialogs = dialogs;
        _hud = hud;
        _trade = trade;
        _pause = pause;
        _decorBuild = decorBuild;
        _player = player != null ? player.transform : null;
    }

    private void Start()
    {
        if (_view == null || _source == null)
        {
            if (_view != null) _view.SetVisible(false);
            return;
        }
        _presenter = new CompassBarPresenter(_view, _source, _config);
    }

    private void OnDestroy() => _presenter?.Dispose();

    private void LateUpdate()
    {
        if (_presenter == null) return;
        Camera camera = PS_TiltFive.Core.CameraHelper.Main;
        Transform view = camera != null ? camera.transform : _player;
        if (view == null) return;

        var cover = new CompassBarCover
        {
            dialog = _dialogs != null && _dialogs.IsActive,
            inventory = _hud != null && _hud.IsVisible,
            trade = _trade != null && _trade.IsOpen,
            pause = _pause != null && _pause.IsOpen,
            decorBuild = _decorBuild != null && _decorBuild.IsOpen,
        };
        Vector3 player = _player != null ? _player.position : view.position;
        _presenter.Tick(Time.unscaledDeltaTime, cover, view.forward, player);
    }
}
