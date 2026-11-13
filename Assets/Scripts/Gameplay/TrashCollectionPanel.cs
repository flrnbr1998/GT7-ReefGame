using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

public class TrashCollectionPanel : MonoBehaviour
{
    [SerializeField] private Transform _entryParent;
    [SerializeField] private Font _font;
    [SerializeField] private int _fontSize = 24;
    [SerializeField] private float _iconSize = 56f;
    [SerializeField] private float _punchScale = 1.3f;
    [SerializeField] private float _punchDuration = 0.2f;

    [Inject] private ITrashCollectionService _collection;
    [Inject] private TrashCatalog _catalog;

    private const float EmptyAlpha = 0.3f;

    private class EntryView
    {
        public Image icon;
        public Text label;
        public Coroutine punch;
    }

    private readonly Dictionary<string, EntryView> _views = new Dictionary<string, EntryView>();

    private void Start()
    {
        if (_collection == null || _catalog == null || _catalog.entries == null)
        {
            Debug.LogWarning("[TrashCollectionPanel] Not injected or no TrashCatalog assigned in GameLifetimeScope — panel disabled.");
            gameObject.SetActive(false);
            return;
        }

        if (_entryParent == null) _entryParent = transform;
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        foreach (TrashCatalog.Entry entry in _catalog.entries)
        {
            if (string.IsNullOrEmpty(entry.trashId) || _views.ContainsKey(entry.trashId)) continue;
            EntryView view = BuildView(entry);
            _views.Add(entry.trashId, view);
            Show(view, _collection.GetCount(entry.trashId));
        }

        _collection.OnTrashCountChanged += HandleTrashCountChanged;
    }

    private void OnDestroy()
    {
        if (_collection != null) _collection.OnTrashCountChanged -= HandleTrashCountChanged;
    }

    private void HandleTrashCountChanged(string trashId, int count)
    {
        if (!_views.TryGetValue(trashId, out EntryView view)) return;

        Show(view, count);
        if (count == 0) return;

        if (view.punch != null) StopCoroutine(view.punch);
        view.punch = StartCoroutine(Punch(view));
    }

    private static void Show(EntryView view, int count)
    {
        view.label.text = $"× {count}";
        Color color = view.icon.color;
        color.a = count > 0 ? 1f : EmptyAlpha;
        view.icon.color = color;
    }

    private IEnumerator Punch(EntryView view)
    {
        Transform icon = view.icon.transform;
        for (float t = 0f; t < _punchDuration; t += Time.unscaledDeltaTime)
        {
            icon.localScale = Vector3.one * Mathf.Lerp(_punchScale, 1f, t / _punchDuration);
            yield return null;
        }
        icon.localScale = Vector3.one;
        view.punch = null;
    }

    private EntryView BuildView(TrashCatalog.Entry entry)
    {
        var row = new GameObject($"Entry_{entry.trashId}", typeof(RectTransform));
        row.transform.SetParent(_entryParent, false);
        var layout = row.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 6f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        var iconObject = new GameObject("Icon", typeof(RectTransform));
        iconObject.transform.SetParent(row.transform, false);
        var icon = iconObject.AddComponent<Image>();
        icon.sprite = entry.icon;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        var iconLayout = iconObject.AddComponent<LayoutElement>();
        iconLayout.preferredWidth = _iconSize;
        iconLayout.preferredHeight = _iconSize;

        var labelObject = new GameObject("Count", typeof(RectTransform));
        labelObject.transform.SetParent(row.transform, false);
        var label = labelObject.AddComponent<Text>();
        label.font = _font;
        label.fontSize = _fontSize;
        label.color = Color.white;
        label.alignment = TextAnchor.MiddleLeft;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.raycastTarget = false;

        return new EntryView { icon = icon, label = label };
    }
}
