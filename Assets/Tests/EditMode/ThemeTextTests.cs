using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;

public class ThemeTextTests
{
    private readonly List<Object> _created = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        foreach (Object created in _created)
            if (created != null) Object.DestroyImmediate(created);
        _created.Clear();
    }

    private InventoryTheme Theme()
    {
        var theme = ScriptableObject.CreateInstance<InventoryTheme>();
        _created.Add(theme);
        return theme;
    }

    private TMP_Text Text()
    {
        var go = new GameObject("ThemeTextTest");
        _created.Add(go);
        return go.AddComponent<TextMeshPro>();
    }

    // A distinct font object with a valid material: a copy of the TMP default.
    private TMP_FontAsset Font(string name)
    {
        TMP_FontAsset source = TMP_Settings.defaultFontAsset;
        Assume.That(source, Is.Not.Null, "TMP Settings default font needed");
        TMP_FontAsset copy = Object.Instantiate(source);
        copy.name = name;
        _created.Add(copy);
        return copy;
    }

    [Test]
    public void Apply_WithoutFont_KeepsTheLookTheViewAsksFor()
    {
        InventoryTheme theme = Theme();
        TMP_Text text = Text();
        TMP_FontAsset before = text.font;

        ThemeText.Apply(text, TextTier.Title, 40f, Color.red, FontStyles.Bold, 7f, theme);

        Assert.AreSame(before, text.font);
        Assert.AreEqual(40f, text.fontSize, 1e-4f);
        Assert.AreEqual(Color.red, text.color);
        Assert.AreEqual(FontStyles.Bold, text.fontStyle);
        Assert.AreEqual(7f, text.characterSpacing, 1e-4f);
    }

    [Test]
    public void Apply_Title_UsesFontYellowItalicCapsAndDropsBold()
    {
        InventoryTheme theme = Theme();
        TMP_FontAsset font = Font("Title");
        theme.title.font = font;
        TMP_Text text = Text();

        ThemeText.Apply(text, TextTier.Title, 40f, new Color(1f, 0f, 0f, 0.5f), FontStyles.Bold, 18f, theme);

        Assert.AreSame(font, text.font);
        Assert.AreEqual(40f * theme.title.sizeFactor, text.fontSize, 1e-4f);
        Color yellow = TextStyleSpec.StencilYellow;
        Assert.AreEqual(yellow.r, text.color.r, 1e-4f);
        Assert.AreEqual(yellow.g, text.color.g, 1e-4f);
        Assert.AreEqual(0.5f, text.color.a, 1e-4f, "alphas multiply, so fades keep working");
        Assert.IsTrue((text.fontStyle & FontStyles.Italic) != 0);
        Assert.IsTrue((text.fontStyle & FontStyles.UpperCase) != 0);
        Assert.IsTrue((text.fontStyle & FontStyles.Bold) == 0, "stencil has no bold weight");
        Assert.AreEqual(theme.title.characterSpacing, text.characterSpacing, 1e-4f, "level spacing replaces the view's");
        Assert.AreEqual(theme.title.lineSpacing, text.lineSpacing, 1e-4f);
    }

    [Test]
    public void Apply_Body_KeepsBoldAndColourAndUsesNoCaps()
    {
        InventoryTheme theme = Theme();
        theme.body.font = Font("Body");
        TMP_Text text = Text();

        ThemeText.Apply(text, TextTier.Body, 20f, Color.cyan, FontStyles.Bold, 5f, theme);

        Assert.AreEqual(FontStyles.Bold, text.fontStyle, "values stay bold, no italic, no capitals");
        Assert.AreEqual(Color.cyan, text.color);
        Assert.AreEqual(20f * theme.body.sizeFactor, text.fontSize, 1e-4f);
        Assert.Greater(text.fontSize, 20f, "narrow face: larger than before");
        Assert.AreEqual(0f, text.characterSpacing, 1e-4f);
    }

    [Test]
    public void Apply_Caption_IsItalic()
    {
        InventoryTheme theme = Theme();
        theme.caption.font = Font("Caption");
        TMP_Text text = Text();

        ThemeText.Apply(text, TextTier.Caption, 16f, Color.white, FontStyles.Normal, 0f, theme);

        Assert.AreEqual(FontStyles.Italic, text.fontStyle);
    }

    [Test]
    public void Apply_Heading_TakesSmallFontBelowThreshold_AndCaps()
    {
        InventoryTheme theme = Theme();
        TMP_FontAsset large = Font("Heading");
        TMP_FontAsset small = Font("SmallHeading");
        theme.heading.font = large;
        theme.heading.smallFont = small;
        theme.heading.smallFontBelow = 22f;
        TMP_Text text = Text();

        ThemeText.Apply(text, TextTier.Heading, 15f, Color.white, FontStyles.Normal, 0f, theme);
        Assert.AreSame(small, text.font);
        Assert.IsTrue((text.fontStyle & FontStyles.UpperCase) != 0);

        ThemeText.Apply(text, TextTier.Heading, 30f, Color.white, FontStyles.Normal, 0f, theme);
        Assert.AreSame(large, text.font);
    }

    [Test]
    public void Apply_TwiceWithSameSize_DoesNotGrowTheText()
    {
        InventoryTheme theme = Theme();
        theme.body.font = Font("Body");
        TMP_Text text = Text();

        ThemeText.Apply(text, TextTier.Body, 20f, Color.white, FontStyles.Normal, 0f, theme);
        ThemeText.Apply(text, TextTier.Body, 20f, Color.white, FontStyles.Normal, 0f, theme);

        Assert.AreEqual(20f * theme.body.sizeFactor, text.fontSize, 1e-4f);
    }

    [Test]
    public void StyleFor_WithoutFont_ReturnsTheRequestedStyle()
    {
        var spec = TextStyleSpec.DefaultTitle();
        Assert.AreEqual(FontStyles.Bold | FontStyles.Italic, ThemeText.StyleFor(spec, FontStyles.Bold | FontStyles.Italic));
        Assert.AreEqual(FontStyles.Bold, ThemeText.StyleFor(null, FontStyles.Bold));
    }

    [Test]
    public void Apply_NullText_DoesNothing()
    {
        Assert.DoesNotThrow(() => ThemeText.Apply(null, TextTier.Body, 10f, Color.white));
    }
}
