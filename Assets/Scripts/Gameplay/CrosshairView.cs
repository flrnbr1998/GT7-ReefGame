using UnityEngine;
using UnityEngine.UI;

// Small dot in the screen centre while mouse look holds the cursor: pickup (left click) and planting
// (right click) aim through it (IInputService.GetPointerRay). Built by Riff → Setup Player Controls.
[RequireComponent(typeof(Graphic))]
public class CrosshairView : MonoBehaviour
{
    private Graphic _graphic;

    private void Awake()
    {
        _graphic = GetComponent<Graphic>();
        _graphic.raycastTarget = false;
    }

    private void LateUpdate()
    {
        bool visible = Cursor.lockState == CursorLockMode.Locked;
        if (_graphic.enabled != visible) _graphic.enabled = visible;
    }
}
