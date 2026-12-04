using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

// Reticle in the screen centre while mouse look holds the cursor: pickup (left click) and planting (right click)
// aim through it (IInputService.GetPointerRay), and it shows what it aims at (AimReticleRules). In the decor
// build mode only while editing (it aims at placed decor then), always idle there. Built by Riff → Setup Player Controls.
[RequireComponent(typeof(Graphic))]
public class CrosshairView : MonoBehaviour
{
    private const float RingSize = 26f;
    private const float CaptionGap = 10f;
    private const float PopSeconds = 0.08f;
    private const float PopFromScale = 0.7f;
    private const float NoGroundAlpha = 0.4f;

    private static readonly Color PlantValidColor = new Color(0.45f, 0.95f, 0.55f, 0.9f);
    private static readonly Color PickupColor = new Color(1f, 1f, 1f, 0.9f);

    private Graphic _graphic;
    private IDecorBuildMode _decorBuild;
    private IInputService _input;
    private InventoryTheme _theme;
    private Color _dotColor;
    private Image _ring;
    private TextMeshProUGUI _caption;
    private AimReticleState _state = AimReticleState.Idle;
    private float _popStart = -1f;

    private const float DotSize = 7f;

    // Fallback when the scene has no crosshair (Riff → Setup Player Controls not run or not saved): the same dot,
    // as the first child of the HUD canvas (behind every panel), or on an own overlay canvas without HUD.
    public static CrosshairView CreateRuntime(Canvas hudCanvas)
    {
        Transform parent = hudCanvas != null ? hudCanvas.rootCanvas.transform : null;
        if (parent == null)
        {
            var canvasObject = new GameObject("CrosshairCanvas", typeof(RectTransform));
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            parent = canvasObject.transform;
        }

        var go = new GameObject("Crosshair", typeof(RectTransform), typeof(Image), typeof(Outline));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(DotSize, DotSize);

        var image = go.GetComponent<Image>();
        image.sprite = InventoryTheme.OrDefault(null).categoryDisc;
        image.color = new Color(1f, 1f, 1f, 0.75f);
        image.raycastTarget = false;
        var outline = go.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0.08f, 0.12f, 0.55f);
        outline.effectDistance = new Vector2(1f, -1f);
        return go.AddComponent<CrosshairView>();
    }

    [Inject]
    public void Construct(IDecorBuildMode decorBuild, IInputService input)
    {
        _decorBuild = decorBuild;
        _input = input;
    }

    private void Awake()
    {
        _graphic = GetComponent<Graphic>();
        _graphic.raycastTarget = false;
        _dotColor = _graphic.color;
        _theme = InventoryTheme.OrDefault(null);
        BuildRing();
        BuildCaption();
        Apply(AimReticleState.Idle, true);
    }

    private void BuildRing()
    {
        if (_theme == null || _theme.categoryRing == null) return;
        var go = new GameObject("Ring", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(RingSize, RingSize);
        _ring = go.GetComponent<Image>();
        _ring.sprite = _theme.categoryRing;
        _ring.raycastTarget = false;
        _ring.enabled = false;
    }

    private void BuildCaption()
    {
        var go = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(200f, 24f);
        rect.anchoredPosition = new Vector2(0f, -(RingSize * 0.5f + CaptionGap));
        _caption = go.GetComponent<TextMeshProUGUI>();
        ThemeText.Apply(_caption, TextTier.Caption, 16f, Color.white, FontStyles.Normal, 0f, _theme);
        ThemeText.Shadow(_caption, _theme.dialogShadowColor);
        _caption.alignment = TextAlignmentOptions.Center;
        _caption.enableWordWrapping = false;
        _caption.raycastTarget = false;
        _caption.text = string.Empty;
    }

    private void LateUpdate()
    {
        bool building = _decorBuild != null && _decorBuild.IsOpen;
        bool visible = Cursor.lockState == CursorLockMode.Locked &&
                       (!building || _decorBuild.SubMode == DecorBuildSubMode.Edit);
        if (_graphic.enabled != visible) _graphic.enabled = visible;
        if (!visible)
        {
            Apply(AimReticleState.Idle, false);
            return;
        }

        AimReticleState state = AimReticleState.Idle;
        if (!building && _input != null)
        {
            AimTargetKind kind = AimTargetKind.None;
            if (PickupTargeting.TryFind(_input.GetPointerRay(), out IPickupTarget target))
                kind = target is CoralHarvestTarget ? AimTargetKind.Coral : AimTargetKind.Trash;
            state = AimReticleRules.Resolve(kind, CoralRingInventory.IsVisible, CoralPlantHandler.CurrentPlantAim);
        }

        Apply(state, false);
        AnimatePop();
    }

    private void Apply(AimReticleState state, bool force)
    {
        if (!force && state == _state) return;
        bool hadRing = AimReticleRules.ShowsRing(_state);
        _state = state;

        bool ring = AimReticleRules.ShowsRing(state);
        Color dot = _dotColor;
        if (state == AimReticleState.PlantNoGround) dot.a = NoGroundAlpha;
        _graphic.color = dot;

        if (_ring != null)
        {
            _ring.enabled = ring;
            _ring.color = RingColor(state);
            if (ring && !hadRing) _popStart = Time.unscaledTime;
            if (!ring) _ring.rectTransform.localScale = Vector3.one;
            else if (hadRing) _ring.rectTransform.localScale = Vector3.one;
        }

        if (_caption != null)
        {
            _caption.text = AimReticleRules.Caption(state);
            _caption.color = state == AimReticleState.PlantNoSeedling ? _theme.tradeShortageColor
                : state == AimReticleState.Harvest ? TextStyleSpec.StencilYellow : Color.white;
        }
    }

    private void AnimatePop()
    {
        if (_ring == null || !_ring.enabled || _popStart < 0f) return;
        float t = Mathf.Clamp01((Time.unscaledTime - _popStart) / PopSeconds);
        _ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(PopFromScale, 1f, t);
        if (t >= 1f) _popStart = -1f;
    }

    private static Color RingColor(AimReticleState state)
    {
        switch (state)
        {
            case AimReticleState.Harvest: return TextStyleSpec.StencilYellow;
            case AimReticleState.PlantValid: return PlantValidColor;
            case AimReticleState.PlantNoSeedling: return InventoryTheme.OrDefault(null).tradeShortageColor;
            default: return PickupColor;
        }
    }
}
