using UnityEngine;
using UnityEngine.UI;

// Vertical ScrollRect with a top-anchored content rect and a brass scrollbar (used by the inventory pages and the
// crafting window); the caller adds the content's layout.
internal static class EditorScrollView
{
    // padding = (left, top, right, bottom)
    public static (ScrollRect scroll, RectTransform content) Create(RectTransform parent, InventoryTheme theme, Vector2 anchorMin, Vector2 anchorMax, Vector4 padding)
    {
        RectTransform scrollRect = CreateRect("ScrollView", parent, anchorMin, anchorMax, padding);
        RectTransform viewport = CreateRect("Viewport", scrollRect, Vector2.zero, Vector2.one, new Vector4(0f, 0f, 14f, 0f));
        // Transparent but raycastable, so the mouse wheel reaches the ScrollRect anywhere over the list.
        AddImage(viewport.gameObject, null, new Color(0f, 0f, 0f, 0f), Image.Type.Simple).raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();

        var contentObject = new GameObject("Content", typeof(RectTransform));
        contentObject.transform.SetParent(viewport, false);
        var content = (RectTransform)contentObject.transform;
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;

        Scrollbar scrollbar = CreateScrollbar(scrollRect, theme);
        var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return (scroll, content);
    }

    private static Scrollbar CreateScrollbar(RectTransform scrollView, InventoryTheme theme)
    {
        RectTransform barRect = CreateRect("Scrollbar", scrollView, new Vector2(1f, 0f), new Vector2(1f, 1f), Vector4.zero);
        barRect.offsetMin = new Vector2(-6f, 0f);
        barRect.offsetMax = Vector2.zero;
        AddImage(barRect.gameObject, theme.card9, theme.track, Image.Type.Sliced).raycastTarget = true;

        RectTransform slidingArea = CreateRect("SlidingArea", barRect, Vector2.zero, Vector2.one, Vector4.zero);
        RectTransform handleRect = CreateRect("Handle", slidingArea, Vector2.zero, Vector2.one, Vector4.zero);
        Image handle = AddImage(handleRect.gameObject, theme.card9, theme.brass, Image.Type.Sliced);
        handle.raycastTarget = true;

        var scrollbar = barRect.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = handleRect;
        scrollbar.targetGraphic = handle;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        return scrollbar;
    }

    private static RectTransform CreateRect(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector4 padding)
    {
        var rectObject = new GameObject(name, typeof(RectTransform));
        rectObject.transform.SetParent(parent, false);
        var rect = (RectTransform)rectObject.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = new Vector2(padding.x, padding.w);
        rect.offsetMax = new Vector2(-padding.z, -padding.y);
        return rect;
    }

    private static Image AddImage(GameObject target, Sprite sprite, Color color, Image.Type type)
    {
        var image = target.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null ? type : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
}
