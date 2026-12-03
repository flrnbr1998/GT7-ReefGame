using System.Collections.Generic;
using TMPro;
using UnityEngine;

// The one place that gives a TMP text its font, size, colour, case and spacing. Views pass the look they had
// before the fonts (size, colour, style, spacing); a level without a font keeps exactly that, a level with a
// font replaces it with the theme's (InventoryTheme.title/heading/body/caption).
// A font whose material cannot draw (shader missing / failed to compile → magenta) is never applied: the text
// keeps the look it asked for and the font is reported once (TextShaderCheck).
public static class ThemeText
{
    private static readonly Dictionary<(int, Color), Material> ShadowMaterials = new Dictionary<(int, Color), Material>();
    private static readonly Dictionary<int, bool> UsableFonts = new Dictionary<int, bool>();

    public static void Apply(TMP_Text text, TextTier tier, float size, Color color,
                             FontStyles style = FontStyles.Normal, float spacing = 0f, InventoryTheme theme = null)
    {
        if (text == null) return;
        TextStyleSpec spec = InventoryTheme.OrDefault(theme).Style(tier);
        TMP_FontAsset font = spec != null && spec.HasFont ? UsableFontFor(spec, size * spec.sizeFactor) : null;

        if (font == null)
        {
            KeepDrawableFont(text);
            text.fontSize = size;
            text.color = color;
            text.fontStyle = style;
            text.characterSpacing = spacing;
            return;
        }

        if (text.font != font)
        {
            text.font = font;
            text.fontSharedMaterial = font.material;
        }
        text.fontSize = size * spec.sizeFactor;
        text.color = spec.color.a > 0f
            ? new Color(spec.color.r, spec.color.g, spec.color.b, color.a * spec.color.a)
            : color;
        text.fontStyle = StyleFor(spec, style);
        text.characterSpacing = spec.characterSpacing;
        text.lineSpacing = spec.lineSpacing;
    }

    public static FontStyles StyleFor(TextStyleSpec spec, FontStyles requested)
    {
        if (spec == null || !spec.HasFont) return requested;
        FontStyles style = requested;
        if (spec.ignoreBold) style &= ~FontStyles.Bold;
        if (spec.italic) style |= FontStyles.Italic;
        if (spec.uppercase) style |= FontStyles.UpperCase;
        return style;
    }

    // Soft underlay for text over bright water. One shared material per font material and colour, so texts of
    // the same level batch; call after Apply (the material belongs to the font Apply chose).
    public static void Shadow(TMP_Text text, Color shadow)
    {
        if (text == null || text.font == null || !IsUsable(text.font)) return;
        Material source = text.font.material != null ? text.font.material : text.fontSharedMaterial;
        if (source == null) return;
        var key = (source.GetInstanceID(), shadow);
        if (!ShadowMaterials.TryGetValue(key, out Material material) || material == null)
        {
            text.fontSharedMaterial = source;
            material = TextShadow.CreateMaterial(text, shadow, $"{text.font.name} Shadow");
            if (material == null) return;
            material.hideFlags = HideFlags.DontSave;
            ShadowMaterials[key] = material;
        }
        text.fontSharedMaterial = material;
    }

    // Font of a level for code that only needs a font (input fields, editor setups); falls back to the TMP default,
    // never to a font that would render magenta.
    public static TMP_FontAsset FontOf(TextTier tier, InventoryTheme theme = null)
    {
        TextStyleSpec spec = InventoryTheme.OrDefault(theme).Style(tier);
        if (spec != null && spec.HasFont && IsUsable(spec.font)) return spec.font;
        TMP_FontAsset fallback = TMP_Settings.instance != null ? TMP_Settings.defaultFontAsset : null;
        return fallback != null ? DrawableOrFallback(fallback) : null;
    }

    public static bool IsUsable(TMP_FontAsset font)
    {
        if (font == null) return false;
        int id = font.GetInstanceID();
        if (UsableFonts.TryGetValue(id, out bool usable)) return usable;

        string problem = TextShaderCheck.Problem(Describe(font.material), requireUnderlay: false);
        usable = problem == null;
        UsableFonts[id] = usable;
        if (!usable)
            Debug.LogError($"[ThemeText] Font \"{font.name}\" is not applied: {problem}. Texts keep their previous font " +
                           "(reimport Assets/TextMesh Pro/Shaders, then Riff → Setup Fonts).", font);
        return usable;
    }

    public static TextShaderCheck.Info Describe(Material material)
    {
        if (material == null) return new TextShaderCheck.Info(false, null, false, false, false);
        Shader shader = material.shader;
        if (shader == null) return new TextShaderCheck.Info(true, null, false, false, false);
        bool hasErrors = false;
#if UNITY_EDITOR
        hasErrors = UnityEditor.ShaderUtil.ShaderHasError(shader);
#endif
        return new TextShaderCheck.Info(true, shader.name, shader.isSupported, hasErrors,
                                        material.HasProperty(TextShaderCheck.UnderlayProperty));
    }

    private static TMP_FontAsset UsableFontFor(TextStyleSpec spec, float finalSize)
    {
        TMP_FontAsset preferred = spec.FontFor(finalSize);
        if (IsUsable(preferred)) return preferred;
        return preferred != spec.font && IsUsable(spec.font) ? spec.font : null;
    }

    // New TMP components take the TMP default font in Awake; if that one cannot draw, use its first fallback that can.
    private static void KeepDrawableFont(TMP_Text text)
    {
        if (text.font == null && TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
            text.font = TMP_Settings.defaultFontAsset;
        if (text.font == null || IsUsable(text.font)) return;
        TMP_FontAsset replacement = DrawableOrFallback(text.font);
        if (replacement == text.font) return;
        text.font = replacement;
        text.fontSharedMaterial = replacement.material;
    }

    private static TMP_FontAsset DrawableOrFallback(TMP_FontAsset font)
    {
        if (IsUsable(font) || font.fallbackFontAssetTable == null) return font;
        foreach (TMP_FontAsset fallback in font.fallbackFontAssetTable)
            if (fallback != null && IsUsable(fallback)) return fallback;
        return font;
    }
}
