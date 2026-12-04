using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive view: the legend on the parchment. Fixed entries (player, quest giver, animals) are plain
// symbols built by the setup; switchable layers are buttons that report clicks and show Ein/Aus.
public class ReefMapLegend : MonoBehaviour
{
    [Serializable]
    public class LayerEntry
    {
        public MapLayer layer;
        public Button button;
        public TMP_Text stateLabel;
        public CanvasGroup symbolGroup;
    }

    [SerializeField] private LayerEntry[] _layers;
    [SerializeField, Range(0f, 1f)] private float _hiddenAlpha = 0.35f;

    public event Action<MapLayer> OnLayerClicked;

    private void Awake()
    {
        if (_layers == null) return;
        foreach (LayerEntry entry in _layers)
        {
            if (entry.button == null) continue;
            MapLayer layer = entry.layer;
            entry.button.onClick.AddListener(() => OnLayerClicked?.Invoke(layer));
        }
    }

    private void OnDestroy()
    {
        if (_layers == null) return;
        foreach (LayerEntry entry in _layers)
            if (entry.button != null) entry.button.onClick.RemoveAllListeners();
    }

    public void SetLayerVisible(MapLayer layer, bool visible)
    {
        if (_layers == null) return;
        foreach (LayerEntry entry in _layers)
        {
            if (entry.layer != layer) continue;
            if (entry.stateLabel != null) entry.stateLabel.text = visible ? "Ein" : "Aus";
            if (entry.symbolGroup != null) entry.symbolGroup.alpha = visible ? 1f : _hiddenAlpha;
        }
    }
}
