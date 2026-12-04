using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

public class HUDController : MonoBehaviour, IHUDService
{
    [Header("Wellness")]
    [SerializeField] private Slider wellnessSlider;
    [SerializeField] private Text wellnessLabel;

    [Header("Notifications")]
    [Tooltip("Themed toast (Riff → Setup Notifications). Without it the legacy label below is the fallback.")]
    [SerializeField] private NotificationToast notificationToast;
    [SerializeField] private Text animalReturnLabel;
    [SerializeField] private float notificationSeconds = 3f;

    [Header("End Screen")]
    [Tooltip("Left over from the old end screen; the game has no end any more, the panel is only kept hidden.")]
    [SerializeField] private GameObject endScreenPanel;
    [SerializeField] private float savedHintSeconds = 1.5f;

    [Header("Inventory Panel")]
    [SerializeField] private CanvasGroup inventoryGroup;
    [SerializeField] private float fadeDuration = 0.2f;
    [SerializeField] private CharacterPanel characterPanel;
    [SerializeField] private PlayerStatsPanel playerStatsPanel;
    [SerializeField] private ReefStatusPanel reefStatusPanel;

    [Header("Reef Map")]
    [SerializeField] private ReefMapPanel reefMapPanel;
    [Tooltip("Pop-out sea chart with Notizen / Filter side bar (Riff → Setup Inventory Panel).")]
    [SerializeField] private ReefMapWindow reefMapWindow;
    [SerializeField] private Transform mapPlayer;
    [SerializeField] private Terrain mapTerrain;

    [Header("Collection")]
    [SerializeField] private CollectionPanel collectionPanel;

    [Header("Quest Log")]
    [SerializeField] private InventoryTabBar tabBar;
    [SerializeField] private QuestLogPanel questLogPanel;
    [SerializeField] private Sprite wellnessIcon;

    [Header("Look")]
    [SerializeField] private InventoryTheme theme;
    [SerializeField] private InventoryFooter footer;
    [SerializeField] private InventoryAmbience ambience;

    [Inject] private IWellnessService _wellness;
    [Inject] private IAnimalSpawnService _animals;
    [Inject] private ICoralRegistry _coralRegistry;
    [Inject] private IReefStateService _reefState;
    private CoralCatalog _coralCatalog;
    [Inject] private IQuestService _quests;
    [Inject] private ITrashCollectionService _trashCollection;
    [Inject] private ICoralCollectionService _coralCollection;
    [Inject] private ICoralUnlockService _unlocks;
    [Inject] private IInputService _input;
    [Inject] private IDialogService _dialogs;
    [Inject] private IReefZoneService _zones;
    [Inject] private ICoralSeedlingService _seedlings;
    [Inject] private IDecorCoralService _decor;
    [Inject] private IReefTradeService _trade;
    [Inject] private IObjectResolver _resolver;
    [Inject] private IPlayerProfile _profile;
    [Inject] private IPlayTimeService _playTime;
    [Inject] private IWorldMarkerSource _markerSource;
    [Inject] private IHabitatService _habitats;

    public bool IsVisible { get; private set; }
    public bool HoldsEscape => _mapWindow != null && _mapWindow.HoldsEscape;
    public event Action<bool> OnVisibilityChanged;

    private static readonly int CoralTypeCount = Enum.GetValues(typeof(CoralType)).Length;
    private static readonly int ReefStateCount = Enum.GetValues(typeof(ReefState)).Length;

    private readonly List<QuestLogItem> _questLogItems = new List<QuestLogItem>();
    private readonly List<QuestLogEntry> _activeQuestEntries = new List<QuestLogEntry>();
    private QuestObjectiveFormatter _questFormatter;
    private ReefMapPresenter _mapPresenter;
    private ReefMapWindowPresenter _mapWindow;
    private CollectionPresenter _collectionPresenter;
    private Coroutine _fade;
    private Coroutine _notification;
    private int _questsCompleted;
    private Text _savedLabel;
    private Coroutine _savedHint;
    private NotificationPresenter _notifications;

