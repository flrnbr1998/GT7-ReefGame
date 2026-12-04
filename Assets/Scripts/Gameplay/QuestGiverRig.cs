using TMPro;
using UnityEngine;

// Shared scene parts of everything that talks to the player (QuestNpcHandler, AnimalQuestGiver): the dialog camera's
// look target, the world-space label and the floating "!". Used at runtime as fallback and by the editor menus,
// which build them once with the right scale.
public static class QuestGiverRig
{
    public const string LookTargetName = "DialogLookTarget";
    public const string LabelName = "QuestLabel";
    public const string CourierLabelName = "CourierLabel";
    public const string AlertName = "QuestAlert";

    // Head / eye height: the visual bounds centre, 40 % of the way up to the top.
    public static Transform FindOrBuildLookTarget(Transform root)
    {
        Transform existing = root.Find(LookTargetName);
        if (existing != null) return existing;

        var target = new GameObject(LookTargetName).transform;
        target.SetParent(root, false);
        if (DialogShotMath.TryGetVisualBounds(root, out Bounds bounds))
            target.position = new Vector3(bounds.center.x, Mathf.Lerp(bounds.center.y, bounds.max.y, 0.4f), bounds.center.z);
        return target;
    }

    // Placed above the visual bounds; the scale of the animal is undone so the text has the same size on every prefab.
    public static TMP_Text BuildLabel(Transform root, float clearance = 0.6f, TMP_FontAsset font = null,
                                      string name = LabelName)
    {
        var labelObject = new GameObject(name);
        labelObject.transform.SetParent(root, false);
        PlaceAbove(root, labelObject.transform, clearance);

        var text = labelObject.AddComponent<TextMeshPro>();
        if (font != null) text.font = font;
        text.alignment = TextAlignmentOptions.Center;
        ThemeText.Apply(text, TextTier.Body, 3f, text.color);
        text.rectTransform.sizeDelta = new Vector2(8f, 3f);
        return text;
    }

    // The quest giver "!" of the map (ReefMap_QuestGiver.png) as a billboard; without the sprite a large "!".
    public static Transform BuildAlert(Transform root, Sprite icon, Color fallbackColor, float clearance = 1.4f,
                                       float size = 0.9f, TMP_FontAsset font = null)
    {
        var alertObject = new GameObject(AlertName);
        alertObject.transform.SetParent(root, false);
        PlaceAbove(root, alertObject.transform, clearance);

        if (icon != null)
        {
            var sprite = alertObject.AddComponent<SpriteRenderer>();
            sprite.sprite = icon;
            float extent = Mathf.Max(icon.bounds.size.x, icon.bounds.size.y);
            alertObject.transform.localScale *= size / Mathf.Max(extent, 1e-3f);
        }
        else
        {
            var text = alertObject.AddComponent<TextMeshPro>();
            if (font != null) text.font = font;
            text.text = "!";
            text.alignment = TextAlignmentOptions.Center;
            ThemeText.Apply(text, TextTier.Heading, 8f * size, fallbackColor, FontStyles.Bold);
            text.rectTransform.sizeDelta = new Vector2(2f, 2f);
        }
        return alertObject.transform;
    }

    public static void FaceCamera(Transform billboard)
    {
        Camera cam = PS_TiltFive.Core.CameraHelper.Main;
        if (cam == null || billboard == null) return;
        Vector3 away = billboard.position - cam.transform.position;
        if (away.sqrMagnitude > 1e-6f) billboard.rotation = Quaternion.LookRotation(away);
    }

    public static float VisualRadius(Transform root, float fallback)
    {
        if (!DialogShotMath.TryGetVisualBounds(root, out Bounds bounds)) return fallback;
        return Mathf.Min(bounds.extents.magnitude, QuestCourierConfig.MaxCourierSize);
    }

    private static void PlaceAbove(Transform root, Transform child, float clearance)
    {
        float top = root.position.y + clearance;
        if (DialogShotMath.TryGetVisualBounds(root, out Bounds bounds)) top = bounds.max.y + clearance;
        child.position = new Vector3(root.position.x, top, root.position.z);
        child.localScale = Vector3.one / MaxScale(root);
    }

    private static float MaxScale(Transform transform)
    {
        Vector3 scale = transform.lossyScale;
        return Mathf.Max(1e-4f, Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z))));
    }
}
