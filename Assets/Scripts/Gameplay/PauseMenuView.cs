using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Passive view of the pause menu, built at runtime (no scene setup step): dimmed screen, a panel in the
// inventory's deep-sea colours, the buttons, two mouse settings and a status line.
public class PauseMenuView : MonoBehaviour
{
    private const int SortingOrder = 500;
    private const float PanelWidth = 380f;
    private const float ButtonHeight = 52f;
    private const float Spacing = 12f;

    private const int ButtonCount = 6;

    private Button _menuButton;
    private TMP_Text _status;
    private TMP_Text _sensitivityLabel;
    private TMP_Text _invertLabel;

    public static PauseMenuView Create(Action resume, Action save, Action sensitivity, Action invertY, Action mainMenu,
                                       Action quit)
    {
        var root = new GameObject("PauseMenu", typeof(RectTransform));
        var view = root.AddComponent<PauseMenuView>();
        view.Build(resume, save, sensitivity, invertY, mainMenu, quit);
        root.SetActive(false);
        return view;
    }

    public void Show(bool canReturnToMainMenu)
    {
        _menuButton.interactable = canReturnToMainMenu;
        _status.text = canReturnToMainMenu ? string.Empty : "Hauptmenü fehlt in den Build Settings.";
        gameObject.SetActive(true);
    }

    public void Hide() => gameObject.SetActive(false);

    public void SetStatus(string text) => _status.text = text;

    public void SetMouseSettings(string sensitivity, string invertY)
    {
        _sensitivityLabel.text = sensitivity;
        _invertLabel.text = invertY;
    }

    private void Build(Action resume, Action save, Action sensitivity, Action invertY, Action mainMenu, Action quit)
    {
        InventoryTheme theme = InventoryTheme.OrDefault(null);
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        EnsureEventSystem();

        Image shade = AddImage(transform, "Shade", theme.worldShade);
        Stretch(shade.rectTransform);

        Image panel = AddImage(transform, "Panel", theme.deepTop);
        RectTransform panelRect = panel.rectTransform;
        panelRect.sizeDelta = new Vector2(PanelWidth, ButtonCount * (ButtonHeight + Spacing) + 150f);
        var outline = panel.gameObject.AddComponent<Outline>();
        outline.effectColor = theme.brass;
        outline.effectDistance = new Vector2(2f, -2f);

        TMP_Text title = AddText(panelRect, "Title", "PAUSE", TextTier.Title, 40f, theme.text, FontStyles.Bold, theme);
        ThemeText.Shadow(title, theme.dialogShadowColor);
        Place(title.rectTransform, -24f, 56f);

        float y = -96f;
        AddButton(panelRect, "Weiterspielen", resume, theme, ref y);
        AddButton(panelRect, "Speichern", save, theme, ref y);
        _sensitivityLabel = AddButton(panelRect, "Maus", sensitivity, theme, ref y).GetComponentInChildren<TMP_Text>();
        _invertLabel = AddButton(panelRect, "Maus Y", invertY, theme, ref y).GetComponentInChildren<TMP_Text>();
        _menuButton = AddButton(panelRect, "Hauptmenü", mainMenu, theme, ref y);
        AddButton(panelRect, "Beenden", quit, theme, ref y);

        _status = AddText(panelRect, "Status", string.Empty, TextTier.Caption, 18f, theme.textMuted, FontStyles.Italic, theme);
        Place(_status.rectTransform, y - 4f, 30f);
    }

    private static Button AddButton(RectTransform parent, string label, Action onClick, InventoryTheme theme, ref float y)
    {
        Image background = AddImage(parent, label, theme.card);
        background.color = new Color(theme.progress.r, theme.progress.g, theme.progress.b, 0.18f);
        Place(background.rectTransform, y, ButtonHeight, PanelWidth - 60f);
        var button = background.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1.6f, 1.6f, 1.6f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        button.colors = colors;
        button.onClick.AddListener(() => onClick?.Invoke());

        TMP_Text text = AddText(background.rectTransform, "Label", label, TextTier.Heading, 24f, theme.text, FontStyles.Normal, theme);
        Stretch(text.rectTransform);
        y -= ButtonHeight + Spacing;
        return button;
    }

    private static Image AddImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static TMP_Text AddText(Transform parent, string name, string text, TextTier tier, float size, Color color,
                                    FontStyles style, InventoryTheme theme)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var label = go.AddComponent<TextMeshProUGUI>();
        label.text = text;
        ThemeText.Apply(label, tier, size, color, style, 0f, theme);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    // Horizontally centred in the parent, top edge at y (negative = down from the top).
    private static void Place(RectTransform rect, float y, float height, float width = PanelWidth)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindObjectOfType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }
}
