using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class FontCharsetTests
{
    [Test]
    public void Missing_IsRequiredMinusAvailable_InOrderAndOnce()
    {
        var available = new HashSet<char>("abc");
        Assert.AreEqual("dx", FontCharset.Missing("abdcxdx", available.Contains));
    }

    [Test]
    public void Missing_IgnoresWhitespaceAndControlCharacters()
    {
        Assert.AreEqual("◇", FontCharset.Missing(" \n\t◇", _ => false));
    }

    [Test]
    public void Missing_WithoutPredicate_ReportsEverything_AndEmptyInputNothing()
    {
        Assert.AreEqual("ab", FontCharset.Missing("ab", null));
        Assert.AreEqual(string.Empty, FontCharset.Missing(null, _ => false));
        Assert.AreEqual(string.Empty, FontCharset.Missing("ab", _ => true));
    }

    [Test]
    public void Baked_HasPrintableAsciiAndGermanTypography()
    {
        string baked = FontCharset.Baked;
        for (char c = ' '; c <= '~'; c++) StringAssert.Contains(c.ToString(), baked);
        foreach (char c in "ÄÖÜäöüß„“‚‘–—…·×°%") StringAssert.Contains(c.ToString(), baked);
        Assert.AreEqual(baked.Length, new HashSet<char>(baked).Count, "no duplicates");
    }

    [Test]
    public void Union_KeepsOrderWithoutDuplicates()
    {
        Assert.AreEqual("abcd", FontCharset.Union("abca", "dcb"));
        Assert.AreEqual("x", FontCharset.Union(null, "x"));
    }

    [Test]
    public void NonAsciiInLiterals_FindsStringsAndChars_SkipsComments()
    {
        const string source =
            "// → only a comment\n" +
            "/* « block » */\n" +
            "var a = \"◇ Zone · 12 m\";\n" +
            "char c = '×';\n" +
            "var v = @\"Ä \"\"quoted\"\" ü\";\n" +
            "var e = \"tab\\t»\";\n";

        string found = FontCharset.NonAsciiInLiterals(source);

        Assert.AreEqual("◇·×Äü»", found);
    }

    [Test]
    public void NonAsciiInLiterals_EscapedQuoteDoesNotEndTheString()
    {
        Assert.AreEqual("…", FontCharset.NonAsciiInLiterals("x = \"say \\\"hi\\\" …\"; // ✓"));
        Assert.AreEqual(string.Empty, FontCharset.NonAsciiInLiterals(null));
    }

    [Test]
    public void Describe_ListsCodePoints()
    {
        Assert.AreEqual("'◇' U+25C7", FontCharset.Describe("◇"));
    }
}

public class InventoryThemeUpgradeTests
{
    [Test]
    public void Upgrade_Revision0_ReplacesUntunedHighlights_KeepsTunedOnes()
    {
        var theme = ScriptableObject.CreateInstance<InventoryTheme>();
        try
        {
            theme.revision = 0;
            theme.dialogSpeakerColor = new Color32(0xF2, 0xD7, 0x8C, 0xFF);
            theme.tradeButtonColor = new Color32(0x10, 0x20, 0x30, 0xFF);
            theme.bodyFontSize = 23f;

            List<string> report = theme.Upgrade();

            Color yellow = TextStyleSpec.StencilYellow;
            Assert.AreEqual(yellow.r, theme.dialogSpeakerColor.r, 1e-3f, "old default replaced");
            Assert.AreEqual(yellow.g, theme.dialogSpeakerColor.g, 1e-3f);
            Assert.AreEqual(((Color)new Color32(0x10, 0x20, 0x30, 0xFF)).r, theme.tradeButtonColor.r, 1e-3f, "tuned by hand: kept");
            Assert.AreEqual(23f, theme.bodyFontSize, 1e-4f, "other tuning untouched");
            Assert.AreEqual(InventoryTheme.CurrentRevision, theme.revision);
            Assert.IsFalse(theme.IsOutdated);
            Assert.IsTrue(report.Exists(line => line.Contains("tradeButtonColor") && line.Contains("kept")));
        }
        finally
        {
            Object.DestroyImmediate(theme);
        }
    }

    [Test]
    public void Upgrade_KeepsAssignedFontsAndRestoresMissingLevels()
    {
        var theme = ScriptableObject.CreateInstance<InventoryTheme>();
        try
        {
            theme.revision = 0;
            theme.body.sizeFactor = 1.3f;
            theme.caption = null;

            theme.Upgrade();

            Assert.AreEqual(1.3f, theme.body.sizeFactor, 1e-4f);
            Assert.IsNotNull(theme.caption);
            Assert.IsTrue(theme.caption.italic);
        }
        finally
        {
            Object.DestroyImmediate(theme);
        }
    }

    [Test]
    public void Upgrade_CurrentRevision_ChangesNothing()
    {
        var theme = ScriptableObject.CreateInstance<InventoryTheme>();
        try
        {
            theme.revision = InventoryTheme.CurrentRevision;
            theme.dialogSpeakerColor = new Color32(0xF2, 0xD7, 0x8C, 0xFF);
            Assert.IsEmpty(theme.Upgrade());
            Assert.AreEqual(((Color)new Color32(0xF2, 0xD7, 0x8C, 0xFF)).g, theme.dialogSpeakerColor.g, 1e-3f);
        }
        finally
        {
            Object.DestroyImmediate(theme);
        }
    }

    [Test]
    public void NewTheme_HasAllLevelsWithoutFonts()
    {
        var theme = ScriptableObject.CreateInstance<InventoryTheme>();
        try
        {
            foreach (TextTier tier in new[] { TextTier.Title, TextTier.Heading, TextTier.Body, TextTier.Caption })
            {
                Assert.IsNotNull(theme.Style(tier));
                Assert.IsFalse(theme.Style(tier).HasFont, "old look until Setup Fonts ran");
            }
            Assert.IsTrue(theme.Style(TextTier.Title).uppercase);
            Assert.IsFalse(theme.Style(TextTier.Body).uppercase);
        }
        finally
        {
            Object.DestroyImmediate(theme);
        }
    }
}
