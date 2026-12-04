using System;
using System.Collections.Generic;
using System.Text;

// Character set of the UI fonts and the check which characters the fonts (with fallbacks) cannot show.
// Pure so Riff → Setup Fonts and its tests share it.
public static class FontCharset
{
    public const string Extra = "ÄÖÜäöüß„“‚‘–—…·×°%";

    // Printable ASCII + the German/typographic characters every UI font asset bakes in.
    public static string Baked
    {
        get
        {
            var builder = new StringBuilder(95 + Extra.Length);
            for (char c = ' '; c <= '~'; c++) builder.Append(c);
            return Union(builder.ToString(), Extra);
        }
    }

    // Distinct characters of a, then the ones of b that a lacks; order kept, so the result is stable.
    public static string Union(string a, string b)
    {
        var seen = new HashSet<char>();
        var builder = new StringBuilder();
        Add(a);
        Add(b);
        return builder.ToString();

        void Add(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (char c in text)
                if (seen.Add(c)) builder.Append(c);
        }
    }

    // required − available: every required character the font cannot show, once, in order; whitespace and
    // control characters never count as missing (TMP draws no glyph for them).
    public static string Missing(string required, Func<char, bool> isAvailable)
    {
        if (string.IsNullOrEmpty(required)) return string.Empty;
        var seen = new HashSet<char>();
        var builder = new StringBuilder();
        foreach (char c in required)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c) || char.IsSurrogate(c) || !seen.Add(c)) continue;
            if (isAvailable == null || !isAvailable(c)) builder.Append(c);
        }
        return builder.ToString();
    }

    // Non-ASCII characters inside C# string and char literals ("…", '…'; verbatim and interpolated strings too).
    // Comments are skipped: an arrow in a comment is no UI text.
    public static string NonAsciiInLiterals(string source)
    {
        if (string.IsNullOrEmpty(source)) return string.Empty;
        var seen = new HashSet<char>();
        var builder = new StringBuilder();
        int i = 0;
        while (i < source.Length)
        {
            char c = source[i];
            if (c == '/' && i + 1 < source.Length && source[i + 1] == '/')
            {
                while (i < source.Length && source[i] != '\n') i++;
            }
            else if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
            {
                int end = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? source.Length : end + 2;
            }
            else if (c == '"' || c == '\'')
            {
                bool verbatim = i > 0 && (source[i - 1] == '@' || (i > 1 && source[i - 1] == '$' && source[i - 2] == '@')
                                          || (i > 1 && source[i - 1] == '@' && source[i - 2] == '$'));
                i++;
                while (i < source.Length)
                {
                    char d = source[i];
                    if (!verbatim && d == '\\') { i += 2; continue; }
                    if (d == c)
                    {
                        if (verbatim && c == '"' && i + 1 < source.Length && source[i + 1] == '"') { i += 2; continue; }
                        break;
                    }
                    if (d == '\n' && !verbatim) break;
                    if (d > '~' && !char.IsSurrogate(d) && seen.Add(d)) builder.Append(d);
                    i++;
                }
                i++;
            }
            else i++;
        }
        return builder.ToString();
    }

    public static string Describe(string characters)
    {
        if (string.IsNullOrEmpty(characters)) return string.Empty;
        var parts = new List<string>(characters.Length);
        foreach (char c in characters) parts.Add($"'{c}' U+{(int)c:X4}");
        return string.Join(", ", parts);
    }
}