    private void Start()
    {
        if (notificationToast != null)
            _notifications = new NotificationPresenter(notificationToast, InventoryTheme.OrDefault(theme).notificationTiming);
        if (endScreenPanel != null) endScreenPanel.SetActive(false);
        if (animalReturnLabel != null) animalReturnLabel.gameObject.SetActive(false);

        SetInventoryAlpha(0f);

        _wellness.OnScoreChanged += HandleScoreChanged;
        _animals.OnAnimalSpawned += HandleAnimalSpawned;
        _animals.OnAnimalDespawned += HandleAnimalDespawned;
        _reefState.OnReefStateChanged += HandleReefStateChanged;
        _quests.OnQuestRegistered += HandleQuestRegistered;
        _quests.OnQuestStarted += HandleQuestStarted;
        _quests.OnQuestProgressChanged += HandleQuestProgressChanged;
        _quests.OnQuestCompleted += HandleQuestCompleted;
        _quests.OnQuestWithdrawn += HandleQuestWithdrawn;
        _trashCollection.OnTrashCountChanged += HandleTrashCountChanged;
        _unlocks.OnCoralUnlocked += HandleCoralUnlocked;
        _coralCollection.OnCoralCountChanged += HandleCoralCountChanged;
        _seedlings.OnSeedlingsChanged += HandleSeedlingsChanged;
        _decor.OnDecorCountChanged += HandleDecorCountChanged;
        _habitats.OnHabitatInhabited += HandleHabitatInhabited;
        _habitats.OnHabitatVacated += HandleHabitatChanged;
        _habitats.OnWellnessBonusChanged += HandleHabitatBonusChanged;
        if (tabBar != null) tabBar.OnTabClicked += ShowTab;
        if (footer != null) footer.OnCloseClicked += HandleCloseClicked;

        InitializeSubPanels();
    }

    private void OnDestroy()
    {
        if (_wellness == null) return;

        _wellness.OnScoreChanged -= HandleScoreChanged;
        _animals.OnAnimalSpawned -= HandleAnimalSpawned;
        _animals.OnAnimalDespawned -= HandleAnimalDespawned;
        _reefState.OnReefStateChanged -= HandleReefStateChanged;
        _quests.OnQuestRegistered -= HandleQuestRegistered;
        _quests.OnQuestStarted -= HandleQuestStarted;
        _quests.OnQuestProgressChanged -= HandleQuestProgressChanged;
        _quests.OnQuestCompleted -= HandleQuestCompleted;
        _quests.OnQuestWithdrawn -= HandleQuestWithdrawn;
        _trashCollection.OnTrashCountChanged -= HandleTrashCountChanged;
        _unlocks.OnCoralUnlocked -= HandleCoralUnlocked;
        _coralCollection.OnCoralCountChanged -= HandleCoralCountChanged;
        _seedlings.OnSeedlingsChanged -= HandleSeedlingsChanged;
        _decor.OnDecorCountChanged -= HandleDecorCountChanged;
        _habitats.OnHabitatInhabited -= HandleHabitatInhabited;
        _habitats.OnHabitatVacated -= HandleHabitatChanged;
        _habitats.OnWellnessBonusChanged -= HandleHabitatBonusChanged;
        if (tabBar != null) tabBar.OnTabClicked -= ShowTab;
        if (footer != null) footer.OnCloseClicked -= HandleCloseClicked;

        if (_mapWindow != null) _mapWindow.OnOpenChanged -= UpdatePageVisibility;
        _mapWindow?.Dispose();
        _mapPresenter?.Dispose();
        _collectionPresenter?.Dispose();
        if (IsVisible) _input.SetMovementEnabled(true);
    }

