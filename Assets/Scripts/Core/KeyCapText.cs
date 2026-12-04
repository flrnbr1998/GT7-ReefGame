using System;
using System.Collections.Generic;

// How a key hint's key text becomes key caps: "/" separates alternatives ("Q / E" → Q, E), a group of single
// characters is one cap each ("W A S D" → W, A, S, D), anything else stays one cap ("Leertaste", "Shift + Q").
// Arrow keys are drawn as a rotated triangle glyph because the UI fonts may lack the arrow characters.
public static class KeyCapText
{
    public static List<string> Split(string keys)
    {
        var caps = new List<string>();
        if (string.IsNullOrWhiteSpace(keys)) return caps;

        foreach (string rawPart in keys.Split('/'))
        {
            string part = rawPart.Trim();
            if (part.Length == 0) continue;
            string[] tokens = part.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 1 && AllSingleCharacters(tokens)) caps.AddRange(tokens);
            else caps.Add(part);
        }
        return caps;
    }

    // Degrees to rotate an upward-pointing triangle for an arrow key cap; false for every other cap.
    public static bool TryGetArrowAngle(string cap, out float angle)
    {
        switch (cap)
        {
            case "↑": angle = 0f; return true;
            case "←": angle = 90f; return true;
            case "↓": angle = 180f; return true;
            case "→": angle = -90f; return true;
            default: angle = 0f; return false;
        }
    }

    // Plain-ASCII stand-in for an arrow cap when the triangle sprite is missing.
    public static string AsciiArrow(float angle)
    {
        if (Math.Abs(angle) < 1f) return "^";
        if (Math.Abs(angle - 180f) < 1f) return "v";
        return angle > 0f ? "<" : ">";
    }

    private static bool AllSingleCharacters(string[] tokens)
    {
        foreach (string token in tokens)
            if (token.Length != 1) return false;
        return true;
    }
}
