using UnityEngine;

// Marks a placed decor coral in the scene; the handle finds its record in IDecorCoralService.
public class PlacedDecorView : MonoBehaviour
{
    public int Handle { get; private set; }
    public string DecorId { get; private set; }

    public void Bind(int handle, string decorId)
    {
        Handle = handle;
        DecorId = decorId;
    }
}
