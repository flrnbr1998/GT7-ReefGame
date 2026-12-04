using UnityEngine;

// How the crafting window fits the screen: the list is the only part that shrinks and scrolls.
public static class TradeWindowFit
{
    public static float ListHeight(float contentHeight, float availableHeight, float chromeHeight, float maxFraction, float minListHeight)
    {
        float content = Safe(contentHeight);
        float limit = Mathf.Max(Safe(minListHeight), Safe(availableHeight) * Safe(maxFraction) - Safe(chromeHeight));
        return Mathf.Clamp(content, 0f, limit);
    }

    public static float WindowWidth(float preferredWidth, float availableWidth, float maxFraction)
        => Mathf.Max(0f, Mathf.Min(Safe(preferredWidth), Safe(availableWidth) * Safe(maxFraction)));

    // Offsets count from the top of the content (0 = top, max = contentHeight − viewportHeight).
    public static float ScrollToShow(float scrollOffset, float rowTop, float rowHeight, float viewportHeight, float contentHeight)
    {
        float max = Mathf.Max(0f, Safe(contentHeight) - Safe(viewportHeight));
        if (max <= 0f) return 0f;

        float offset = Mathf.Clamp(Safe(scrollOffset), 0f, max);
        float top = Safe(rowTop);
        float height = Safe(rowHeight);
        float viewport = Safe(viewportHeight);
        if (top < offset) offset = top;
        else if (top + height > offset + viewport) offset = height > viewport ? top : top + height - viewport;
        return Mathf.Clamp(offset, 0f, max);
    }

    private static float Safe(float value) => float.IsNaN(value) || float.IsInfinity(value) || value < 0f ? 0f : value;
}
