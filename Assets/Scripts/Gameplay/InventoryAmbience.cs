using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Subtle life in the inventory dock: a drifting caustics overlay and a few bubbles rising along the edges.
// Runs on unscaled time (the end screen pauses the game) and only while the panel is open.
public class InventoryAmbience : MonoBehaviour
{
    [SerializeField] private RawImage _caustics;
    [SerializeField] private RectTransform _bubbleArea;
    [SerializeField] private InventoryTheme _theme;
    [Tooltip("Bubbles rise within this distance from the left and right edge of the bubble area.")]
    [SerializeField] private float _edgeBand = 26f;

    private sealed class Bubble
    {
        public Image image;
        public float speed;
        public float wobblePhase;
        public float baseX;
        public bool alive;
    }

    private readonly List<Bubble> _bubbles = new List<Bubble>();
    private bool _playing;
    private float _nextSpawnIn;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private void Awake()
    {
        if (_caustics != null)
        {
            _caustics.texture = Theme.caustics;
            _caustics.color = new Color(1f, 1f, 1f, Theme.causticsAlpha);
        }
        SetPlaying(false);
    }

    public void SetPlaying(bool playing)
    {
        _playing = playing;
        if (_caustics != null) _caustics.enabled = playing && Theme.causticsEnabled && Theme.caustics != null;
        if (playing) return;

        foreach (Bubble bubble in _bubbles)
        {
            bubble.alive = false;
            bubble.image.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (!_playing) return;
        float dt = Time.unscaledDeltaTime;
        if (_caustics != null && _caustics.enabled) ScrollCaustics(dt);
        if (_bubbleArea != null && Theme.bubblesEnabled && Theme.bubble != null) UpdateBubbles(dt);
    }

    // UV size follows the on-screen size so the tiles never stretch with the dock's aspect.
    private void ScrollCaustics(float dt)
    {
        Rect uv = _caustics.uvRect;
        Vector2 size = _caustics.rectTransform.rect.size / Mathf.Max(Theme.causticsTileSize, 1f);
        Vector2 offset = uv.position + Theme.causticsSpeed * dt;
        offset.x = Mathf.Repeat(offset.x, 1f);
        offset.y = Mathf.Repeat(offset.y, 1f);
        _caustics.uvRect = new Rect(offset, size);
    }

    private void UpdateBubbles(float dt)
    {
        Rect area = _bubbleArea.rect;
        _nextSpawnIn -= dt;
        if (_nextSpawnIn <= 0f)
        {
            Spawn(area);
            _nextSpawnIn = Random.Range(Theme.bubbleSpawnInterval.x, Theme.bubbleSpawnInterval.y);
        }

        foreach (Bubble bubble in _bubbles)
        {
            if (!bubble.alive) continue;
            RectTransform rect = bubble.image.rectTransform;
            Vector2 position = rect.anchoredPosition;
            position.y += bubble.speed * dt;
            bubble.wobblePhase += dt * 2.2f;
            position.x = bubble.baseX + Mathf.Sin(bubble.wobblePhase) * 4f;
            rect.anchoredPosition = position;

            float height = Mathf.InverseLerp(area.yMin, area.yMax, position.y);
            float fade = Mathf.Clamp01(height / 0.08f) * Mathf.Clamp01((1f - height) / 0.25f);
            bubble.image.color = new Color(1f, 1f, 1f, Theme.bubbleAlpha * fade);

            if (position.y <= area.yMax) continue;
            bubble.alive = false;
            bubble.image.gameObject.SetActive(false);
        }
    }

    private void Spawn(Rect area)
    {
        Bubble bubble = FreeBubble();
        if (bubble == null) return;

        bool left = Random.value < 0.5f;
        float band = Random.Range(4f, _edgeBand);
        bubble.baseX = left ? area.xMin + band : area.xMax - band;
        bubble.speed = Random.Range(Theme.bubbleRiseSpeed.x, Theme.bubbleRiseSpeed.y);
        bubble.wobblePhase = Random.Range(0f, Mathf.PI * 2f);
        bubble.alive = true;

        float size = Random.Range(Theme.bubbleSize.x, Theme.bubbleSize.y);
        RectTransform rect = bubble.image.rectTransform;
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = new Vector2(bubble.baseX, area.yMin);
        bubble.image.color = new Color(1f, 1f, 1f, 0f);
        bubble.image.gameObject.SetActive(true);
    }

    // Pooled: at most Theme.maxBubbles images ever exist; spawning is skipped while all are in flight.
    private Bubble FreeBubble()
    {
        foreach (Bubble bubble in _bubbles)
            if (!bubble.alive) return bubble;
        if (_bubbles.Count >= Theme.maxBubbles) return null;

        var bubbleObject = new GameObject($"Bubble_{_bubbles.Count}", typeof(RectTransform));
        bubbleObject.transform.SetParent(_bubbleArea, false);
        var image = bubbleObject.AddComponent<Image>();
        image.sprite = Theme.bubble;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        // Centre anchor so anchoredPosition lives in the same space as _bubbleArea.rect.
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        var created = new Bubble { image = image };
        _bubbles.Add(created);
        return created;
    }
}
