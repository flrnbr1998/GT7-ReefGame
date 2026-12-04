using TMPro;
using UnityEngine;

// A soft TMP underlay instead of a box keeps text readable over bright water. The caller owns (and destroys)
// the returned runtime material.
public static class TextShadow
{
    public static Material CreateMaterial(TMP_Text source, Color shadow, string name)
    {
        if (source == null || source.fontSharedMaterial == null) return null;
        var material = new Material(source.fontSharedMaterial) { name = $"{name} (runtime)" };
        material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        material.SetColor(ShaderUtilities.ID_UnderlayColor, shadow);
        material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.4f);
        material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.4f);
        material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.3f);
        material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.5f);
        return material;
    }
}
