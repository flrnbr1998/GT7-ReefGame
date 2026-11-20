using System;
using UnityEngine;
using UnityEngine.EventSystems;

// Forwards uGUI pointer events of one menu element to plain actions, so the view can wire them up in code.
public class MenuPointerTarget : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, IDragHandler, IScrollHandler
{
    public Action Entered;
    public Action Clicked;
    public Action<Vector2> Dragged;
    public Action<float> Scrolled;

    public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke();

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) Clicked?.Invoke();
    }

    public void OnDrag(PointerEventData eventData) => Dragged?.Invoke(eventData.delta);

    public void OnScroll(PointerEventData eventData) => Scrolled?.Invoke(eventData.scrollDelta.y);
}
