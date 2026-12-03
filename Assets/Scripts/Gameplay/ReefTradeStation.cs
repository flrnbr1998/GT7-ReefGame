using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VContainer;

// A MapLandmark reef as a trade station: within _interactRadius of the reef's bounds, E opens the trade menu
// (through InteractionDirector — the station never reads the key). Added by Riff → Setup Reef Trade.
[RequireComponent(typeof(MapLandmark))]
public class ReefTradeStation : MonoBehaviour, IReefTradeStation, IInteractable
{
    [SerializeField] private ReefTradeOffers _offers;
    [Tooltip("Metres from the reef's bounds (blocker cubes excluded) within which E opens the trade menu.")]
    [SerializeField, Min(0.5f)] private float _interactRadius = 6f;
    [SerializeField] private float _labelHeight = 1.6f;
    [SerializeField] private TMP_Text _label;

    [Inject] private IInteractionService _interactions;
    [Inject] private IReefTradeService _trade;

    // Stations are scene objects (zero or many), not services — the map reads them from here.
    private static readonly List<ReefTradeStation> _active = new List<ReefTradeStation>();
    public static IReadOnlyList<ReefTradeStation> Active => _active;

    private MapLandmark _landmark;
    private Bounds _bounds;
    private bool _hasBounds;
    private Vector3 _playerPosition;
    private bool _focused;

    public MapLandmark Landmark => _landmark != null ? _landmark : _landmark = GetComponent<MapLandmark>();

    // ── IReefTradeStation ─────────────────────────────────────────────────────

    public string StationId =>
        _offers != null && !string.IsNullOrEmpty(_offers.stationId) ? _offers.stationId : gameObject.name;

    public string DisplayName =>
        Landmark != null && !string.IsNullOrEmpty(Landmark.DisplayName) ? Landmark.DisplayName : gameObject.name;

    public string Tagline => _offers != null ? _offers.tagline : string.Empty;

    public IReadOnlyList<TradeOffer> Offers =>
        _offers != null && _offers.offers != null ? (IReadOnlyList<TradeOffer>)_offers.offers : Array.Empty<TradeOffer>();

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        if (_label == null) _label = BuildLabel();
        _label.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        _active.Add(this);
        _interactions?.Register(this);
    }

    private void OnDisable()
    {
        _active.Remove(this);
        _interactions?.Unregister(this);
        if (_trade != null && _trade.CurrentStation == (IReefTradeStation)this) _trade.Close();
    }

    private void OnDestroy()
    {
        if (_label != null) Destroy(_label.gameObject);
    }

    // Injection runs after OnEnable for scene objects, so the first registration happens here.
    private void Start()
    {
        if (_offers == null)
            Debug.LogWarning($"[ReefTradeStation] '{name}' has no ReefTradeOffers — run Riff → Setup Reef Trade.", this);
        _interactions?.Register(this);
    }

    private void LateUpdate()
    {
        if (!_focused) return;
        PlaceLabel();
    }

    // ── IInteractable ─────────────────────────────────────────────────────────

    public InteractionKind Kind => InteractionKind.TradeStation;

    public bool TryGetReach(Vector3 playerPosition, out float distance)
    {
        _playerPosition = playerPosition;
        distance = Mathf.Sqrt(ReefBounds.SqrDistance(playerPosition));
        return isActiveAndEnabled && ReefTradeController.IsReady && Offers.Count > 0 && distance <= _interactRadius;
    }

    public void SetFocused(bool focused)
    {
        _focused = focused;
        if (_label == null) return;
        _label.gameObject.SetActive(focused);
        if (focused) PlaceLabel();
    }

    public void Interact() => _trade?.Open(this);

    // The reef is static, so its silhouette bounds are measured once; MapLandmark leaves out the blocker cubes.
    private Bounds ReefBounds
    {
        get
        {
            if (!_hasBounds)
            {
                _bounds = Landmark != null ? Landmark.CalculateBounds() : new Bounds(transform.position, Vector3.one);
                _hasBounds = true;
            }
            return _bounds;
        }
    }

    // The reefs are tens of metres wide: the hint floats on the edge nearest to the player instead of the centre.
    private void PlaceLabel()
    {
        Bounds bounds = ReefBounds;
        Vector3 edge = bounds.ClosestPoint(_playerPosition);
        edge.y = Mathf.Clamp(_playerPosition.y + _labelHeight, bounds.min.y + _labelHeight, bounds.max.y + _labelHeight);
        _label.transform.position = edge;

        Camera cam = PS_TiltFive.Core.CameraHelper.Main;
        if (cam != null)
            _label.transform.rotation = Quaternion.LookRotation(_label.transform.position - cam.transform.position);
    }

    private TMP_Text BuildLabel()
    {
        // Not parented to the reef: MapLandmark measures the group's renderers, the label's mesh must not count.
        var labelObject = new GameObject($"TradeLabel_{name}");
        var text = labelObject.AddComponent<TextMeshPro>();
        text.text = $"E – Tauschen\n<size=70%>{DisplayName}</size>";
        text.alignment = TextAlignmentOptions.Center;
        ThemeText.Apply(text, TextTier.Heading, 4f, text.color);
        text.enableWordWrapping = false;
        return text;
    }

    private void OnDrawGizmosSelected()
    {
        Bounds bounds = Landmark != null ? Landmark.CalculateBounds() : new Bounds(transform.position, Vector3.one);
        Gizmos.color = new Color(0.95f, 0.85f, 0.55f, 0.8f);
        Gizmos.DrawWireCube(bounds.center, bounds.size + Vector3.one * (_interactRadius * 2f));
    }
}
