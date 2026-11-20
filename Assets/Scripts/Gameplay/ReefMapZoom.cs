using System;
using UnityEngine;
using UnityEngine.EventSystems;

// Mouse-wheel zoom towards the cursor and drag-to-pan, clamped so the parchment always covers the frame.
// uGUI events only reach this while the pointer is over the map, and the open inventory has already
// disabled movement — CoralPlantHandler ignores the wheel while IInputService.IsMovementEnabled is false.
public class ReefMapZoom : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler
{
    [SerializeField] private RectTransform _viewport;
    [SerializeField] private RectTransform _content;
    [SerializeField] private float _maxZoom = 4f;
    [SerializeField] private float _zoomStepPerNotch = 1.2f;

    private float _zoom = 1f;
    private Vector2 _lastDragPoint;

    public event Action<float> OnZoomChanged;

    public void OnScroll(PointerEventData eventData)
    {
        if (_viewport == null || _content == null) return;

        float previous = _zoom;
        _zoom = Mathf.Clamp(_zoom * Mathf.Pow(_zoomStepPerNotch, eventData.scrollDelta.y), 1f, _maxZoom);
        if (Mathf.Approximately(previous, _zoom)) return;

        // Both rects are center-pivoted, so the content point under the cursor is (cursor - offset) / zoom.
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_viewport, eventData.position, eventData.pressEventCamera, out Vector2 cursor))
        {
            Vector2 contentPoint = (cursor - _content.anchoredPosition) / previous;
            _content.anchoredPosition = cursor - contentPoint * _zoom;
        }

        _content.localScale = new Vector3(_zoom, _zoom, 1f);
        ClampOffset();
        OnZoomChanged?.Invoke(_zoom);
    }

    public void OnBeginDrag(PointerEventData eventData) =>
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_viewport, eventData.position, eventData.pressEventCamera, out _lastDragPoint);

    public void OnDrag(PointerEventData eventData)
    {
        if (_viewport == null || _content == null || _zoom <= 1f) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_viewport, eventData.position, eventData.pressEventCamera, out Vector2 point)) return;

        _content.anchoredPosition += point - _lastDragPoint;
        _lastDragPoint = point;
        ClampOffset();
    }

    private void ClampOffset()
    {
        Vector2 limit = _viewport.rect.size * ((_zoom - 1f) * 0.5f);
        Vector2 offset = _content.anchoredPosition;
        _content.anchoredPosition = new Vector2(
            Mathf.Clamp(offset.x, -limit.x, limit.x),
            Mathf.Clamp(offset.y, -limit.y, limit.y));
    }
}