    private void Update()
    {
        bool inventoryToggle = CanToggleInventory() && _input.IsInventoryToggleTriggered();
        // The open map window takes V / Esc / Q / E for itself; the inventory gets what is left.
        ReefMapWindowStep step = _mapWindow != null
            ? _mapWindow.Tick(inventoryToggle)
            : new ReefMapWindowStep(inventoryToggle,
                _input.IsInventoryTabNextTriggered() ? 1 : _input.IsInventoryTabPreviousTriggered() ? -1 : 0);
        if (step.toggleInventory) Toggle();
        if (IsVisible && tabBar != null && step.inventoryTabStep != 0)
            ShowTab(step.inventoryTabStep > 0 ? tabBar.Next() : tabBar.Previous());
        if (IsVisible && footer != null) footer.SetSessionTime((float)_playTime.PlayTimeSeconds);
        _mapPresenter?.Tick();
        // Dialog and trade menu cover the screen: the toast waits and shows afterwards (see NotificationPresenter).
        _notifications?.Tick(Time.unscaledDeltaTime, _dialogs.IsActive || _trade.IsOpen);
    }

    // Opening needs free movement: dialogs and the trade menu lock it and release it one frame after closing,
    // so the Tab that closes the trade menu does not open the inventory in the same frame.
    private bool CanToggleInventory() =>
        !_dialogs.IsActive && !_trade.IsOpen && (IsVisible || _input.IsMovementEnabled);

    // ── IHUDService ───────────────────────────────────────────────────────────

    public void Toggle() => SetInventoryVisible(!IsVisible);

    public void ShowNotification(string message) => ShowNotification(message, NotificationKind.Info);

    public void ShowNotification(string message, NotificationKind kind)
    {
        if (_notifications != null)
        {
            _notifications.Enqueue(message, kind);
            return;
        }
        if (animalReturnLabel == null) return;
        if (_notification != null) StopCoroutine(_notification);
        _notification = StartCoroutine(ShowNotificationRoutine(message));
    }

    public void ShowSavedHint()
    {
        if (_notifications != null)
        {
            _notifications.ShowSaved();
            return;
        }
        Text label = SavedLabel();
        if (label == null) return;
        if (_savedHint != null) StopCoroutine(_savedHint);
        _savedHint = StartCoroutine(ShowSavedHintRoutine(label));
    }

    private IEnumerator ShowSavedHintRoutine(Text label)
    {
        label.gameObject.SetActive(true);
        yield return new WaitForSecondsRealtime(savedHintSeconds);
        label.gameObject.SetActive(false);
        _savedHint = null;
    }

