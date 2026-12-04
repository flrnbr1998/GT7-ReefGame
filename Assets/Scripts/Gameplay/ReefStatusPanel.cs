using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ReefStatusPanel : MonoBehaviour
{
    [Serializable]
    public class AnimalSlot
    {
        public AnimalType animal;
        public Image icon;
        public TMP_Text label;
        public TMP_Text status;
    }

    [SerializeField] private Slider _wellnessSlider;
    [SerializeField] private Image _wellnessFill;
    [SerializeField] private TMP_Text _wellnessValueLabel;
    [SerializeField] private TMP_Text _reefStateLabel;
    [SerializeField] private AnimalSlot[] _animalSlots;
    [SerializeField] private InventoryTheme _theme;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private const float BleachThreshold = 0.8f;

    private bool _initialized;

    private void Awake() => EnsureInitialized();

    // The reef page starts inactive, so Awake may run long after the presenter's first updates —
    // initialising lazily keeps it from resetting animals that already returned.
    private void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        if (_wellnessSlider != null)
        {
            _wellnessSlider.minValue = 0f;
            _wellnessSlider.maxValue = 2f;
            _wellnessSlider.interactable = false;
        }

        if (_animalSlots == null) return;
        foreach (AnimalSlot slot in _animalSlots)
            ApplyAnimalState(slot, false);
    }

    public void SetWellness(float score)
    {
        EnsureInitialized();
        if (_wellnessSlider != null) _wellnessSlider.value = score;
        if (_wellnessFill != null) _wellnessFill.color = score < BleachThreshold ? Theme.bleached : Theme.progress;
        if (_wellnessValueLabel != null) _wellnessValueLabel.text = score.ToString("0.00");
    }

    public void SetReefState(ReefState state)
    {
        EnsureInitialized();
        if (_reefStateLabel == null) return;

        _reefStateLabel.text = ReefStateLabels.Name(state);
        _reefStateLabel.color = state switch
        {
            ReefState.Restored   => Theme.accent,
            ReefState.Recovering => Theme.progress,
            _                    => Theme.inactive,
        };
    }

    public void SetAnimalActive(AnimalType animal, bool active)
    {
        EnsureInitialized();
        if (_animalSlots == null) return;
        foreach (AnimalSlot slot in _animalSlots)
            if (slot.animal == animal) ApplyAnimalState(slot, active);
    }

    private void ApplyAnimalState(AnimalSlot slot, bool active)
    {
        Color inactive = Theme.inactive;
        if (slot.icon != null) slot.icon.color = active ? Color.white : new Color(inactive.r, inactive.g, inactive.b, 0.35f);
        if (slot.label != null) slot.label.color = active ? Theme.text : inactive;
        if (slot.status == null) return;
        slot.status.text = active ? "Im Riff" : "Noch nicht zurück";
        slot.status.color = active ? Theme.progress : inactive;
    }
}
