using UnityEngine;

// Marks a placed decor coral in the scene; the handle finds its record in IDecorCoralService. Highlighted while the
// edit crosshair aims at it: a brighter, warmer _Color per material slot through a MaterialPropertyBlock (no
// material copies).
public class PlacedDecorView : MonoBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly Color HighlightColor = new Color(1f, 0.86f, 0.3f, 1f);
    private const float HighlightMix = 0.35f;
    private const float HighlightGain = 1.45f;

    private static MaterialPropertyBlock _block;
    private Renderer[] _renderers;
    private bool _highlighted;

    public int Handle { get; private set; }
    public string DecorId { get; private set; }

    public void Bind(int handle, string decorId)
    {
        Handle = handle;
        DecorId = decorId;
    }

    public void SetHighlighted(bool highlighted)
    {
        if (highlighted == _highlighted) return;
        _highlighted = highlighted;
        if (_renderers == null) _renderers = GetComponentsInChildren<Renderer>(true);
        if (_block == null) _block = new MaterialPropertyBlock();

        foreach (Renderer target in _renderers)
        {
            if (target == null) continue;
            Material[] materials = target.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                _block.Clear();
                Material material = materials[i];
                if (highlighted && material != null && material.HasProperty(ColorId))
                {
                    Color original = material.GetColor(ColorId);
                    Color tinted = Color.Lerp(original, HighlightColor, HighlightMix) * HighlightGain;
                    tinted.a = original.a;
                    _block.SetColor(ColorId, tinted);
                }
                target.SetPropertyBlock(_block, i);
            }
        }
    }
}
