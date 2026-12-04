using System;
using UnityEngine;
using UnityEngine.EventSystems;

// Forwards uGUI pointer events of one UI element to plain actions, so a view can wire them up in code (main menu,
// decor build strip).
public class MenuPointerTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler,
    IDragHandler, IScrollHandler
{
    public Action Entered;
    public Action Exited;
    public Action Clicked;
    public Action<Vector2> Dragged;
    public Action<float> Scrolled;

    public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke();

    public void OnPointerExit(PointerEventData eventData) => Exited?.Invoke();

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) Clicked?.Invoke();
    }

    public void OnDrag(PointerEventData eventData) => Dragged?.Invoke(eventData.delta);

    public void OnScroll(PointerEventData eventData) => Scrolled?.Invoke(eventData.scrollDelta.y);
}
