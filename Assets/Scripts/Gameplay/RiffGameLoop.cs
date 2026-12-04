using System.Collections;
using UnityEngine;
using VContainer;

public class RiffGameLoop : MonoBehaviour
{
    [SerializeField] private WellnessConfig config;

    [Inject] private IWellnessService _wellness;
    [Inject] private ICoralSpawnService _corals;
    [Inject] private ICoralRegistry _coralRegistry;
    [Inject] private ITrashSpawnService _trash;
    [Inject] private IAudioService _audio;
    [Inject] private IColorEffectService _colorEffect;
    [Inject] private IHabitatService _habitats;

    private float _trashTimer;
    private bool _bleaching;
    private bool _recoloring;
    // Corals or lying trash changed (planted, collected, decomposed, spawned): recalculated once per frame.
    private bool _scoreDirty = true;

    // Corals no longer grow on their own (Prompt 10): the reef only gains corals the player plants.
    private float TrashInterval => config.spawnTrashBase - _wellness.Score;

    private void Start()
    {
        if (config == null)
        {
            Debug.LogError("[RiffGameLoop] WellnessConfig not assigned — drag Assets/Settings/WellnessConfig.asset into the Config field.", this);
            return;
        }
        if (_wellness == null)
        {
            Debug.LogError("[RiffGameLoop] IWellnessService not injected — VContainer failed to build. Run ReefGame > Setup Phase 1 Scene to add missing components, then restart Play Mode.", this);
            return;
        }
        _wellness.OnScoreChanged += OnScoreChanged;
        TrashPickupHandler.OnActiveChanged += MarkScoreDirty;
        if (_coralRegistry != null) _coralRegistry.OnCoralsChanged += MarkScoreDirty;
        if (_habitats != null) _habitats.OnWellnessBonusChanged += MarkBonusDirty;
        StartCoroutine(FactLoop());
    }

    private void OnDestroy()
    {
        TrashPickupHandler.OnActiveChanged -= MarkScoreDirty;
        if (_coralRegistry != null) _coralRegistry.OnCoralsChanged -= MarkScoreDirty;
        if (_habitats != null) _habitats.OnWellnessBonusChanged -= MarkBonusDirty;
        if (_wellness != null) _wellness.OnScoreChanged -= OnScoreChanged;
    }

    private void MarkScoreDirty() => _scoreDirty = true;

    private void MarkBonusDirty(float bonus) => _scoreDirty = true;

    private void Update()
    {
        if (config == null || _wellness == null) return;
        _trashTimer += Time.deltaTime;

        if (_trashTimer >= TrashInterval)
        {
            _trashTimer = 0f;
            _trash.SpawnTrash();
        }

        // The one place the score is recalculated; decor reaches it only through the capped habitat bonus.
        if (_scoreDirty)
        {
            _scoreDirty = false;
            _wellness.Recalculate(_corals.GetScore(), _trash.GetScore(), _habitats != null ? _habitats.WellnessBonus : 0f);
        }
    }

    private void OnScoreChanged(float score)
    {
        UpdateMusic(score);

        if (score < config.bleachThreshold && !_bleaching)
        {
            _bleaching = true;
            _recoloring = false;
            _colorEffect.TriggerBleach();
        }
        else if (score >= config.bleachThreshold && _bleaching)
        {
            _bleaching = false;
            _colorEffect.StopEffect();
        }

        if (score > config.recolorThreshold && !_recoloring)
        {
            _recoloring = true;
            _bleaching = false;
            _colorEffect.TriggerRecolor();
        }
        else if (score <= config.recolorThreshold && _recoloring)
        {
            _recoloring = false;
            _colorEffect.StopEffect();
        }
    }

    private void UpdateMusic(float score)
    {
        _audio.SetAmbienceParameter("Toxic", score / 20f);

        string label = score switch
        {
            > 1.9f              => "Value A",
            >= 1.8f             => "Value B",
            >= 1.7f             => "Value C",
            >= 1.6f             => "Value D",
            >= 1.5f             => "Value E",
            >= 1.4f             => "Value F",
            >= 1.3f             => "Value G",
            >= 1.2f             => "Value H",
            >= 1.1f             => "Value I",
            _                   => "Value J",
        };
        _audio.SetMusicParameter("MusicToxic", label);
    }

    private IEnumerator FactLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(60f);
            _audio.PlayFact(0);
        }
    }
}
