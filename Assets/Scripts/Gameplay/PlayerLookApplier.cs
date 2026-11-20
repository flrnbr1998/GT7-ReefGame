using UnityEngine;

// Applies size and tint of a PlayerLook to a model. The tint goes through a property block on _Color, so no
// material is copied and the original colours return when the tint is switched off.
public static class PlayerLookApplier
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    public static void ApplyScale(Transform model, Vector3 baseScale, PlayerLook look) =>
        model.localScale = baseScale * look.Normalized().scale;

    public static void ApplyTint(GameObject root, PlayerLook look)
    {
        if (root == null) return;
        PlayerLook normalized = look.Normalized();
        var block = new MaterialPropertyBlock();
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer) continue;
            if (!normalized.tinted)
            {
                renderer.SetPropertyBlock(null);
                continue;
            }
            renderer.GetPropertyBlock(block);
            block.SetColor(ColorId, normalized.TintColor);
            renderer.SetPropertyBlock(block);
        }
    }
}
