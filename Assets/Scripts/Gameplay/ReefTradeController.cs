using UnityEngine;
using VContainer;

// Scene side of the reef trade: builds the presenter for the ReefTradePanel, locks movement while the menu is
// open and gives feedback for a trade. Optional like the panel (injected by GameLifetimeScope's build callback
// after Riff → Setup Reef Trade); without it the stations stay out of reach, so the menu can never open without UI.
public class ReefTradeController : MonoBehaviour
{
    [SerializeField] private ReefTradePanel _panel;

    private IReefTradeService _trade;
    private IInputService _input;
    private IHUDService _hud;
    private IFeedbackService _feedback;
    private IObjectResolver _resolver;
    private ReefTradePresenter _presenter;
    private CoralCatalog _coralCatalog;
    private DecorCoralCatalog _decorCatalog;
    private int _releaseMovementAfterFrame = -1;

    public static bool IsReady { get; private set; }

    [Inject]
    public void Construct(IReefTradeService trade, IInputService input, IHUDService hud, IFeedbackService feedback,
                          IObjectResolver resolver)
    {
        _trade = trade;
        _input = input;
        _hud = hud;
        _feedback = feedback;
        _resolver = resolver;
        _trade.OnTradeOpened += HandleOpened;
        _trade.OnTradeClosed += HandleClosed;
        _trade.OnTradeCompleted += HandleTradeCompleted;
    }

    private void Start()
    {
        if (_trade == null || _panel == null) return;

        _resolver.TryResolve(out TrashCatalog trashCatalog);
        _resolver.TryResolve(out _coralCatalog);
        _resolver.TryResolve(out _decorCatalog);
        _presenter = new ReefTradePresenter(_panel, _trade,
            _resolver.Resolve<ITrashCollectionService>(), _resolver.Resolve<ICoralSeedlingService>(),
            _resolver.Resolve<IWellnessService>(), _resolver.Resolve<ICoralUnlockService>(), _input,
            trashCatalog, _coralCatalog, _resolver.Resolve<IDecorCoralService>(), _decorCatalog,
            _resolver.Resolve<IReefStateService>(), _resolver.Resolve<CoralEcologySettings>());
        IsReady = true;
    }

    private void OnDestroy()
    {
        if (_presenter != null) IsReady = false;
        _presenter?.Dispose();
        if (_trade == null) return;
        _trade.OnTradeOpened -= HandleOpened;
        _trade.OnTradeClosed -= HandleClosed;
        _trade.OnTradeCompleted -= HandleTradeCompleted;
        if (_trade.IsOpen) _input.SetMovementEnabled(true);
    }

    private void Update()
    {
        _presenter?.Tick();

        if (_releaseMovementAfterFrame >= 0 && Time.frameCount > _releaseMovementAfterFrame)
        {
            _releaseMovementAfterFrame = -1;
            if (!_trade.IsOpen) _input.SetMovementEnabled(true);
        }
    }

    private void HandleOpened(IReefTradeStation station)
    {
        _releaseMovementAfterFrame = -1;
        _input.SetMovementEnabled(false);
    }

    // One frame later: the Tab / Escape that closed the menu must not reach the inventory, pickup or planting.
    private void HandleClosed(IReefTradeStation station) => _releaseMovementAfterFrame = Time.frameCount;

    private void HandleTradeCompleted(IReefTradeStation station, TradeOffer offer)
    {
        if (offer.IsDecor)
        {
            string decor = _decorCatalog != null ? _decorCatalog.DisplayName(offer.rewardDecorId) : offer.rewardDecorId;
            _hud?.ShowNotification($"{offer.rewardAmount}× {decor} gecraftet – B öffnet den Deko-Bau-Modus");
        }
        else
        {
            CoralCatalog.Entry entry = _coralCatalog != null ? _coralCatalog.Find(offer.rewardType) : null;
            string coral = entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : offer.rewardType.ToString();
            _hud?.ShowNotification($"{offer.rewardAmount}× {coral}-Setzling gecraftet");
        }

        if (_feedback != null && station is Component component)
            _feedback.PlayPickupFeedback(PlayerPosition(component.transform.position));
    }

    // The reef centre can be far away; the burst plays where the player is, next to the menu.
    private static Vector3 PlayerPosition(Vector3 fallback)
    {
        GameObject player = GameObject.FindWithTag("Player");
        return player != null ? player.transform.position : fallback;
    }
}
