using System;
using TMPro;
using UnityEngine;

// The four text levels of the UI. Views name the level, ThemeText (Gameplay) applies the look from InventoryTheme.
public enum TextTier
{
    Title,      // main menu title, zone name, pause heading
    Heading,    // tabs, sections, menu entries, speaker name, buttons
    Body,       // dialog lines, answers, tooltips, quest texts, lists, notes
    Caption     // subtitles, "Felsplateau · 12 m Tiefe", key hints
}

// Look of one text level. Without a font the level keeps the look the view asks for (the pre-font look), so a
// theme that Riff → Setup Fonts has not filled yet changes nothing.
[Serializable]
public class TextStyleSpec
{
    public TMP_FontAsset font;
    [Tooltip("Used instead of font below smallFontBelow (after the size factor): optical sizes with wider gaps.")]
    public TMP_FontAsset smallFont;
    public float smallFontBelow;
    [Tooltip("Multiplied onto the size the view asks for; the narrow faces need more height for the same width.")]
    [Min(0.1f)] public float sizeFactor = 1f;
    [Tooltip("Alpha 0 = keep the colour the view asks for. Otherwise RGB replaces it, alphas multiply.")]
    public Color color = Color.clear;
    public bool italic;
    public bool uppercase;
    [Tooltip("Drops the Bold the view asks for: the stencil faces have no bold weight, a faked one fills the gaps.")]
    public bool ignoreBold;
    public float characterSpacing;
    public float lineSpacing;

    public TextStyleSpec() { }

    public TextStyleSpec(float sizeFactor, Color color, bool italic, bool uppercase, bool ignoreBold,
                         float characterSpacing, float lineSpacing, float smallFontBelow = 0f)
    {
        this.sizeFactor = sizeFactor;
        this.color = color;
        this.italic = italic;
        this.uppercase = uppercase;
        this.ignoreBold = ignoreBold;
        this.characterSpacing = characterSpacing;
        this.lineSpacing = lineSpacing;
        this.smallFontBelow = smallFontBelow;
    }

    public bool HasFont => font != null;

    public TMP_FontAsset FontFor(float finalSize) =>
        smallFont != null && finalSize < smallFontBelow ? smallFont : font;

    public static readonly Color StencilYellow = new Color32(0xF2, 0xC2, 0x00, 0xFF);

    public static TextStyleSpec DefaultTitle()   => new TextStyleSpec(1.05f, StencilYellow, true, true, true, 1f, -25f);
    public static TextStyleSpec DefaultHeading() => new TextStyleSpec(1.12f, Color.clear, false, true, true, 4f, 0f, 22f);
    public static TextStyleSpec DefaultBody()    => new TextStyleSpec(1.12f, Color.clear, false, false, false, 0f, 0f);
    public static TextStyleSpec DefaultCaption() => new TextStyleSpec(1.12f, Color.clear, true, false, false, 1f, 0f);
}