    // A smaller copy of the notification label in the lower right corner, so both can show at once.
    private Text SavedLabel()
    {
        if (_savedLabel != null || animalReturnLabel == null) return _savedLabel;
        _savedLabel = Instantiate(animalReturnLabel, animalReturnLabel.transform.parent);
        _savedLabel.name = "SavedHint";
        _savedLabel.text = "Gespeichert";
        _savedLabel.fontSize = Mathf.Max(12, Mathf.RoundToInt(animalReturnLabel.fontSize * 0.6f));
        _savedLabel.alignment = TextAnchor.LowerRight;
        _savedLabel.raycastTarget = false;
        var rect = (RectTransform)_savedLabel.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-24f, 24f);
        rect.sizeDelta = new Vector2(260f, 40f);
        _savedLabel.gameObject.SetActive(false);
        return _savedLabel;
    }

    // ── Inventory ─────────────────────────────────────────────────────────────

    private void SetInventoryVisible(bool visible)
    {
        if (visible == IsVisible) return;

        IsVisible = visible;
        _input.SetMovementEnabled(!visible);
        if (!visible) _mapWindow?.Close();
        UpdatePageVisibility();
        if (visible) RefreshSubPanels();
        if (ambience != null) ambience.SetPlaying(visible);

        if (inventoryGroup != null)
        {
            inventoryGroup.interactable = visible;
            inventoryGroup.blocksRaycasts = visible;
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(FadeInventory(visible ? 1f : 0f));
        }

        OnVisibilityChanged?.Invoke(visible);
    }

    // Unscaled time so the panel still fades while the end screen has paused the game.
    private IEnumerator FadeInventory(float target)
    {
        float start = inventoryGroup.alpha;
        for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
        {
            inventoryGroup.alpha = Mathf.Lerp(start, target, t / fadeDuration);
            yield return null;
        }
        inventoryGroup.alpha = target;
        _fade = null;
    }

    private void SetInventoryAlpha(float alpha)
    {
        if (inventoryGroup == null) return;
        inventoryGroup.alpha = alpha;
        inventoryGroup.interactable = alpha > 0f;
        inventoryGroup.blocksRaycasts = alpha > 0f;
    }

    private void InitializeSubPanels()
    {
        _resolver.TryResolve(out TrashCatalog trashCatalog);
        _resolver.TryResolve(out CoralCatalog coralCatalog);
        _resolver.TryResolve(out DecorCoralCatalog decorCatalog);
        _resolver.TryResolve(out HabitatSpeciesCatalog speciesCatalog);
        _coralCatalog = coralCatalog;
        ShowCharacter();
        _questFormatter = new QuestObjectiveFormatter(trashCatalog, coralCatalog, wellnessIcon,
            InventoryTheme.OrDefault(theme).progress, _zones);

        if (playerStatsPanel != null && trashCatalog != null)
            playerStatsPanel.BuildTrashList(trashCatalog);
        if (playerStatsPanel != null && coralCatalog != null)
            playerStatsPanel.BuildSeedlingList(coralCatalog);
        if (playerStatsPanel != null && decorCatalog != null)
            playerStatsPanel.BuildDecorList(decorCatalog);
        if (playerStatsPanel != null)
            playerStatsPanel.BuildHabitatList(speciesCatalog);

        InitializeMap(speciesCatalog);
        if (collectionPanel != null)
            _collectionPresenter = new CollectionPresenter(collectionPanel, _trashCollection, _coralCollection,
                trashCatalog, coralCatalog, _decor, decorCatalog,
                _resolver != null && _resolver.TryResolve(out CoralEcologySettings ecology) ? ecology : null,
                _habitats, speciesCatalog);

        if (tabBar != null) tabBar.Show(InventoryTab.Overview);
        UpdatePageVisibility();
        RefreshSubPanels();
    }

    private void ShowTab(InventoryTab tab)
    {
        if (tabBar == null) return;
        tabBar.Show(tab);
        UpdatePageVisibility();
    }

    private void InitializeMap(HabitatSpeciesCatalog speciesCatalog)
    {
        if (reefMapPanel == null) return;

        if (mapPlayer == null)
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null) mapPlayer = tagged.transform;
        }
        if (mapTerrain == null) mapTerrain = Terrain.activeTerrain;

        _mapPresenter = new ReefMapPresenter(reefMapPanel, _quests, _animals, _coralRegistry, _zones, _input,
            _questFormatter, mapPlayer, ReefMapProjection.FromTerrain(mapTerrain), _markerSource, _habitats, speciesCatalog);

        if (reefMapWindow == null) return;
        _mapWindow = new ReefMapWindowPresenter(reefMapWindow, reefMapPanel, _mapPresenter, _input,
            () => IsVisible, () => IsPageShown(InventoryTab.Map));
        _mapWindow.OnOpenChanged += UpdatePageVisibility;
    }

    // Map markers and collection slots only update while their page is actually on screen; the map also
    // counts as shown while its pop-out window is open.
    private void UpdatePageVisibility()
    {
        _mapPresenter?.SetVisible(IsPageShown(InventoryTab.Map) || (_mapWindow != null && _mapWindow.IsOpen));
        _collectionPresenter?.SetVisible(IsPageShown(InventoryTab.Collection));
    }

    private bool IsPageShown(InventoryTab tab) => IsVisible && tabBar != null && tabBar.Current == tab;

    private void RefreshSubPanels()
    {
        HandleScoreChanged(_wellness.Score);
        ShowReefState(_reefState.CurrentState);
        RebuildQuestLog();

        if (playerStatsPanel == null) return;
        playerStatsPanel.SetCoralsPlanted(_coralCollection.TotalCount);
        playerStatsPanel.SetQuestsCompleted(_questsCompleted);
        playerStatsPanel.SetCoralsUnlocked(CountUnlockedCorals(), CoralTypeCount);
        UpdateActiveQuestStats();

        RefreshTrashStats();
        foreach (CoralType type in Enum.GetValues(typeof(CoralType)))
            playerStatsPanel.SetSeedlingCount(type, _seedlings.GetCount(type));
        if (_resolver.TryResolve(out DecorCoralCatalog decorCatalog) && decorCatalog.entries != null)
            foreach (DecorCoralCatalog.Entry entry in decorCatalog.entries)
                if (entry != null) playerStatsPanel.SetDecorCount(entry.id, _decor.GetCount(entry.id));
        RefreshHabitatStats();
    }

    // Habitats that come back with a save were inhabited in the build callback, before Start: read, not only listened.
    private void RefreshHabitatStats()
    {
        if (playerStatsPanel == null) return;
        playerStatsPanel.SetHabitats(_habitats.Habitats);
        playerStatsPanel.SetHabitatBonus(_habitats.WellnessBonus);
    }

    private void HandleHabitatInhabited(Habitat habitat, bool restored) => RefreshHabitatStats();

    private void HandleHabitatChanged(Habitat habitat) => RefreshHabitatStats();

    private void HandleHabitatBonusChanged(float bonus) => RefreshHabitatStats();

    // The overview lists the lifetime statistic ("Müll gesammelt"); the HUD strip shows the held stock.
    private void RefreshTrashStats()
    {
        if (playerStatsPanel == null) return;
        if (_resolver.TryResolve(out TrashCatalog catalog) && catalog.entries != null)
            foreach (TrashCatalog.Entry entry in catalog.entries)
                playerStatsPanel.SetTrashCount(entry.trashId, _trashCollection.GetCount(entry.trashId));
    }

    private int CountUnlockedCorals()
    {
        int count = 0;
        foreach (CoralType type in Enum.GetValues(typeof(CoralType)))
            if (_unlocks.IsUnlocked(type)) count++;
        return count;
    }

    // ── Event handlers ────────────────────────────────────────────────────────

    private void HandleScoreChanged(float score)
    {
        if (wellnessSlider != null) wellnessSlider.value = score * 0.5f; // 0-2 → 0-1
        if (wellnessLabel != null) wellnessLabel.text = $"Wellness: {score:0.00}";
        if (reefStatusPanel != null) reefStatusPanel.SetWellness(score);
        if (footer != null) footer.SetWellness(score);
        UpdateRankProgress(score);
    }

    // Rank = ReefState; progress is how far the score has come within the current state's range.
    private void UpdateRankProgress(float score)
    {
        ReefState state = _reefState.CurrentState;
        (float from, float to) = ReefStateThresholds.Range(state);
        float withinState = Mathf.InverseLerp(from, to, score);
        bool highest = state == ReefState.Restored;

        if (characterPanel != null)
        {
            ReefState? next = highest ? (ReefState?)null : state + 1;
            string value = highest ? score.ToString("0.00") : $"{score:0.00} / {to:0.00}";
            characterPanel.SetRankProgress(state, next, highest ? 1f : withinState, value);
        }
        if (footer != null) footer.SetReefProgress(state, ((int)state + withinState) / ReefStateCount);
    }

    private void HandleCloseClicked() => SetInventoryVisible(false);

    private void HandleReefStateChanged(ReefState previous, ReefState state) => ShowReefState(state);

    private void ShowReefState(ReefState state)
    {
        if (reefStatusPanel != null) reefStatusPanel.SetReefState(state);
        if (characterPanel != null) characterPanel.SetReefState(state);
    }

    private void HandleAnimalSpawned(AnimalType type)
    {
        if (reefStatusPanel != null) reefStatusPanel.SetAnimalActive(type, true);
        ShowNotification($"{AnimalTypeNames.DisplayName(type)} ist zurückgekehrt!", NotificationKind.Animal);
    }

    private void HandleAnimalDespawned(AnimalType type)
    {
        if (reefStatusPanel != null) reefStatusPanel.SetAnimalActive(type, false);
    }

    private void HandleQuestRegistered(QuestLogEntry entry) => RebuildQuestLog();

    private void HandleQuestStarted(QuestDefinition quest)
    {
        UpdateActiveQuestStats();
        RebuildQuestLog();
    }

    private void HandleQuestProgressChanged(QuestDefinition quest, int progress)
    {
        UpdateActiveQuestStats();

        QuestLogEntry entry = _quests.GetEntry(quest);
        if (questLogPanel == null || entry == null || _questFormatter == null) return;
        if (!questLogPanel.UpdateItem(_questFormatter.Format(entry))) RebuildQuestLog();
    }

    private void HandleQuestCompleted(QuestDefinition quest)
    {
        _questsCompleted++;
        if (playerStatsPanel != null) playerStatsPanel.SetQuestsCompleted(_questsCompleted);
        UpdateActiveQuestStats();
        RebuildQuestLog();
    }

    // Withdrawn offers and abandoned active quests (reef reset) both leave the log.
    private void HandleQuestWithdrawn(QuestDefinition quest)
    {
        UpdateActiveQuestStats();
        RebuildQuestLog();
    }

    private void UpdateActiveQuestStats()
    {
        if (playerStatsPanel == null) return;
        _activeQuestEntries.Clear();
        foreach (QuestDefinition quest in _quests.ActiveQuests)
        {
            QuestLogEntry entry = _quests.GetEntry(quest);
            if (entry != null) _activeQuestEntries.Add(entry);
        }
        playerStatsPanel.SetActiveQuests(_activeQuestEntries);
    }

    private void RebuildQuestLog()
    {
        if (questLogPanel == null || _questFormatter == null) return;

        _questLogItems.Clear();
        foreach (QuestLogEntry entry in _quests.Entries)
            _questLogItems.Add(_questFormatter.Format(entry));
        questLogPanel.SetItems(_questLogItems);
    }

    // The event carries the id as collected ("Becher"), the rows are keyed by catalog id, so all rows are re-read.
    private void HandleTrashCountChanged(string trashId, int count) => RefreshTrashStats();

    private void HandleSeedlingsChanged(CoralType type, int count)
    {
        if (playerStatsPanel != null) playerStatsPanel.SetSeedlingCount(type, count);
    }

    private void HandleDecorCountChanged(string id, int count)
    {
        if (playerStatsPanel != null) playerStatsPanel.SetDecorCount(id, count);
    }

    // Name and portrait come from the active save; without an animal catalog the panel keeps its fish portrait.
    private void ShowCharacter()
    {
        if (characterPanel == null) return;
        _resolver.TryResolve(out PlayerAnimalCatalog animals);
        PlayerAnimalCatalog.Entry entry = animals != null ? animals.Find(_profile.Animal) : null;
        characterPanel.SetCharacter(_profile.PlayerName, entry != null ? entry.portrait : null);
    }

    private void HandleCoralUnlocked(CoralType type)
    {
        ShowNotification($"Neue Koralle freigeschaltet\n{CoralTypeNames.DisplayName(type, _coralCatalog)}", NotificationKind.Unlock);
        if (playerStatsPanel != null) playerStatsPanel.SetCoralsUnlocked(CountUnlockedCorals(), CoralTypeCount);
    }

    private void HandleCoralCountChanged(CoralType type, int count)
    {
        if (playerStatsPanel != null) playerStatsPanel.SetCoralsPlanted(_coralCollection.TotalCount);
    }

    private IEnumerator ShowNotificationRoutine(string message)
    {
        animalReturnLabel.text = message;
        animalReturnLabel.gameObject.SetActive(true);
        yield return new WaitForSecondsRealtime(notificationSeconds);
        animalReturnLabel.gameObject.SetActive(false);
        _notification = null;
    }

}
