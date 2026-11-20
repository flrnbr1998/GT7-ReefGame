# PS_TiltFive_Riff — CLAUDE.md

## Workflow-Regeln

Nach jeder Feature-Implementierung **immer**:
1. `CLAUDE.md` aktualisieren — `[TODO]` → `[DONE]`, neue Klassen in Architektur-Übersicht eintragen
2. Relevante Memory-Dateien updaten: `memory/architecture_refactor_state.md` (neue Klassen), `memory/vcontainer_bindings.md` (neue DI-Bindings)

---

## Projekt-Übersicht

Interaktives Cleaning-Game. Der Spieler bereinigt einen virtuellen Korallenriff von Müll, pflanzt Korallen und beobachtet, wie das Ökosystem zurückkommt. Wellness-Score steuert Bleaching/Recoloring, Spawn-Timing und das Zurückkehren von Tieren. Korallen wachsen prozedural per L-System.

**Unity:** 2021.3.11f1 LTS  
**Render Pipeline:** Built-in (kein URP)  
**Plattform:** PC (Keyboard + Maus)

---

## Wichtige Abhängigkeiten

| Paket | Speicherort | Hinweis |
|-------|-------------|---------|
| TiltFive SDK | `Assets/Tilt Five/` + `Assets/Plugins/` | ~~AR-Brille~~ — nicht mehr Zielplattform, Dateien bleiben aber im Repo |
| FMOD Studio | `Assets/Plugins/FMOD/` | Audio-Engine |
| UniGLTF | `Assets/UniGLTF/` | GLTF-Tier-Modelle (Schildkröte, Hai, Krabbe, Rochen) |
| VRMShaders | `Assets/VRMShaders/` | Abhängigkeit von UniGLTF |

**Niemals** `Assets/Tilt Five/`, `Assets/Plugins/FMOD/`, `Assets/UniGLTF/`, `Assets/VRMShaders/` anfassen — diese sind binäre SDK-Dateien.

---

## Architektur

Aktuelle Architektur: **VContainer Dependency Injection** (Clean Architecture, Branch `refactor/vcontainer-clean-arch`)

```
GameLifetimeScope               — VContainer-Composition-Root (Assets/Scripts/Infrastructure/)
│
├── PS_TiltFive.Core            — Interfaces, Services, Config (kein VContainer-Import nötig)
│   ├── Interfaces/             — IWellnessService, ICoralSpawnService, ITrashSpawnService,
│   │                             IAudioService, IInputService, IColorEffectService,
│   │                             IColorable, ISpawnable, ICombinable,
│   │                             IQuestService, ICoralUnlockService, ITrashCollectionService,
│   │                             IHUDService (Inventar-Toggle + Notification + EndScreen),
│   │                             IQuestService führt auch das Quest-Log (Entries, RegisterAvailable, AssignGiver, Withdraw,
│   │                             Abandon (aktive Quest ohne Belohnung beenden), OnQuestRegistered/Started/ProgressChanged/
│   │                             Completed/Withdrawn) und bis zu 3 aktive Quests
│   │                             (ActiveQuests, ActiveStoryQuest, CanStart, IsActive, HasFreeSlot, GetProgress(quest),
│   │                             CompleteQuest, NotifyTrashCollected(trashId, zoneId)),
│   │                             IProceduralQuestService (Angebote generierter Quests: PendingOffers, ActiveOffers, Accept,
│   │                             Decline, FindOffer, WithdrawAll(reason), OnQuestOffered/OfferAccepted/OfferWithdrawn/OfferCompleted),
│   │                             IQuestCourier (Tier, das ein Angebot überbringt: AnimalType, DisplayName, Position, CanCarry,
│   │                             Offer, Carry/Release, ThanksLine, Say), IDialogTopicHost (Story-NPC mit zweitem Thema: FocusOffer),
│   │                             IReefConditionSource (Capture → ReefConditionSnapshot, Gameplay-Adapter),
│   │                             IAnimalSpawnService (+ TryGetPosition für Karten-Marker), IReefStateService,
│   │                             ICoralRegistry (lebende Korallen als CoralSite, von TerrainSpawner),
│   │                             ICoralCollectionService (gepflanzte Korallen je CoralType),
│   │                             ICollectionView (passive View des Sammlung-Reiters),
│   │                             ITrashCollectionService: Counts/TotalCount = Lebenszeit-Statistik (sinkt nie),
│   │                             HeldCounts/GetHeld/TotalHeld = Bestand, CanSpend/TrySpend (atomar), OnHeldCountChanged,
│   │                             ICoralSeedlingService (Setzling-Bestand je CoralType: GetCount, Add, TrySpend, Reset,
│   │                             OnSeedlingsChanged), IReefTradeService (Tausch-Sitzung + Regeln: Open/Close, Evaluate,
│   │                             GetRemainingStock, TryTrade, OnTradeOpened/Closed/Completed), IReefTradeStation (Riff als
│   │                             Tauschort: StationId, DisplayName, Tagline, Offers), IReefTradeView (passive View des
│   │                             Tauschmenüs), IInteractable (alles, was E erreicht: Kind, TryGetReach, SetFocused, Interact),
│   │                             IInteractionService (Registry + einzige Auswahl, wen E erreicht: UpdateFocus, InteractFocused),
│   │                             IDialogService (Dialog-Ablauf, kennt weder Kamera noch UI), IDialogParticipant
│   │                             (Tier im Gespräch: DisplayName, Anchor, LookTarget, SetTalking), IQuestGiver
│   │                             (CurrentQuest), IDialogView (passive View des Dialog-UI),
│   │                             IReefZone (eine Zone: ZoneId, DisplayName, Geology, Fläche, Tiefe, TrashCount, Cleanliness),
│   │                             IReefZoneService (Lese-Seite: Zones, TryGetZoneAt/GetZoneIdAt/GetZone, PlayerZone,
│   │                             OnPlayerZoneChanged, OnZoneCleanlinessChanged), IReefZoneTracking (Schreib-Seite für
│   │                             ReefZoneManager: TrackPlayer, TrackTrash), IZoneEntryBannerView (passive View der Einblendung)
│   ├── Services/               — WellnessService (pure C#), CoralColorEffectService (MB),
│   │                             QuestService (pure C#), CoralUnlockService (pure C#),
│   │                             TrashCollectionService (pure C#), CoralCollectionService (pure C#),
│   │                             DialogService + DialogConditionEvaluator (pure C#),
│   │                             ReefZoneService (pure C#: Zonen-Lookup, Spieler-Zone mit Hysterese, Müll je Zone),
│   │                             CoralSeedlingService, ReefTradeService, InteractionService (alle pure C#),
│   │                             ProceduralQuestGenerator (pure C#: Snapshot → Kandidaten + QuestDefinition),
│   │                             ProceduralQuestDirector (pure C#, IProceduralQuestService: Angebote, Cooldowns, Verfall)
│   │                             — [GEPLANT] ReefStateService (pure C#)
│   ├── QuestStatus (enum Available/Active/Completed), QuestLogEntry (Quest + GiverId + Status + Progress),
│   │   CoralSite (Position + CoralType), CollectionCategory (enum All/Trash/Coral),
│   │   CollectionSlot (View-Model: Kategorie, Name, Icon, Anzahl, Discovered, TooltipTitle),
│   │   DialogOptionLine (View-Model einer Antwort: Text, Visited),
│   │   TradeOfferAvailability + TradeBlockReason (leistbar / Grund: SoldOut → Wellness → Locked → Trash),
│   │   TradeOfferLine + TradeInputLine (View-Models einer Tauschzeile),
│   │   InteractionKind (enum TradeStation/StoryQuestGiver/QuestCourier) + InteractionPriority (einzige Prioritätsregel für E),
│   │   QuestSlots (1 Story + 2 prozedural), QuestOffer (+ ProceduralQuestKind, QuestOfferState, OfferWithdrawReason,
│   │   ProceduralQuestCandidate), ReefConditionSnapshot (+ ZoneCondition, TrashTypeCondition, LyingTrash),
│   │   ProceduralQuestRules (einzige Stelle: Ursache weg / Zone sauber) + ProceduralQuestText (Quest-Texte),
│   │   AnimalTypeNames (deutsche Tiernamen),
│   │   ProceduralDialogBuilder (pure C#: DialogGraph eines Angebots zur Laufzeit + Combine für Story-NPC mit Angebot),
│   │   DialogLinePicker (zufällige Persönlichkeits-Zeile, nie zweimal hintereinander dieselbe)
│   └── Config/                 — WellnessConfig (ScriptableObject),
│                                 CoralType (enum + CoralTypeResolver), QuestType (enum),
│                                 QuestDefinition (ScriptableObject; + QuestOrigin Story/Procedural, Setzling-Belohnung),
                                 QuestDialog (ScriptableObject),
                                 ProceduralQuestConfig (ScriptableObject: Director-Takt, Schwellen, Mengen, Belohnungsstufen,
                                 Belohnungs-CoralTypes, Geber je Geologie),
│                                 TrashCatalog (ScriptableObject: trashId → displayName + Icon),
│                                 CoralCatalog (ScriptableObject: CoralType → displayName + Icon),
                                 TrashId (einzige Vergleichsstelle für trashIds, case-insensitiv),
                                 InventoryTheme (ScriptableObject: Farben, Abstände, generierte Sprites, Ambience-Schalter),
                                 UnderwaterConfig (ScriptableObject: Wasser-Optik trüb/klar inkl. Caustics/Grading/Vignette je Preset, Oberflächenhöhe, Wellness-Mapping),
                                 DialogGraph (ScriptableObject: DialogNode/DialogOption/DialogCondition + Enums DialogSpeaker,
                                 DialogCameraShot, DialogConditionType, DialogAction, DialogEntry; Einstieg per SelectEntry),
                                 DialogCameraConfig (ScriptableObject: Abstände × Größe, FOV, Blend-Zeiten, Handkamera, Vignette,
                                 Große Tiere: overShoulderMaxFill, closeUpMaxSeparation, maxFov),
                                 AnimalPersonality (ScriptableObject je Tierart: Sprechername, Ton, PersonalityLines je
                                 DialogSituation) + AnimalPersonalityDefaults (die vier Stimmen als Fallback + Quelle des Setup-Menüs),
                                 QuestCourierConfig (ScriptableObject: Annähern/Aufgeben/Dank + CourierProfile je Tierart),
                                 ReefGeology (enum) + ReefGeologyNames (Anzeigename + stabiler Key je Geologie),
                                 ReefZoneMap (ScriptableObject: Zonen-Raster byte[] + Liste ReefZoneDefinition, ZoneIndexAt in O(1)),
                                 ReefZoneRules (Klassifikations-/Regionsregeln des Zonen-Bakes),
                                 ReefTradeOffers (ScriptableObject je Riff: stationId, Tagline, Liste TradeOffer = TradeInput[]
                                 → CoralType × Anzahl, TradeCondition CoralUnlocked/WellnessAtLeast, stockPerSession),
                                 CoralSeedlingConfig (ScriptableObject: Startvorrat als SeedlingStock-Liste, Default 5× BubbleCoral)
│   ├── ReefStateThresholds     — einzige Stelle für die Wellness-Schwellen (FromScore, Range, AnimalReturn)
│   ├── ReefZoneCleanliness     — einzige Stelle für Cleanliness-Formel, Stufen (ReefZoneCleanlinessLevel) und deren Wörter
│   ├── ReefZoneBuilder         — Zonen-Bake als pure Funktion (ReefZoneBakeInput → ReefZoneBakeResult/ReefZoneSeed)
│   ├── ReefZoneNaming          — zoneId + deutscher Name aus Geologie + CompassDirection (enum)
│   ├── IconFraming             — Alpha-Bounds-Zuschnitt + quadratisches Resampling gerenderter Item-Icons (genutzt von EditorIconRenderer)
│   ├── TrashSpawnPlacement     — pure C#: Spawn-Punkt für Müll übers ganze Riff (gleichverteilt über die Terrain-Fläche, nur in Zonen,
│   │                             Bias zu vermüllten Zonen, Mindestabstand zum Spieler, Höhe über Grund; Zufall/Boden/Drop-Probe injiziert)
│   ├── Config/TrashSpawnConfig — ScriptableObject: TrashSpawnSort-Liste (trashId, Gewicht, Prefab-Varianten; Pick = gewichtet je Sorte,
│   │                             dann gleich je Variante) + TrashSpawnPlacementSettings
│                                 — [GEPLANT] AnimalType (enum), ReefState (enum)
│
├── PS_TiltFive.Gameplay        — RiffGameLoop, PlayerController, TrashPickupHandler,
│                                 PickupInputHandler, TerrainSpawner, TrashSpawnerScript (ITrashSpawnService, eigenes Objekt „TrashSpawnSystem“),
│                                 CoralGrowthBase + alle Subklassen,
│                                 AnimalMovementBase (Wander/Steering-Basis, Physik-Probe, Approach/StopApproach/Attend) + AnimalSteering
│                                 (pure C#: Wander-Ziel, Ausweichen, Stuck-Erkennung/Escape, Annähern-Modus AnimalApproach) + CrabMovement, TurtleMovement,
│                                 MantaRayMovement, SharkMovement (Predator-Registry `Active`),
│                                 FlockManager (Boids + Quallen-Drift je Manager) + FlockMember (Prefab-Tuning),
│                                 SteeringMath + SpatialHashGrid (pure C#, EditMode-getestet),
│                                 CoralPlantHandler, CoralRingInventory, QuestNpcHandler,
│                                 TrashCollectionPanel (uGUI: Icon + Anzahl je Müllsorte),
│                                 HUDController (IHUDService, Presenter des Inventar-Panels),
│                                 CharacterPanel, PlayerStatsPanel, ReefMapPanel, ReefStatusPanel,
│                                 QuestLogPanel, InventoryTabBar (passive Sub-Panel-Views),
│                                 QuestObjectiveFormatter (einzige Stelle für Quest-Ziel-Text + Icon je QuestType),
│                                 ReefMapPresenter (pure C#, von HUDController erzeugt), ReefMapProjection
│                                 (einzige Welt→Karte-Umrechnung), MapMarker, ReefMapZoom (Mausrad/Ziehen),
│                                 MapLandmark (benannter Ort, statische Registry), MapMarkerClusterer
│                                 (pure C#, Clustering in Karten-Pixeln), ReefMapLegend (passive View),
│                                 InventoryFooter (Schließen + Wellness-/Riff-Balken + Sitzungszeit, passive View),
│                                 InventoryAmbience (Caustics-UV-Scroll + gepoolte Blasen, unscaled time),
                                 CollectionPresenter (pure C#, von HUDController erzeugt), CollectionPanel
                                 (ICollectionView, gepooltes Slot-Raster + Tooltip), CollectionSlotView (Slot + Hover),
                                 CollectionCategoryLabels (Anzeigenamen der Kategorien),
│                                 ReefStateLabels (Anzeigenamen der ReefStates),
│                                 UnderwaterCameraEffect (Image-Effect an der Hauptkamera, ersetzt Unity-Fog; Absorption, Caustics, Grading, Vignette, Fern-Blur),
│                                 DialogController (baut DialogPresenter, sperrt Bewegung im Dialog), DialogPresenter (pure C#,
│                                 Schreibmaschine + Antwortauswahl), DialogPanel (IDialogView: Letterbox, Untertitel, Antwortliste)
│                                 + DialogOptionView, DialogCameraDirector (steuert die Hauptkamera im Dialog), DialogShotMath
│                                 (pure C#: Einstellungen aus Spieler/NPC berechnet, EditMode-getestet),
│                                 ReefZoneManager (Zonen-Repository in der Szene: speist IReefZoneTracking mit Spieler + Müll),
│                                 ZoneEntryBanner (IZoneEntryBannerView) + ZoneEntryBannerPresenter (pure C#) +
│                                 ZoneEntryBannerController (baut den Presenter, meldet Dialog/Inventar),
│                                 TextShadow (TMP-Underlay-Material, geteilt von DialogPanel + ZoneEntryBanner),
│                                 InteractionDirector (pure C#, ITickable-EntryPoint: einziger Leser von E, fokussiert per
│                                 IInteractionService), ReefTradeStation (MB auf den MapLandmark-Riffen, IReefTradeStation +
│                                 IInteractable, statische Registry `Active`), ReefTradeController (baut den Presenter, sperrt
│                                 Bewegung, Feedback + Notification), ReefTradePresenter (pure C#), ReefTradePanel
│                                 (IReefTradeView) + ReefTradeOfferView (eine Tauschzeile, gepoolt),
│                                 ReefConditionSampler (IReefConditionSource: Zonen + TrashPickupHandler.Active),
│                                 AnimalQuestGiver (MB auf jedem Tier: IQuestCourier + IDialogParticipant + IQuestGiver +
│                                 IInteractable, statische Registry `Active`, „!“ + „E – Sprechen“), QuestCourierDispatcher
│                                 (EntryPoint: Angebote → Kurier-Tiere, Notification, Dank), QuestCourierDispatch (pure C#:
│                                 Auswahl, Kapazität 1, Fairness, Warteschlange), QuestCourierApproach (pure C#: Annähern
│                                 starten / aufgeben), QuestGiverRig (LookTarget, Label, „!“, Billboard — geteilt von
│                                 QuestNpcHandler, AnimalQuestGiver und den Editor-Menüs)
│                                 — [GEPLANT]
│                                 TrashHighlightHandler, AnimalSpawnService, PickupFeedbackService
├── PS_TiltFive.Audio           — StubAudioService (Entwicklung/Test), AudioManager/FMODEvents (FMOD-Build)
├── PS_TiltFive.Input           — PCInputService (Keyboard + Maus)
│
└── Assembly-CSharp             — GameLifetimeScope, QuestEventRelay (Infrastructure/) —
                                  leitet TrashPickupHandler.OnTrashCollected (Position → zoneId über IReefZoneService),
                                  CoralPlantHandler.OnCoralPlanted und den Frame-Tick an IQuestService /
                                  ITrashCollectionService / ProceduralQuestDirector weiter
                                  (Core darf Gameplay nicht referenzieren)
```

**Migrierte Klassen:** `RiffController` → `RiffGameLoop`, `PlayerControll` → `PlayerController`, `DestroyObject` → `TrashPickupHandler`, `CoralColorManager` → `CoralColorEffectService` (gelöscht)

### Wellness-Formel

```
wellnessScore = 1f + (coralScore * 0.01 * coralValue) - (trashScore * 0.01 * trashValue)
```

- Startwert: `1.0` (neutral)
- Bereich: `0.0` – `2.0`
- `< 0.8` → Bleaching-Effekt ausgelöst
- `> 1.1` → Recoloring-Effekt ausgelöst
- `== 0` → alle TrashPickupHandler-Objekte werden nach 60s zerstört, Score reset auf 1.0; vorher zieht `IProceduralQuestService.WithdrawAll(ReefReset)` alle prozeduralen Angebote und angenommenen Quests ohne Belohnung zurück (sonst würden die leeren Zonen sie abschließen)

### ReefState-Schwellenwerte (geplant)

`ReefState` (enum in `Core/`) wird von `ReefStateService` aus dem Wellness-Score abgeleitet und steuert, welche Tiere zurückkehren:

| Wellness-Score | ReefState | Tier-Rückkehr |
|---------------|-----------|---------------|
| `< 1.2` | `Degraded` | keine Tiere |
| `>= 1.2` | `Recovering` | Krabbe spawnt |
| `>= 1.4` | `Recovering` | Schildkröte spawnt |
| `>= 1.6` | `Restored` | Mantarochen spawnt |

`AnimalType` (enum): `Crab`, `Turtle`, `MantaRay`, `Shark`

### Spawn-Timing (dynamisch)

```
spawnCoralIntervalCalculated = spawnCoralInterval + wellnessScore
spawnTrashIntervalCalculated = spawnTrashInterval - wellnessScore
```

Je schlechter der Score, desto schneller spawnt Müll und langsamer Korallen.

### Korallen-Freischaltung (Story-System)

`CoralUnlockService` verwaltet freigeschaltete Typen; `CoralRingInventory` zeigt Schloss für gesperrte Slots.

| Koralle | Freischalt-Bedingung |
|---------|---------------------|
| `BubbleCoral` | Startkoralle, immer verfügbar |
| `RandomCoral` | Erste Krabbe-Quest abgeschlossen |
| `TreeCoral` | Schildkröte erschienen (Wellness ≥ 1.4) |
| `StaghornCoral` | Mittlere Schildkröten-Quest abgeschlossen |
| `RedCoral` | Mantarochen erschienen (Prestige, Wellness ≥ 1.6) |

### Quest-Typen

| QuestType | Beispiel | Messbar via |
|-----------|----------|-------------|
| `TrashZoneClear` | „Zone „Nördliche Abbruchkante“ aufräumen: sammle 6 Müllteile dort“ | `OnTrashCollected` + Zone-Filter (`zoneId`, leer = überall) |
| `CoralPlant` | „Pflanze 3 BubbleCoral in Zone West" | `OnCoralPlanted` + Zone-Filter |
| `TrashTypeCollect` | „Sammle 5× Strohhalm – die Strömung hat viele angespült“ | `OnTrashCollected` + trashId (+ optional `zoneId`) |
| `WellnessHold` | „Halte Wellness ≥ 1.3 für 60 s" | `IWellnessService.OnScoreChanged` + Timer |

---

## L-System Korallenwachstum

`Assets/Scripts/Gameplay/` — Verschiedene Korallen-Typen:

| Klasse | Datei | Wachstums-Art |
|--------|-------|---------------|
| `CoralGrowthBase` | `CoralGrowthBase.cs` | Basisklasse |
| `BubbleCoralGrowth` | `BubbleCoralGrowth.cs` | Kugelförmig |
| `RandomCoralGrowth` | `RandomCoralGrowth.cs` | Zufällig |
| `TreeCoralGrowth` | `TreeCoralGrowth.cs` | Baumartig |
| `StaghornCoralGrowth` | `TreeGrowth.cs` | Geweih-Koralle |

---

## PC-Eingabe

Zielplattform ist **PC (Keyboard + Maus)**. `PCInputService` ist die produktive IInputService-Implementierung.

| Taste | Aktion |
|-------|--------|
| WASD / Pfeile | Bewegen (`IInputService.GetMovementAxis`) |
| Linksklick | Müll aufheben |
| Rechtsklick | Koralle pflanzen (verbraucht 1 Setzling des gewählten Typs; ohne Setzling roter Cursor + Hinweis) |
| Mausrad-Klick | Korallen-Ring öffnen/schließen |
| E | Interagieren: Gespräch mit Story-Tier, mit einem Kurier-Tier, das ein Angebot bringt („E – Sprechen“), **oder** Tauschmenü am Riff („E – Tauschen“). Gelesen nur vom `InteractionDirector` (`IInputService.IsInteractTriggered`, nur wenn Bewegung frei — bei offenem Inventar/Dialog/Tauschmenü gesperrt); wer gewinnt, entscheidet `InteractionPriority` (Quest-Tier in Reichweite vor Tauschstation, Story-NPC und Kurier gleicher Rang → näher; die Story-Krabbe mit Angebot meldet sich nur einmal an). Ohne Dialog-Graph/-UI startet E bei Story-NPCs wie früher direkt die Quest; Kurier-Angebote brauchen die Dialog-UI |
| W/S, Pfeile | Im Tauschmenü: Angebot wählen (`GetTradeOfferNavigation`); Hover mit der Maus wählt ebenfalls |
| Leertaste / Enter, Klick auf „Tauschen“ | Im Tauschmenü: tauschen (`IsTradeConfirmTriggered`, bewusst ohne E) |
| Escape / Tab / I, Klick auf × | Tauschmenü schließen (`IsTradeCloseTriggered`; Bewegung erst einen Frame später frei, damit Tab nicht das Inventar öffnet) |
| Linksklick / Leertaste / E / Enter | Im Dialog: Tippen überspringen, dann weiter (`IsDialogAdvanceTriggered`) |
| W/S, Pfeile, Mausrad | Im Dialog: Antwort wählen (`GetDialogOptionNavigation`); Hover mit der Maus wählt ebenfalls |
| Leertaste / E / Enter, Klick auf Antwort | Im Dialog: Antwort bestätigen (`IsDialogOptionConfirmed`, Klick per uGUI-Event) |
| 1–9 | Im Dialog: Antwort direkt wählen (`GetDialogOptionNumber`) |
| Escape | Dialog abbrechen, wenn der Knoten es erlaubt (`IsDialogCancelTriggered`, `DialogNode.allowCancel`) |
| Tab / I | Inventar-Panel öffnen/schließen (blockiert Bewegung + Pickup + Pflanzen + NPC-Interaktion; im Dialog und Tauschmenü gesperrt) |
| Q / E | Im offenen Inventar: vorheriger / nächster Reiter (Übersicht → Sammlung → Riff → Karte → Questlog, zyklisch) |
| Linksklick (Sammlung) | Kategorie-Button links wählen (Alle / Müll / Korallen); Hover über Slot zeigt Tooltip |
| M | Auf der Karte: Ebene „Müll“ ein/aus (`IInputService.IsMapTrashLayerToggleTriggered`, Default aus) |
| Z | Auf der Karte: Ebene „Zonen“ ein/aus (Grenzen + Namen, `IInputService.IsMapZoneLayerToggleTriggered`, Default ein) |
| Mausrad / Ziehen | Auf der Karte: Zoom auf den Mauszeiger / Verschieben (nur über der Karte, uGUI-Events) |

Alte TiltFive-Skripte (`PlayerControll.cs`, `DestroyObject.cs`, `RiffController.cs`, `Spawner.cs`) wurden bereits gelöscht. `PCInputService` ist produktiv.

---

## Audio (FMOD)

`AudioManager.cs` und `FMODEvents.cs` sind FMOD-abhängig.  
Bei Portierung ohne FMOD: durch Do-Nothing-Stubs ersetzen (Referenz: GT7_Project).

Musik-Paramter `"MusicToxic"` hat 10 Werte (A–J), gesteuert durch Wellness-Score-Schwellenwerte.

---

## Terrain

`Assets/Terrain/` — Terrain-Layers:
- `SandLayer.terrainlayer` → `SandAlbedo.psd`
- `RockLayer.terrainlayer` → `Rock_BaseColor.tif`

`TerrainSpawner.cs` liest den Textur-Index an einer Position (`terrainData.terrainLayers`) um zu bestimmen, ob dort Korallen wachsen dürfen.

---

## Szenen

| Szene | Inhalt |
|-------|--------|
| `Riff.unity` | **Hauptszene** — vollständiges Riff-Erlebnis |
| `L-System_Scene.unity` | Testszene für L-System Korallen |
| `StackhornCoral.unity` | Testszene für Staghorn-Koralle |
| `DinoScene.unity` | Alte Testszene |

---

## Bekannte Probleme / TODOs

Offene Issues (GitHub): [#2 Object Pool](https://github.com/flrnbr1998/PS__TiltFive_Riff/issues/2) · [#3 FMOD-Pfade](https://github.com/flrnbr1998/PS__TiltFive_Riff/issues/3) · [#4 CI/CD](https://github.com/flrnbr1998/PS__TiltFive_Riff/issues/4)

- **[#3 TODO]** FMOD-Eventpfade in `FMODEvents.cs` gegen FMOD Studio verifizieren (alle `const string` Pfade mit `// TODO: verify` markiert)
- Tierprefabs (Schildkröte, Hai, Krabbe, Rochen) sind UniGLTF-abhängig
- **[FIXED] Quest-Fortschritt blieb bei 0** — Ursache: Die Schildkröten-Quest (`Assets/QuestDefinition.asset`, TrashTypeCollect) hatte `trashTag: Becher`, die Prefab-trashId ist `becher`, und der Vergleich war case-sensitiv. Fix: `TrashId.Matches` (Core/Config, Ordinal-IgnoreCase + Trim) ist die einzige Vergleichsstelle für `QuestService` und `TrashCatalog.Find`; Regressionstest `Assets/Tests/EditMode/QuestServiceTests.cs`
- **[TODO, Unity-Editor] Krabben-Quest lässt sich nicht annehmen** — der `QuestNpcHandler` mit `CrabDialog` sitzt auf dem unsichtbaren Test-Objekt `QuestNpc_Test` (500 / 10.9 / 504, MeshRenderer aus), ~52 m von der sichtbaren Krabbe (`crab`, 542 / 4.4 / 471.5) entfernt. Fix als Menü vorhanden: `Riff → Move Crab Quest Npc` (verschiebt die Komponente samt Dialog, setzt 3 m Welt-Radius, baut das Label, fügt einen kinematischen Rigidbody hinzu, löscht `QuestNpc_Test`) — muss noch im Editor ausgeführt werden
- **[DONE] ThirdParty-Müll-Prefabs mit leerer `_trashId`** — `Riff → Setup Trash Collection` vergibt jetzt `fass` (alle Barrels), `absperrung`, `pylon`, `stuhl`, `tisch` inkl. Icon + Katalogeintrag; warnt, wenn ein gespawntes Prefab danach noch eine leere/unkatalogisierte trashId hat. Inzwischen spawnen alle katalogisierten Sorten gewichtet (siehe Müll übers ganze Riff)
- **[DONE] Korallen-Prefabs trugen einen `TrashPickupHandler`** (Linksklick hob Korallen als „unknown“-Müll auf, Wellness-0-Reset zerstörte Korallen mit) — dasselbe Menü entfernt `TrashPickupHandler` + `TrashHighlight` von allen Korallen-Prefabs und den `rus_build_*`-Gebäuden (nie in Riff gespawnt); BoxCollider bleibt
- **[FIXED, Code] Item-Icons unlesbar klein** (Tauschmenü: Punkte statt Müll, „Rote Koralle“ als Strich) — Ursache: `EditorIconRenderer` rahmte über die Bounding-Sphere **aller** Renderer; becher/strohhalm/random/Fass haben ein Partikelsystem-Kind, das die Bounds aufbläht → Objekt 8×6 px in 256² (0,1 % Fläche), dünne Korallen nur ein Strich. Fix: nur aktive Mesh-/SkinnedMeshRenderer mit Vertices zählen und werden gerendert (Partikel/Trails/Lichter im Icon-Instanz aus), Kamera rahmt die auf die Bildebene projizierte Box, 2× Supersampling, danach Zuschnitt auf die Alpha-Bounding-Box, quadratisch zentriert mit 8 % Rand (`IconFraming`, Core, Test `IconFramingTests`), Mipmaps + Trilinear. UI: `InventoryTheme.tradeIconSize` 40 → 48, `tradeWindowWidth` 880 → 920, neu `rowItemIconSize` 36 (Müll-/Setzling-Zeilen der Übersicht; `rowIconSize` 26 bleibt für UI-Glyphen). Menüs: **Setup Trash Collection** → **Setup Coral Catalog** → **Setup Reef Trade** (Fensterbreite) → Szene speichern; optional **Setup Inventory Panel** (rendert Portrait + Tier-Icons mit dem neuen Zuschnitt, baut das Panel neu). Rote Koralle und Baumkoralle rendern dasselbe Bauteil-Modell (L-System-Fallback, lila Grundmaterial) → `CoralCatalogSetup` tönt Fallback-Icons mit der Grundfarbe des Typs (`CoralGrowthBase.CommonColor` = häufige Farbe aus `SetRGBArray`; Material-Kopien nur in der Icon-Instanz). Die Form bleibt bei beiden gleich, nur die Farbe unterscheidet sie

### Geplante Features (Implementierungsreihenfolge)

**Phase 1 — Core Gameplay Loop (Deliverable 1):**
- **[DONE]** `CoralPlantHandler` — Koralle pflanzen per Raycast auf Terrain (RaycastAll durch Wasser), Prefab-Auswahl per Scroll/Zahlentasten, nur aktiv wenn Ring-Inventar offen; transparenter Cursor-Sphere
- **[DONE]** `CoralRingInventory` — Welt-Raum-Ring von Korallen-Previews um den Spieler (Mausrad-Mitte toggle); ausgewählter Slot immer kameranächste; Option A (SerializedField preview prefabs) + Option B (Koralle wächst bei y=-500, Sphere-Fallback bis Mesh kombiniert); `ICoralSpawnService.GetCoralPrefab()` + `OnSelectionChanged`-Event aus CoralPlantHandler
- **[DONE]** `HUDController` + `IHUDService` — togglebares Inventar-Panel (Tab/I, CanvasGroup-Fade per Coroutine, unscaled time) mit 4 Bereichen: `CharacterPanel` (Portrait + Titel je ReefState), `PlayerStatsPanel` (Korallen gepflanzt/freigeschaltet, Quests, aktive Quest + Fortschritt, Müll je Sorte), `ReefMapPanel` (inzwischen eigener Reiter, s. u.), `ReefStatusPanel` (Wellness-Slider 0–2 mit Neutral-Marker, ReefState-Label, Tier-Icons grau→farbig). Sub-Panels sind passive Views, `HUDController` ist Presenter. Während das Panel offen ist: `IInputService.SetMovementEnabled(false)` blockiert Bewegung, Pickup, Pflanzen und Ring-Toggle. `ShowNotification(string)` für Tier-Rückkehr. Editor-Menü `Riff → Setup Inventory Panel` (`Assets/Editor/InventoryPanelSetup.cs`) baut Panel + MapCamera in die Szene und rendert Portrait/Tier-Icons nach `Assets/Sprites/InventoryIcons/`. Zonen auf der Karte: siehe Riff-Zonen (Phase 2)
- **[DONE]** Questlog im Inventar — Reiter „Übersicht“ | „Questlog“ (`InventoryTabBar`, Klick oder Q). `IQuestService` führt das Quest-Log (`Entries` als `QuestLogEntry` mit `QuestStatus` Available/Active/Completed, `RegisterAvailable(quest, giverId)`, `GetEntry`) und feuert `OnQuestRegistered`/`OnQuestStarted`/`OnQuestProgressChanged`/`OnQuestCompleted` — Fortschritts-Polling im HUDController entfernt. Bewusst kein separater `IQuestLogService`: Log-Status und Fortschritt sind derselbe Zustand, ein zweiter Service müsste ihn duplizieren oder Events weiterreichen. `QuestNpcHandler` leitet seine Kettenposition aus dem Log ab (kein `_questIndex` mehr) und meldet nur die jeweils nächste Quest an (`QuestDialog.giverName` = Quest-Geber). `QuestObjectiveFormatter` löst Ziel-Text + Icon an einer Stelle auf (Müll → `TrashCatalog`, Koralle → `CoralCatalog`, Wellness → Symbol + Schwelle + Restsekunden), `QuestLogPanel` zeigt Aktiv/Verfügbar/Abgeschlossen in einer ScrollRect. `QuestDefinition` hat neu `anyCoralType` (Default true) + `coralType` für CoralPlant-Quests. Editor-Menü `Riff → Setup Coral Catalog` (`Assets/Editor/CoralCatalogSetup.cs`) rendert Korallen-Icons nach `Assets/Sprites/CoralIcons/` (L-System-Prefabs haben leere Meshes → Fallback auf das referenzierte Bauteil-Prefab) und legt `Assets/Settings/CoralCatalog.asset` an; `Riff → Setup Inventory Panel` baut Reiter + Questlog mit. Inzwischen bis zu 3 aktive Quests (1 Story + 2 prozedural, siehe Prozedurale Quests)
- **[DONE]** Pergament-Karte als eigener Reiter „Karte“ (`InventoryTab.Map`, Reihenfolge Übersicht | Karte | Questlog). **Bake statt Kamera:** `Riff → Bake Reef Map` (`Assets/Editor/ReefMapBaker.cs`, Tuning in `Assets/Settings/ReefMapBakeSettings.asset`) backt einmal aus TerrainData nach `Assets/Sprites/MapTextures/`: Papier (Perlin-fBm + Flecken), Höhenlinien (Isolinien, jede 5. dicker), Hillshade als Strichschraffur, Wasser `#9FC7C0` mit Uferlinie + Wellenlinien, Fels getönt + gepunktet, eingerissene Rand-Maske (uGUI `Mask`) + Brand-Overlay, Marker-Icons (roter Spielerpunkt mit Richtungskeil, Quest-Geber-„!“, Tier-Icons in Sepia). Kein Shader, keine Kamera zur Laufzeit; MapCamera wurde entfernt. Die Szene hat keine Wasseroberfläche (das ganze Riff liegt unter Wasser) → Wasser = tiefster Höhenanteil (`deepWaterFraction`), oder die Oberkante von Renderern auf dem Layer „Water“, falls sie innerhalb des Terrain-Höhenbereichs liegt. `ReefMapPanel` ist eine passive View (`SetVisible`, `SetPlayerPosition`, `SetMarkers`, `SetNotes`), `ReefMapPresenter` (pure C#, ausgelagert, weil HUDController schon vier Panels präsentiert) sammelt pro Frame Spieler, Quest-Geber (`QuestNpcHandler.Active`, hervorgehoben bei `QuestStatus.Available`) und Tiere (`IAnimalSpawnService.TryGetPosition`), aber nur bei offenem Panel + Karten-Reiter. Notizen oben links über `QuestObjectiveFormatter`, Tastenleiste unten rechts, Zoom/Pan per `ReefMapZoom`. Übersicht: ReefStatusPanel nimmt die ganze rechte Spalte ein (große Tier-Zeilen mit Status). Font: LiberationSans SDF (kein Fremd-Font)
- **[DONE]** Karten-Ebenen: Riffe, Korallen, Müll + Legende — **Riffe gebacken, Namen zur Laufzeit:** die Riff-Gruppen sind statisch, eine Aquarell-Lasur unter Höhenlinien/Schraffur geht zur Laufzeit nicht ohne Shader, TMP-Labels bleiben beim Zoom scharf. `MapLandmark` (displayName, gedämpfte Kartenfarbe, optional Radius statt Silhouette) auf `Riff_gelb` „Gelbes Riff“ (Ocker), `Riff_blau` „Blaues Riff“, `Riff_rosa` „Rotes Riff“ (Rostrot), `Riff_lila` „Violettes Riff“ (Malve) via `Riff → Setup Map Landmarks` (`Assets/Editor/MapLandmarkSetup.cs`). `ReefMapBaker` rastert die Mesh-Dreiecke der Gruppen von oben (Fallback Renderer-Bounds; Primitive-Cubes und Partikel ausgenommen — die Gruppen enthalten bis 80 m breite Blocker-Cubes), weichgezeichnet und multiplikativ als Lasur mit dunklerem Rand + gebrochener Kontur; Tuning `landmarkSoftness`/`landmarkStrength` in den Bake-Settings. Neue gebackene Glyphen `ReefMap_Coral.png`, `ReefMap_TrashSite.png`. Korallen: `ICoralRegistry` (TerrainSpawner, deckt Spawn **und** Pflanzen ab, daher bekommt `OnCoralPlanted` keine Position), geclustert per `MapMarkerClusterer` („×n“), nur bei Änderung/Zoom neu. Müll: statische Registry `TrashPickupHandler.Active` (OnEnable/OnDisable, verlässt sie beim Einsammeln sofort), Fundstellen-Kreise mit Anzahl, pro Frame nur bei sichtbarer Ebene. Legende unten links (`ReefMapLegend`, Stil wie Tastenleiste) mit Ein/Aus für Korallen und Müll (Klick oder M). Editor-Reihenfolge: Setup Map Landmarks → Bake Reef Map → Setup Inventory Panel. Offen/optional: Müll-Icons je trashId, Korallen-Glyphen je CoralType
- **[DONE]** Tierbewegung + Schwarmverhalten — `AnimalMovementBase` lenkt per Velocity + `SmoothDamp` statt zu stoppen: Wander-Ziel im Home-Radius (Home = `_target` oder Spawnposition), weiches Zurücklenken (`SteeringMath.LeashStrength`), SphereCast-Ausweichen (LayerMask ohne Ignore Raycast/Water/UI, Trigger + eigene Collider + Terrain-Collider ignoriert, nach 2 s blockiert → neues Ziel), Terrain-Höhe mit `GetPosition().y` + Look-Ahead weich nachgeführt, `Terrain.activeTerrain` als Fallback, Pitch/Roll begrenzt. Subklassen: `CrabMovement` (Boden, seitwärts, Normalen-Ausrichtung, Lauf/Pause, bleibt in Quest-Reichweite stehen und schaut zum Spieler — `QuestNpcHandler.InteractRadius`), `TurtleMovement` (langsam, große Kurven, Auf/Ab), `MantaRayMovement` (Banking, Höhenwellen), `SharkMovement` (Patrouille, Schwanzwedeln, Splash-Sound alle 8–20 s via `IAudioService`, statische Registry `Active` für Flucht). `FlockManager` (ex `GlobalFlock`, GUID erhalten) simuliert pro Instanz zentral: Separation/Alignment/Cohesion über `SpatialHashGrid`, Box/Sphere-Bounds relativ zum Manager (Gizmo), Ziel-Wanderpunkt, Perlin-Wander, Mindesthöhe über Grund, Raycast-Ausweichen gestaffelt alle N Frames, Flucht vor Spieler + Haien; Quallen eigenes Puls/Absink/Strömungs-Drift ohne Boid-Regeln. `FlockMember` (ex `Flock`, GUID erhalten) trägt nur `SpeedMultiplier`. `AnimalSpawnService` spawnt ohne `spawnPoints` hinter der Kamera 25–40 m vom Spieler, Schwellen aus `ReefStateThresholds.AnimalReturn`. Gelöscht: `MoveOnTerrain` (Krabbe reagierte auf WASD), `CrapMovement`, `Movement`. Tests: `SteeringMathTests`, `SpatialHashGridTests`. **Fix Hai-Dauerdrehen:** Steering liegt jetzt in `AnimalSteering` (pure C#, Physik nur über einen Probe-Delegate); steckt die Ausweich-Kugel in einem Collider (SphereCast meldet `distance 0`, Normal gegen die Bewegung → Drehung um sich selbst, z. B. in den unsichtbaren Riff-Blocker-Cubes), schwimmt das Tier entlang der nächsten Seitenfläche der Collider-Bounds hinaus; Ausweichseite mit Hysterese + kurzes Wandfolgen; Stuck-Erkennung über Netto-Fortschritt (4-s-Fenster, < 15 % der geplanten Strecke) startet einen 2,5-s-Escape in die freieste von 8 Richtungen; Wander-Ziele in Weltkoordinaten (Mindestabstand, bevorzugt voraus, neu gewählt, wenn das bewegte Home sie aus dem Radius schiebt). Simulations-Regressionstests: `AnimalSteeringTests`
- **[DONE]** Inventar-Redesign „Unterwasser-RPG-Menü“ — Panel links angedockt (`InventoryTheme.dockWidth` = 35 %), Spielwelt rechts unter weichem Verlauf (`WorldShade`, kein Blur-Shader). Oben Tab-Leiste mit Icons (Muschel/Koralle/Kompass/Schriftrolle) und Q/E-Hinweisen; Kopf = `CharacterPanel` (Portrait, Name + Rang, Rang-Fortschrittsbalken zum nächsten ReefState — reine Ableitung aus Wellness über `ReefStateThresholds.Range`, kein XP-System); Abschnitte mit Großbuchstaben-Überschrift + Perlschnur-Trennlinie, Zeilen Icon · Name · Wert rechtsbündig; Fußleiste `InventoryFooter`. Neuer Reiter `InventoryTab.Reef` (ReefStatusPanel), weil zwei Spalten bei 35 % Breite nicht passen. Tiefsee-Verlauf, Messingrahmen mit Nieten, Kelp-Strang in Korallen-Rosa, Muschel-Ornament; Seekarte bleibt Pergament mit Messingrahmen. `InventoryAmbience`: Caustics (prozedurale, kachelbare Worley-Textur per UV-Offset) + max. 10 gepoolte Blasen, nur bei offenem Panel, beides im Theme abschaltbar. Alle Sprites per `Riff → Generate Inventory UI Sprites` (`Assets/Editor/InventoryUISprites.cs`, SDF-Zeichnung, 9-Slice-Borders + FullRect-Mesh) nach `Assets/Sprites/InventoryUI/`, Theme-Asset `Assets/Settings/InventoryTheme.asset`; `Riff → Setup Inventory Panel` ruft den Generator selbst auf und ersetzt das alte Panel. Alle hartkodierten Farben der Panels (inkl. Karten-Tinte, `QuestObjectiveFormatter`) kommen aus dem Theme (`InventoryTheme.OrDefault` als Fallback). Panels starten teils inaktiv → `ReefStatusPanel` initialisiert lazy. Zweifarbige Sprites (Panel-Verlauf, Key-Cap) backen Theme-Farben ein → nach Farbänderung Generator erneut ausführen
- **[DONE]** Reiter „Sammlung“ (`InventoryTab.Collection`, Reihenfolge Übersicht | Sammlung | Riff | Karte | Questlog, Netz-Beutel-Icon) — links runde Kategorie-Buttons aus `CollectionCategory` (Alle, Müll, Korallen; erweiterbar), oben Titel in Großbuchstaben zwischen Rauten + Zeile „Sorten entdeckt x / y“ und „Gesammelt n“, darunter Raster (`InventoryTheme.slotColumns` = 5) quadratischer Slots in einer ScrollRect, unten rechts Anzahl der Slots. Slot: dunkler Hintergrund + dünner Messingrahmen, Icon, Messing-Badge mit Anzahl unten links (nur ≥ 1), Hover hellt den Rahmen auf + Tooltip (Name, „n× gesammelt/gepflanzt · Kategorie“); nicht gesammelte Sorten als Silhouette (`silhouetteTint`) ohne Badge, Tooltip „???“. Daten: Müll aus `TrashCatalog` (alle Sorten) + `ITrashCollectionService.Counts`, summiert über `TrashId.Matches` (die Dictionary-Keys sind case-sensitiv); Korallen je `CoralType` aus neuem `ICoralCollectionService`/`CoralCollectionService` (Core, pure C#, gespeist von `QuestEventRelay` aus `CoralPlantHandler.OnCoralPlanted`, HUDController nutzt dessen `TotalCount` statt eigenem Zähler) + `CoralCatalog`. `CollectionPresenter` (pure C#, von HUDController erzeugt wie `ReefMapPresenter`) sortiert gesammelte zuerst, dann alphabetisch (invariante Kultur), baut nur bei offenem Panel + aktivem Reiter neu, sonst Dirty-Flag; `CollectionPanel` implementiert `ICollectionView` und poolt `CollectionSlotView`s. Neue Theme-Felder (Slot-Größe/-Abstand/-Spalten, Badge, Silhouette, Kategorie-Farben, Tooltip) + Sprites (SlotBackground, SlotFrame, Badge, CategoryDisc/-Ring, DiamondOrnament, Icon_NetBag/All/Bottle) aus `Riff → Generate Inventory UI Sprites`; `Riff → Setup Inventory Panel` baut den Reiter. Tests: `CollectionPresenterTests`
- **[IN ARBEIT]** Unterwasser-Look (6 Phasen: Absorption → Blick nach oben → Caustics → God Rays → Details → Wellness-Kopplung). Kein Post Processing v2 installiert → eigener Image-Effect. **Phase 1 [DONE]:** `UnderwaterCameraEffect` (Gameplay, `[ExecuteAlways]`, `[ImageEffectOpaque]` → läuft vor Transparenten, weil Quallen/Partikel keine Tiefe schreiben) + `Hidden/Riff/Underwater` (`Assets/Shaders/Underwater/Underwater.shader`): Weltposition aus `_CameraDepthTexture` über Frustum-Eckstrahlen (C# `CalculateFrustumCorners`, nicht `unity_CameraInvProjection` — robust gegen UV-Flip), Beer-Lambert je Farbkanal + Inscattering, Abdunklung nach Tiefe unter `surfaceHeight` (keine echte Oberfläche), erzwungenes Ausblenden ab `farFadeStart` × Far-Plane (Hauptkamera hat nur 70 m). Ersetzt Unity-Fog: `RiffGameLoop.UpdateFog` entfernt, Effekt setzt `RenderSettings.fog = false`. Wellness blendet bereits per `SmoothDamp` zwischen den Presets `murky`/`clear` (`UnderwaterConfig.ClarityFor`). Injection per BuildCallback (0..n, optional). `Riff → Setup Underwater` (`Assets/Editor/UnderwaterSetup.cs`) legt `Assets/Settings/UnderwaterConfig.asset` an (Oberfläche = Terrain-Max + 10 m), hängt den Effekt an die MainCamera, schaltet Fog aus. Tests: `UnderwaterConfigTests`. **Fix überstrahlte Korallen:** jede Koralle trägt ein Punktlicht im eigenen Pivot (Intensität 5–7, `CoralGrowthBase` tönt es beim Bleach/Recolor) und beleuchtete sich selbst mehrfach über → dasselbe Menü setzt Korallen-Lichter (Prefabs in `Assets/Art`/`Prefabs`/`GrowingCorals` + Szenen-Instanzen) auf Intensität 1,5 und `ForceVertex` (bei `pixelLightCount 4` sprangen sie sonst zwischen Pixel- und Vertex-Licht), Farbe und Reichweite bleiben. **Achtung:** Riff.unity hat kein Directional Light — „Directional Light (1–4)“ sind farbige Punktlichter, `RenderSettings.sun` ist ein blaues Punktlicht (740 m) → Sonnenrichtung für Lichtfenster/God Rays kommt aus `UnderwaterConfig`. **Phase 2 [DONE] Blick nach oben:** `OpenWater(dir)` im Shader — weiches Snell's Window (48,6°, Kante ± `windowSoftness`), Sonne in Luft (`sunElevation`/`sunAzimuth`) per Brechung (n = 1,333) zum Zenit gezogen (`UnderwaterConfig.SunDirectionUnderwater`) mit weichem Halo, Himmelslicht entlang des schrägen Wegs zur Oberfläche absorbiert (daher trübes Wasser automatisch dunkler/grüner), unten dunkleres Blau (`nadirBrightness`), Wellen als Sinus-Interferenz auf der gedachten Oberfläche (wackeln Kante, Helligkeit, Halo). Dieselbe Funktion ist die Inscatter-Farbe der Geometrie → keine Kante, wo Silhouetten ins Fenster ausblenden. Schalter `lookUpEnabled`. **Phase 3 [DONE] Caustics:** im selben Pass auf die rekonstruierte Weltposition projiziert (kein Material angefasst), entlang der gebrochenen Sonne verschoben (wandern über Hänge), zwei driftende Lagen per `min()`, leichter Farbsaum (R/B versetzt gesampelt), nur auf der Sonne zugewandten Flächen (Normale per `ddx/ddy` aus der Weltposition — muss vor jedem Branch laufen, daher kein Early-Return mehr für den Hintergrund), schwächer mit Tiefe und ab `causticsMaxDistance`. Stärke je Look (`WaterLook.causticsIntensity`, trüb 0,25 / klar 1,1) → folgt schon dem Wellness. Textur `Assets/Shaders/Underwater/UnderwaterCaustics.png` (512², R8, Mipmaps, Repeat) erzeugt `Riff → Setup Underwater` aus `CausticsPattern` (Editor, Worley-Netz; aus `InventoryUISprites` herausgelöst, das UI-Overlay nutzt dieselbe Klasse). Bekannt: keine Verschattung (Caustics auch unter Überhängen), an Tiefenkanten können 2-px-Säume entstehen. **Phase 3 überarbeitet [DONE] (Referenz-Look):** Textur ist ein kachelbares Kantendistanzfeld (F2−F1-Worley, `CausticsPattern.DrawEdgeField`, 1024², R8, Mipmaps, Aniso 16, `causticsCellsPerTile` Zellen je Kachel); die Linien entstehen erst im Shader — Glow-Breite `causticsLineWidth` (in Zellbreiten), zwei Lagen mit eigener Drift + Skalierung (`causticsLayerScale`) und Sinus-Domain-Warp (`causticsDistortion`/`causticsDistortionFrequency`) per `min()`, danach `pow(causticsSharpness)`. Licht = multiplikativ + additiver Anteil (`causticsAdditive`, damit Linien auch auf dunklem Fels/Pflanzen hell bleiben), Farbe `causticsColor` × HDR-Intensität, dezenter Farbsaum. Normalenabhängigkeit per `causticsNormalBias` gelockert, Ausblenden über `causticsFadeStart`/`causticsFadeEnd` (15–25 m) statt `causticsMaxDistance`. **Color Grading + Vignette [DONE]** im selben Pass nach der Absorption: Gain → Kontrast (Potenzkurve um `gradingContrastPivot`) → Sättigung → Gamma → Lift (Schatten blau statt schwarz); ovale Vignette mit eigener Farbe. **Distanz-Look [DONE]:** Extinktion so getunt, dass ~30 m fast reiner Schleier sind; optionaler Fern-Blur (`distanceBlurEnabled`): Wasser-Pass in Temp-RT → 2× 4-Tap-Blur auf halber Auflösung → Composite mischt nach Distanz und gradet. Alle wellness-abhängigen Werte (Caustics-Form, Grading, Vignette) liegen in `WaterLook`; Presets `WaterLook.Murky` und `WaterLook.Reference` (= Default von `clear`, Context-Menü „Reset Presets To Defaults“). `UnderwaterConfig.lookRevision` erkennt Assets von vor dieser Erweiterung: `Riff → Setup Underwater` erzeugt die neue Textur und setzt dann beide Presets auf die neuen Defaults (sonst warnt der Effekt beim Aktivieren). **Bekannte Grenzen:** keine Caustics-Verschattung unter Überhängen; wegen `[ImageEffectOpaque]` bekommen Transparente (Quallen, Partikel) weder Absorption noch Grading/Vignette. Offen: Schwebstoff-Partikel (Schritt E), Phase 4 God Rays
- **[DONE, Code]** RPG-Gespräche mit Quest-Tieren — E am Quest-Tier startet einen Dialog statt direkt die Quest. **Datenmodell (Core):** `DialogGraph` (SO) mit `DialogNode` (id, speaker Npc/Player, text mit Platzhaltern `{name}` `{quest}` `{objective}` `{reward}`, `cameraShot`, `options`, `next`, `allowCancel`) und `DialogOption` (text, targetNodeId, `DialogCondition` Always/QuestAvailable/QuestActive/QuestCompleted/NoActiveQuest/WellnessAtLeast mit optionaler questId, `DialogAction` None/StartCurrentQuest/EndDialog); Einstieg je Kettenzustand über `DialogGraph.SelectEntry` → `entry_available`/`entry_active`/`entry_done`. `QuestDialog` hat neu `dialogGraph` + `speakerName`, `greetingLines` bleibt Fallback. „QuestAvailable“ heißt *jetzt startbar* (keine andere Quest aktiv); QuestCompleted ohne questId = ganze Kette erledigt. **Ablauf:** `DialogService` (pure C#) filtert Optionen über `DialogConditionEvaluator`, führt Aktionen über eine Tabelle aus (neue Aktion = Enum-Wert + ein Eintrag), merkt sich gewählte Optionen für die Sitzung (ausgegraut, weiter wählbar); Advance geht nur weiter, wenn keine Option sichtbar ist. `QuestNpcHandler` implementiert `IDialogParticipant` + `IQuestGiver`, die Kettenlogik ist unverändert; der Dialog startet nur mit Graph **und** aufgebauter UI (`DialogController.IsReady`). Im Dialog: Bewegung gesperrt (Freigabe erst einen Frame nach Dialogende), Inventar-Toggle gesperrt, Korallen-Ring schließt, `CrabMovement` hält an und schaut zum Spieler, `PlayerController` dreht sich weich zum Tier (über `_angle`). **Kamera:** `DialogCameraDirector` überschreibt die Weltpose der Hauptkamera (bleibt Kind von FishPlayer, `PlayerController` hat keine Kamerasteuerung) in LateUpdate; Einstellungen aus `DialogShotMath`: OverShoulder (hinter/neben dem Spieler, Tier auf der rechten Drittellinie, Spieler links angeschnitten), NpcCloseUp/PlayerCloseUp (Abstand × Renderer-Bounds-Radius, Krabbe tief und nah), Wide; alle auf derselben Seite der Achse (180°-Regel). Harte Schnitte zwischen Einstellungen, weiche Blends rein/raus (unscaled), Perlin-Handkamera, SphereCast-Verdeckung (nur sichtbare Collider + Terrain, die unsichtbaren Blocker-Cubes verdecken nichts; Spiegeln beim Schnitt, sonst heranziehen), Mindesthöhe über Terrain, stärkere Vignette über `UnderwaterCameraEffect.SetVignetteOverride`. Tuning in `DialogCameraConfig`. **UI:** `DialogPanel` (passive View) + `DialogPresenter`: Letterbox fährt ein, Verlauf am unteren Rand, unten links ein Stapel aus Sprechername („Krabbe Kalle:“), Zeile mit Schreibmaschine (erster Klick zeigt alles, zweiter geht weiter) und Antworten mit Raute (gewählt: größer/heller), Textschatten per TMP-Underlay; Farben/Größen in neuen `InventoryTheme`-Feldern `dialog*`. **Editor:** `Riff → Create Example Dialogs` (`Assets/Editor/DialogContentSetup.cs`, nur Assets: `Assets/Quests/CrabDialogGraph.asset` an `CrabDialog`), `Riff → Setup Dialog UI` (`Assets/Editor/DialogSceneSetup.cs`: Panel am HUD-Canvas, Objekt „DialogSystem“ mit DialogController + DialogCameraDirector, `Assets/Settings/DialogCameraConfig.asset`), `Riff → Move Crab Quest Npc`. Reihenfolge: Move Crab Quest Npc → Setup Dialog UI → Create Example Dialogs. Tests: `DialogConditionEvaluatorTests`, `DialogServiceTests`, `DialogShotMathTests`. Offen: Menüs im Editor ausführen + Play-Test; Graphen für Schildkröte/Mantarochen
- **[TODO]** `TrashHighlightHandler` + `IHighlightable` — Outline/Glow auf Müll in Reichweite des Spielers
- **[TODO]** `PickupFeedbackService` + `IFeedbackService` — Partikel + Sound bei Pickup (Juiciness)
- **[TODO]** `ReefStateService` + `IReefStateService` — ReefState aus Wellness ableiten, `OnReefStateChanged` feuern
- **[TODO]** `AnimalSpawnService` + `IAnimalSpawnService` — Tiere per ReefState-Event spawnen/despawnen (spawnt bereits per Wellness-Score über `ReefStateThresholds.AnimalReturn`; Umstellung auf `OnReefStateChanged` offen)
- **[TODO]** Replayability-Loop — Endscreen (Score, Zeit, Tiere zurück), Restart ohne Unity-Reload
- **[DONE]** `QuestDefinition` (ScriptableObject) — `QuestType` enum (TrashZoneClear, CoralPlant, TrashTypeCollect, WellnessHold), Zielwert, `wellnessThreshold` (nur WellnessHold), optionale Zone-Referenz (`zoneId`, seit den prozeduralen Quests ausgewertet, leer = überall), Belohnung-Enum
- **[DONE]** `IQuestService` + `QuestService` — aktive Quest tracken, Fortschritt per `NotifyTrashCollected`/`NotifyCoralPlanted`/`Tick` (von `QuestEventRelay` aus den statischen Handler-Events gespeist), `OnQuestCompleted` feuern, danach Unlock
- **[DONE]** `ICoralUnlockService` + `CoralUnlockService` — freigeschaltete Korallen-Typen; `IsUnlocked(CoralType)`, `Unlock(CoralType)`; `CoralRingInventory` zeigt gesperrte Slots abgedunkelt + verkleinert, `CoralPlantHandler` überspringt sie bei der Auswahl; Prefab-Name → `CoralType` via `CoralTypeResolver`. Offen: TreeCoral-Unlock bei Wellness ≥ 1.4
- **[DONE]** `QuestNpcHandler` (MB) — Trigger-Collider (3 m), E-Taste startet nächste Quest, zeigt Fortschritt/Belohnung/„Danke!" per World-Space-TextMeshPro-Label. Offen (Unity-Editor): Krabbe in `Riff.unity` damit bestücken + Quest-Assets anlegen
- **[DONE]** `QuestDialog` (ScriptableObject) — rotierende Begrüßungszeilen + Quest-Reihenfolge je NPC
- **[DONE]** Müll-Sammelanzeige — `TrashPickupHandler._trashId` identifiziert die Müllsorte (keine Unity-Tags; `QuestDefinition.trashTag` wird gegen die trashId verglichen), `ITrashCollectionService` + `TrashCollectionService` zählen je Sorte, `TrashCollectionPanel` zeigt Icon + Anzahl im HUD. Editor-Menü `Riff → Setup Trash Collection` (`Assets/Editor/TrashCollectionSetup.cs`) setzt trashIds auf den Prefabs, rendert Icons nach `Assets/Sprites/TrashIcons/`, legt `Assets/Settings/TrashCatalog.asset` an und baut das Panel in die Szene

**Phase 2 — Juice & Meta (Deliverable 2):**
- **[DONE, Code]** Riff-Zonen — das Riff ist in 6–10 geologisch benannte Zonen geteilt, beim Betreten wird der Name eingeblendet, jede Zone kennt ihre Cleanliness, die Karte zeigt Grenzen + Namen. **Bake (Editor, nicht zur Laufzeit):** `Riff → Bake Reef Zones` (`Assets/Editor/ReefZoneBaker.cs`, Tuning `Assets/Settings/ReefZoneBakeSettings.asset` = `ReefZoneBakeSettings` mit `cellSize` (3 m), `ReefZoneRules`, Namens-Overrides, Kartenfarbe je Geologie) tastet je Rasterzelle relative Höhe, `GetSteepness`, Fels-Gewicht (Alphamap des Layers mit „rock“ im Namen, `ReefMapBaker.FindRockLayer`) und Abstand zu den `MapLandmark`-Riffen (Vereinigung der Silhouette-Renderer-Bounds bzw. Outline-Kreis, Chamfer-Distanz) ab. Die eigentliche Logik ist die pure Funktion `ReefZoneBuilder.Build` (Core): Klassifizieren in dieser Reihenfolge Riffsaum (≤ `fringeWidth` am Landmark) → Abbruchkante (Neigung ≥ `escarpmentSlope`) → Tiefe Rinne (rel. Höhe ≤ `channelHeight`) → Fels: Geröllfeld (Neigung ≥ `rubbleSlope`) / Felsplateau → Sand: Sandbank (rel. Höhe ≥ `sandbankHeight`) / Sandebene; 3×3-Majority-Filter (`smoothingPasses`, bei Gleichstand bleibt die Zelle); 4-zusammenhängende Regionen; Regionen unter `minZoneArea` gehen in den größten Nachbarn auf, danach wird weiter die kleinste absorbiert, bis höchstens `maxZones` übrig sind; berührende Regionen gleicher Geologie werden verschmolzen; weniger als `minZones` wird nur gemeldet. Ergebnis `Assets/Settings/ReefZoneMap.asset` (`ReefZoneMap`, Core/Config): `origin`, `cellSize`, `width`×`height`, `byte[] cells` (255 = keine Zone), `zones` als `ReefZoneDefinition` (`zoneId`, `displayName`, `autoName`, `geology`, `center` = Flächenschwerpunkt mit mittlerer Bodenhöhe, `labelPosition` = Zelle am weitesten vom Zonenrand, also immer in der Zone, `area` m², `averageDepth` = `UnderwaterConfig.surfaceHeight` − mittlere Bodenhöhe, `mapColor`); Index-Reihenfolge = größte zuerst. Re-Bake aktualisiert das Asset in place (GUID bleibt). **Namen + IDs** (`ReefZoneNaming`): `zoneId` = `<geologyKey>_<richtung>` (z. B. `escarpment_n`, `channel_c`; Richtung des Schwerpunkts relativ zur Terrain-Mitte, Nord = +Z, `c` innerhalb `centerFraction`), Duplikat gleicher Geologie + Richtung → `_2`; die Richtung steckt auch dann in der ID, wenn der Name sie weglässt. Name = Geologie allein, wenn sie einmal vorkommt („Tiefe Rinne“, „Felsplateau“), sonst Richtungsadjektiv mit Genus („Nördliche Abbruchkante“, „Nordöstliches Felsplateau“, „Westlicher Riffsaum“, „Mittlere Sandebene“, „Östliche Rinne“), Duplikate „… II“. Overrides: `ReefZoneBakeSettings.nameOverrides` (zoneId → Name, gehen nie verloren, verwaiste werden gemeldet); ein direkt im Map-Asset geänderter `displayName` wird beim nächsten Bake in die Overrides übernommen, ein vorhandener Override hat Vorrang. **Laufzeit:** `ReefZoneService` (Core, pure C#, implementiert `IReefZoneService` + `IReefZoneTracking`): Lookup Weltposition → Zone in O(1) (nur XZ, Rand der Zelle gehört zur oberen Zelle, außerhalb/leere Zelle → keine Zone, `GetZoneIdAt` → `string.Empty`), `GetZone(zoneId)` case-insensitiv, `PlayerZone` mit Hysterese (`PlayerZoneDwellSeconds` 1,5 s **oder** `PlayerZoneDwellDistance` 4 m Luftlinie vom Eintrittspunkt; Startzone sofort), `OnPlayerZoneChanged(previous, current)` (beide können null sein), `TrackTrash` zählt Müll je Zone und feuert `OnZoneCleanlinessChanged` nur für geänderte Zonen. Cleanliness = `ReefZoneCleanliness.FromTrash(trashCount, area)` = 1 / (1 + Müll pro Hektar / `HalfCleanTrashPerHectare` 0,5), also 1 ohne Müll, 0,5 bei 0,5 Teilen/ha, nie 0; Stufen `Clean` (0 Müll, „sauber“), `LightlyLittered` (≥ 0,75, „leicht vermüllt“), `Littered` (≥ 0,45, „vermüllt“), `HeavilyLittered` („stark vermüllt“) — `Level`/`Describe` an derselben Stelle. `ReefZoneManager` (Gameplay-MB, Objekt „ReefZoneSystem“) tickt den Service: Spielerposition jeden Frame, Müll aus `TrashPickupHandler.Active` nur nach `TrashPickupHandler.OnActiveChanged` (neu: feuert bei Spawn, Einsammeln, Zerstören; Bursts auf ≥ 0,25 s gebündelt) plus alle 3 s für sinkenden/treibenden Müll. Ohne Zonen-Asset: Warnung im `GameLifetimeScope`, der Service hat keine Zonen, alles läuft ohne. **Einblendung:** `ZoneEntryBanner` (passive View am HUD-Canvas, oben mittig: ◇ NAME ◇ in Großbuchstaben mit Sperrung + Rauten aus `InventoryTheme.diamondOrnament`, darunter kursiv „Felsplateau · 12 m Tiefe“, TMP-Underlay über `TextShadow`; Farben/Größen in neuen Theme-Feldern `zoneBanner*`) + `ZoneEntryBannerPresenter` (pure C#: 0,6 s Fade-in, 2,5 s halten, 0,8 s Fade-out, unscaled; während Dialog oder offenem Inventar nichts, danach wird nur die aktuelle Zone nachgeholt; gleiche Zone frühestens nach 20 s wieder; Startzone einmal; neue Zone während der Anzeige ersetzt den Text ohne Aufblinken) + `ZoneEntryBannerController` (MB, prüft `IDialogService.IsActive` / `IHUDService.IsVisible`). **Karte:** `ReefMapBaker` backt bei vorhandenem Zonen-Asset gestrichelte Tintenlinien als eigenes transparentes Overlay `Assets/Sprites/MapTextures/ReefMap_ZoneBorders.png` (bilineare Glättung der Zellstufen, gedrehtes Strich-Schachbrett, damit jede Richtung gestrichelt ist; ohne Zonen-Asset wird ein altes Overlay gelöscht) + Legenden-Glyphe `ReefMap_ZoneLegend.png`. `ReefMapPanel._zoneOverlay` (RawImage im gezoomten Content unter den Markern) wird mit der neuen Ebene `MapLayer.Zones` ein-/ausgeblendet; Zonen-Namen sind `MapMarkerKind.Zone`-Labels an `labelPosition` (kursiv, `InventoryTheme.mapZoneFontSize` 13 < Riff-Namen 17, `mapZoneInk`; die Spielerzone fett und dunkler). Legende: Zeile „Zonen“ (Klick oder Z, Default ein). Notizen oben links: erste Zeile „**Nördliche Abbruchkante**: stark vermüllt“ (Spielerzone + Cleanliness-Wort), aktualisiert bei Zonenwechsel bzw. Cleanliness-Änderung der Spielerzone. **Schnittstellen für Prompt 2–4:** Müll je Zone = `IReefZone.TrashCount`, Position → zoneId = `IReefZoneService.GetZoneIdAt` (leer = keine Zone, passt zu leerem `QuestDefinition.zoneId` = überall), Anzeige `DisplayName`/`GeologyName`/`AverageDepth`, Wegbeschreibung über `LabelPosition`; `QuestService` wertet `zoneId` seit Prompt 3 aus. **Editor-Reihenfolge:** Setup Map Landmarks (falls noch nicht) → **Bake Reef Zones** → **Bake Reef Map** → **Setup Inventory Panel** (Zonen-Overlay + Legende) → **Setup Zone UI** (`Assets/Editor/ZoneSceneSetup.cs`: Banner am HUD-Canvas ersetzen, „ReefZoneSystem“ mit `ReefZoneManager` + `ZoneEntryBannerController` wiederverwenden/anlegen, `GameLifetimeScope._zoneMap` zuweisen) → Szene speichern. Tests: `ReefZoneBuilderTests`, `ReefZoneNamingTests`, `ReefZoneServiceTests`, `ZoneEntryBannerPresenterTests`. Offen: Menüs im Editor ausführen, Schwellen in `ReefZoneBakeSettings` am echten Terrain auf 6–10 Zonen tunen, Play-Test
- **[DONE, Code]** Riff-Tauschstationen + Setzlinge — gesammelter Müll ist Währung, die vier `MapLandmark`-Riffe sind Tauschorte (Müll → Korallen-Setzlinge), Pflanzen verbraucht Setzlinge. **Setzlinge (Core):** `ICoralSeedlingService`/`CoralSeedlingService` (pure C#, Bestand je `CoralType`, `Add`/`TrySpend`/`Reset` → Startvorrat, `OnSeedlingsChanged`), Startvorrat aus `CoralSeedlingConfig` (`Assets/Settings/CoralSeedlingConfig.asset`, `GameLifetimeScope._seedlingConfig`; fehlt es: 5× BubbleCoral). `CoralPlantHandler` pflanzt nur mit Setzling des gewählten Typs (`TrySpend` vor `SpawnCoralAt`), sonst roter Cursor + `IHUDService.ShowNotification` („Keine Blasenkoralle-Setzlinge – tausche Müll an einem Riff“, gedrosselt); gesperrte Typen bleiben gesperrt (Freischaltung = Story-Gate, Setzling = zusätzliche Bedingung); `TerrainSpawner`-Spawns kosten nichts. `CoralRingInventory`: „×n“ unter jedem Slot (eigene TMP-Objekte), 0 Setzlinge = grau-blau getönt in normaler Größe (`InventoryTheme.seedlingEmptyTint`), gesperrt bleibt fast schwarz + verkleinert; schließt auch beim Tauschmenü. Übersicht: neuer Abschnitt „Setzlinge“ in `PlayerStatsPanel` (`BuildSeedlingList`/`SetSeedlingCount`). **Müll ausgeben:** `ITrashCollectionService` trennt Statistik und Bestand — `Counts`/`TotalCount`/`GetCount` = Lebenszeit (sinkt nie), `HeldCounts`/`TotalHeld`/`GetHeld` = Bestand, `CanSpend`/`TrySpend(IReadOnlyList<(trashId, amount)>)` atomar (alles oder nichts, gleiche Sorte mehrfach wird addiert, über mehrere Keys gleicher Sorte abgebucht), `OnHeldCountChanged`; alle Vergleiche über `TrashId.Matches` (auch `GetCount` summiert jetzt). Entscheidung je Stelle: HUD-Leiste `TrashCollectionPanel` zeigt den **Bestand** (Punch nur bei Zuwachs); Sammlung-Reiter (`CollectionPresenter`) und Übersicht „Müll gesammelt“ bleiben Lebenszeit (Übersicht liest jetzt alle Katalog-Zeilen neu, weil die Event-ID die gesammelte Schreibweise trägt). **Angebote (Config):** `ReefTradeOffers` (SO je Riff: `stationId`, `tagline`, `offers` als `TradeOffer` = 1–3 `TradeInput` (trashId + Menge) → `rewardType` × `rewardAmount`, `conditions` (alle müssen gelten: `CoralUnlocked`, `WellnessAtLeast`), `stockPerSession` 0 = unbegrenzt). Defaults (`Riff → Setup Reef Trade`, nur Sorten, die in Riff.unity spawnen: becher, strohhalm, fass, random): Gelbes Riff „Günstiger Einstieg“ (2 Becher / 3 Strohhalme → 1 Blasenkoralle, 2 Becher + 2 Strohhalme → Wildkoralle), Blaues Riff „Schweres Metall“ (1 Fass → 2 Blasen, 2 Fässer → Baumkoralle, 3 Fässer + 2 Sonstiges → 3 Baum), Violettes Riff „Sammlerriff“ (3 Sonstiges → Wildkoralle, Becher + Strohhalm + Fass → Geweih, Bündel → 2 Geweih), Rotes Riff „Prestige“ (4 Fässer + 4 Becher + 3 Strohhalme bzw. 6 Sonstiges + 3 Fässer → 1 Rote Koralle, ab Wellness 1,6, Bestand 3 bzw. 2). Wild/Baum/Geweih/Rot verlangen zusätzlich die Freischaltung des Typs. **Regeln:** `ReefTradeService` (Core, pure C#, `IReefTradeService`): Sitzung (`Open`/`Close`, nur eine Station offen), `Evaluate` → `TradeOfferAvailability` mit Grund in fester Reihenfolge SoldOut → WellnessTooLow → CoralLocked → NotEnoughTrash (erste fehlende Eingabe), `GetRemainingStock` (−1 = unbegrenzt, gezählt je `stationId/offerId`, Szenen-Reload setzt zurück), `TryTrade` (bucht ab, schreibt gut, `OnTradeCompleted`). **Interaktions-Priorität (eine Stelle):** E liest nur noch der `InteractionDirector` (Gameplay, pure C#, `RegisterEntryPoint`); alles, was E erreicht, implementiert `IInteractable` (`Kind`, `TryGetReach(playerPos, out distance)`, `SetFocused`, `Interact`) und meldet sich bei `IInteractionService` an (`InteractionService`, Core). Auswahl `InteractionService.Select` nach `InteractionPriority` (Core): höherer Rang gewinnt, gleicher Rang → näher; `StoryQuestGiver` = `QuestCourier` = 1 > `TradeStation` = 0 — ein Quest-Tier in seiner (3-m-)Reichweite gilt als näher als die Riff-Fläche. Nur der fokussierte zeigt seinen Hinweis (`QuestNpcHandler` „[E] Sprechen“, Station „E – Tauschen“). Gesperrt, solange Bewegung gesperrt ist oder Dialog/Tauschmenü laufen. **Für Prompt 4:** Kurier-Tiere implementieren `IInteractable` mit `InteractionKind.QuestCourier` und registrieren sich in `Start` (Injection kommt nach `OnEnable`) — keinen eigenen E-Handler bauen; Story-Krabbe vs. Kurier entscheidet `InteractionPriority.Beats` bzw. ein Einstiegsknoten. **Für Prompt 3:** Setzling-Belohnung über `ICoralSeedlingService.Add(type, n)`. **Station (Gameplay):** `ReefTradeStation` (MB auf der Riff-Gruppe, `[RequireComponent(MapLandmark)]`, `IReefTradeStation` + `IInteractable`, statische Registry `Active`): Reichweite `_interactRadius` (6 m) um `MapLandmark.CalculateBounds` (Blocker-Cubes ausgefiltert), nur wenn `ReefTradeController.IsReady` und Angebote da; World-Space-Hinweis „E – Tauschen“ schwebt an der dem Spieler nächsten Kante (eigenes Root-Objekt, damit das Label nicht in die Landmark-Bounds eingeht). **Menü:** `ReefTradeController` (MB auf „ReefTradeSystem“, Build-Callback-Injection) baut `ReefTradePresenter` (pure C#: Zeilen aus Station + Bestand, Grund-Texte „Zu wenig Becher“ / „Ab Wellness 1,6“ / „Noch nicht freigeschaltet“ / „Ausverkauft“, „Noch n×“, Auswahl startet beim ersten leistbaren Angebot, W/S zyklisch, Leertaste/Enter tauschen, Esc/Tab/I schließen, Taste des Öffnens wird einen Frame ignoriert, aktualisiert bei Bestand-/Setzling-/Wellness-/Unlock-Änderung), sperrt Bewegung (Freigabe einen Frame nach dem Schließen), zeigt Notification „3× Baumkoralle-Setzling erhalten“ + `IFeedbackService.PlayPickupFeedback` am Spieler. `ReefTradePanel` (`IReefTradeView`, CanvasGroup-Fade unscaled) + `ReefTradeOfferView` (gepoolte Zeile: Eingabe-Icons „Bestand/benötigt“ rot bei Mangel, », Belohnungs-Icon × Anzahl + „Bestand n“, Button „Tauschen“ bzw. deaktiviert mit Grund, Hover wählt). Neue Theme-Felder `trade*` + `seedlingEmptyTint`. Während offen: Inventar-Toggle (`HUDController.CanToggleInventory`: öffnen nur bei freier Bewegung), Dialog/E, Zonen-Banner und Korallen-Ring gesperrt. **Karte:** gebackene Glyphe `ReefMap_Trade.png` (zwei Pfeile im Ring, `ReefMapBaker.DrawTradeMarker`) als `MapMarkerKind.TradeStation` unter jedem Riff-Namen (Pivot-Versatz, bleibt beim Zoom gleich weit weg), Legenden-Zeile „Tauschstation“. **Editor-Reihenfolge:** Setup Map Landmarks (falls noch nicht) → **Setup Reef Trade** (`Assets/Editor/ReefTradeSetup.cs`: Angebots-Assets `Assets/Settings/ReefTrade/ReefTrade_{Gelb,Blau,Violett,Rot}.asset` nur anlegen, nie überschreiben; `CoralSeedlingConfig.asset`; `ReefTradeStation` an Riff_gelb/blau/lila/rosa; `ReefTradePanel` am HUD-Canvas ersetzen; „ReefTradeSystem“ wiederverwenden) → **Bake Reef Map** (Tausch-Glyphe) → **Setup Inventory Panel** (Legende + Setzling-Abschnitt) → Szene speichern. Tests: `TrashCollectionServiceTests`, `CoralSeedlingServiceTests`, `ReefTradeServiceTests`, `ReefTradePresenterTests`, `InteractionServiceTests`. Offen: Menüs im Editor ausführen + Play-Test; Baum- und Rote Koralle haben noch keine Freischaltung im Code (Baum nur per Quest-`rewardUnlock`, Rot gar nicht) → deren Angebote zeigen „Noch nicht freigeschaltet“, bis der Wellness-Unlock (siehe Korallen-Freischaltung) umgesetzt ist
- **[DONE, Code]** Prozedurale Quests aus dem Riff-Zustand — das Spiel erzeugt zur Laufzeit Zonen-Säuberungen (`TrashZoneClear` mit `zoneId`) und Müll-Schwemmen (`TrashTypeCollect`), belohnt mit Setzlingen. **Mehrere aktive Quests:** `IQuestService` führt bis zu `QuestSlots.Total` = 3 aktive Quests: 1 Story (`QuestOrigin.Story`, Default aller bestehenden Assets) + 2 prozedural (`QuestOrigin.Procedural`). Entscheidung: `ActiveQuest` ist **entfernt** statt umgedeutet — `ActiveQuests` (Story zuerst) + `ActiveStoryQuest` (Story-Slot) + `IsActive(quest)`/`CanStart(quest)`/`HasFreeSlot(origin)`/`GetProgress(quest)`; ein stilles Umdeuten von `ActiveQuest` hätte jede Stelle, die „irgendeine Quest läuft“ meinte, unbemerkt falsch gemacht, so meldet der Compiler jeden Aufrufer. Fortschritt zählt für jede passende aktive Quest (re-entrant, ein Listener darf dabei Quests starten/abschließen). `DialogConditionEvaluator`: `NoActiveQuest` = Story-Slot frei, `QuestAvailable` = `CanStart` (nicht gestartet + Slot frei), `QuestActive` = `IsActive`. Die Story-Kette der Krabbe verhält sich wie vorher (Story-Slot = früheres „eine Quest“), prozedurale Quests blockieren sie nicht. Neu: `AssignGiver` (Prompt 4: das überbringende Tier), `Withdraw` (nur `Available`, feuert `OnQuestWithdrawn`), `CompleteQuest` (vorzeitig, zahlt aus). **Zonen-Filter:** `TrashPickupHandler.OnTrashCollected` liefert `(trashId, Position beim Aufheben)` (nicht beim Verschwinden vor der Kamera), `QuestEventRelay` löst über `IReefZoneService.GetZoneIdAt` die zoneId auf, `NotifyTrashCollected(trashId, zoneId)` wertet `QuestDefinition.zoneId` für `TrashZoneClear` **und** `TrashTypeCollect` aus (case-insensitiv, leer = überall; Müll außerhalb jeder Zone zählt nur für Quests ohne Zone). **Belohnung:** `QuestDefinition.rewardSeedlingType`/`rewardSeedlingAmount` zusätzlich zu `rewardUnlock`, ausgezahlt an genau einer Stelle (`QuestService.Complete`, vor `OnQuestCompleted`, damit Listener den neuen Bestand sehen) über `ICoralSeedlingService.Add` (optionaler dritter Konstruktor-Parameter). **Generator (Core):** `ReefConditionSnapshot` (Value Object: `ZoneCondition` je Zone mit TrashCount/Cleanliness/Geologie/Tiefe, `TrashTypeCondition` je trashId mit Anzahl + Hotspot-Zone, gleiche Sorte verschiedener Schreibweise zusammengefasst, Wellness) wird vom Gameplay-Adapter `ReefConditionSampler` (`IReefConditionSource`) aus `IReefZoneService` + `TrashPickupHandler.Active` erzeugt. `ProceduralQuestGenerator.FindCandidates` → `ProceduralQuestCandidate`s, dringlichste zuerst (Dringlichkeit ≥ 1): Zone bei `TrashCount ≥ zoneMinTrash` und `Cleanliness ≤ zoneMaxCleanliness`, Ziel = Anteil × Müll, auf min/max geklemmt und **nie über dem vorhandenen Müll** (liegt weniger als das Minimum, keine Quest); Schwemme, wenn der Anteil einer Sorte ≥ `floodShareFactor` × Durchschnittsanteil je Sorte ist (nur bei ≥ 2 Sorten) oder ≥ `floodAbsoluteCount` Teile liegen. Belohnung = Stufe nach Zielmenge (`rewardTiers`), CoralType zufällig aus `rewardCoralTypes`, **nur freigeschaltete** (`ICoralUnlockService`; ohne freigeschalteten Typ keine Setzlinge). RedCoral steht in der Liste, kommt aber erst mit einem Freischalt-Weg vor (Lücke aus Prompt 2 bleibt offen). `CreateQuest` baut die `QuestDefinition` per injizierbarer Factory (Default `ScriptableObject.CreateInstance`, Tests nutzen den Runner-Ersatz), `questId` `proc_zone_<zoneId>_<n>` / `proc_trash_<trashId>_<n>`, Text über `ProceduralQuestText` (Core darf den Gameplay-`QuestObjectiveFormatter` nicht nutzen; der Formatter zeigt ihn als Beschreibung und hängt die Zone ans Ziel). Tuning in `ProceduralQuestConfig` (`Riff → Setup Procedural Quests` legt `Assets/Settings/ProceduralQuestConfig.asset` an, ohne bestehendes zu überschreiben, und weist es `GameLifetimeScope._proceduralQuestConfig` zu; ohne Asset gelten dieselben Defaults + Warnung). **Director:** `ProceduralQuestDirector` (pure C#, getickt von `QuestEventRelay`): Wartung jede Sekunde (`MaintenanceInterval`), neue Angebote alle `checkInterval` (10 s, erstes nach 10 s), höchstens ein Angebot je Check, `globalOfferSpacing` (30 s) zwischen Angeboten, `pending + aktiv ≤ QuestSlots.Procedural` (2), keine zweite Quest für dieselbe Zone/Sorte (`SourceKey`), Cooldown `sourceCooldown` (120 s) nach Verfall/Abschluss, `declineCooldown` (240 s) nach Ablehnen. Angebote verfallen nach `offerLifetime` (180 s) oder sobald die Ursache weg ist; Regeln an einer Stelle in `ProceduralQuestRules`: Angebot zurückgezogen, wenn Zone/Sorte weniger Müll hält als die Zielmenge; angenommene Zonen-Quest wird abgeschlossen (inkl. Belohnung), sobald ihre Zone sauber ist (`CleanZoneTrashCount` = 0). Angebote stehen als `Available` mit Geber-Name (`AnimalTypeNames` des bevorzugten Tiers) im Questlog und verlassen es beim Rückzug. **Schnittstelle für Prompt 4 (stabil):** `IProceduralQuestService`: `PendingOffers`, `ActiveOffers`, `OnQuestOffered`, `OnOfferAccepted`, `OnOfferWithdrawn` (Grund in `QuestOffer.WithdrawReason`: Expired/CauseResolved/Declined), `OnOfferCompleted`, `Accept(offer)` (startet die Quest, false wenn nicht mehr offen), `Decline(offer)` (zieht zurück + Cooldown), `FindOffer(quest)`. `QuestOffer` (öffentlicher Konstruktor für Tests): `Quest`, `Kind` (ZoneCleanup/TrashFlood), `SourceKey`, Fakten für Dialog-Texte `ZoneId`/`ZoneName`/`Geology`/`GeologyName`/`ZoneDepth` (bei Schwemmen die Hotspot-Zone, die Quest zählt trotzdem überall), `TrashId`/`TrashName`, `Amount`, `AvailableAtOffer`, `RewardType`/`RewardAmount`/`RewardText`, `PreferredGiver` (`AnimalType`, Mapping `ProceduralQuestConfig.zoneGivers`: Sandbank/Geröllfeld → Krabbe, Riffsaum → Schildkröte, Sandebene/Felsplateau → Mantarochen, Abbruchkante/Tiefe Rinne → Hai; Schwemme → `floodGiver` Schildkröte), `OfferedAt`, `Urgency`, `State`. Den Geber im Questlog setzt der `QuestCourierDispatcher` mit `IQuestService.AssignGiver`. **Fallback (entfernt):** der Übergang `ProceduralQuestOfferFallback` (Notification + Taste J) ist mit den Kurier-Tieren samt `IInputService.IsQuestOfferAcceptTriggered` gelöscht. **UI:** Questlog markiert prozedurale Quests mit Kompass (`InventoryTheme.iconMap`) und zeigt „Zone: …“; Übersicht listet alle aktiven Quests (`PlayerStatsPanel.SetActiveQuests`, Balken = erste); Karten-Notiz listet alle aktiven Quests; Ziel-Zonen aktiver Zonen-Quests erscheinen auf der Karte auch bei ausgeschalteter Zonen-Ebene, größer und in `InventoryTheme.mapQuestZoneInk` (`MapMarker.questTarget`). **Editor:** `Riff → Setup Procedural Quests` (optional, danach Szene speichern). Tests: `ProceduralQuestGeneratorTests`, `ProceduralQuestDirectorTests`, erweitert `QuestServiceTests` (Slots, Mehrfach-Fortschritt, Zonen-Filter, Belohnung, Withdraw, CompleteQuest) und `DialogConditionEvaluatorTests`. **[FIXED]** der Wellness-0-Reset zerstörte allen Müll und schloss damit angenommene Zonen-Quests samt Belohnung ab — jetzt `WithdrawAll(ReefReset)` vor dem Zerstören (siehe Kurier-Tiere). Offen: Play-Test, Schwellen am echten Riff tunen
- **[DONE, Code]** Quest-Tiere kommen auf dich zu + Dialoge über alle Tiere — Krabbe, Schildkröte, Mantarochen und Hai überbringen prozedurale Angebote: das passende Tier schwimmt zum Spieler, spricht ihn an und bietet die Quest in einem Dialog in seiner Stimme an; die Story-Kette der Krabbe bleibt. **Wer überbringt:** `QuestCourierDispatcher` (Gameplay-EntryPoint, ersetzt `ProceduralQuestOfferFallback`) reiht jedes `OnQuestOffered` ein und tickt `QuestCourierDispatch` (pure C#) mit `AnimalQuestGiver.Active`: bevorzugt `QuestOffer.PreferredGiver`, sonst das freie Tier nächst am Spieler; ein Tier trägt genau ein Angebot (offen oder angenommen, bis Abschluss/Rückzug); Fairness: wer die letzten `MaxConsecutive` = 2 Angebote bekam, wird übersprungen, solange ein anderes frei ist; ohne freies Tier wartet das Angebot; verschwindet ein Tier (Despawn), geht sein offenes Angebot zurück in die Warteschlange. „Gespawnt“ heißt hier: das Tier hat einen aktiven `AnimalQuestGiver` — so zählen auch der Szenen-Hai und die Szenen-Krabbe, die `IAnimalSpawnService` nicht kennt. Bei Zuteilung: `IQuestService.AssignGiver(quest, „Schildkröte Selma“)` + Notification „Schildkröte Selma möchte mit dir sprechen“. **`AnimalQuestGiver`** (MB auf jedem Tier-Prefab, `IQuestCourier` + `IDialogParticipant` + `IQuestGiver` + `IInteractable` mit `InteractionKind.QuestCourier`, meldet sich in `Start` bei `IInteractionService` an): „!“ über dem Tier (gebackenes `ReefMap_QuestGiver.png` als Billboard mit leichtem Wippen, sonst TMP-„!“), solange das Angebot offen ist; auf der Karte hervorgehobener Quest-Geber-Marker (`ReefMapPresenter`); in Reichweite (Halteabstand + `talkReachMargin`) „E – Sprechen“. Gemeinsames mit `QuestNpcHandler` liegt in `QuestGiverRig` (LookTarget, Label mit Skalierungs-Ausgleich, „!“, Billboard). **Annähern:** `AnimalSteering` hat einen Modus `AnimalApproach` (Ziel, Halteabstand, Tempo-Faktor, Kreisen): Ziel = Spieler, Ausweichen + Overlap-Exit + Stuck-Escape bleiben aktiv, keine Leine zum Home, lineares Abbremsen über max(Halteabstand, 2 × Wenderadius, 2,5 × Tempo × SmoothTime), Ankunft mit Hysterese, die den SmoothDamp-Bremsweg vorwegnimmt (kein Überschießen), am Ziel stehen + zum Spieler drehen; `circleWhenArrived` kreist stattdessen langsam auf der Tangente. `AnimalMovementBase.Approach/StopApproach/Attend` (Attend = still halten + anschauen, im Dialog und während der Spieler beschäftigt ist) übersteuern die Species-Hooks; `CrabMovement` läuft auch beim Annähern seitwärts und dreht sich erst am Ziel. `QuestCourierConfig` (`Assets/Settings/QuestCourierConfig.asset`, `GameLifetimeScope._questCourierConfig`, ohne Asset Defaults): `approachStartRange` 45 m (kein Verfolgen über die Karte), `giveUpSeconds` 45, `giveUpDistance` 60 m, `talkReachMargin` 3 m, `thanksNearDistance` 20 m, `speechSeconds` 6; je Tierart `CourierProfile` (Halteabstand + × Bounds-Radius, Tempo, Kreisen): Krabbe 1,2 m + 1×, 1,5× Tempo; Schildkröte 2 m + 1,2×; Mantarochen 3 m + 1,2×, 0,8×, kreist; Hai 5 m + 1,3×, 0,6× (vorsichtig, großer Abstand). `QuestCourierApproach` (pure C#): wartet, bis der Spieler in Reichweite ist, gibt nach 45 s ohne Ansprechen oder bei > 60 m auf, die Uhr pausiert in Dialog/Inventar/Tauschmenü (das Tier wartet dann still). Nach dem Aufgeben wandert das Tier wieder, behält aber Angebot, „!“ und Karten-Marker; das Angebot steht weiter als „Verfügbar“ mit Geber-Namen im Questlog („[E] bei Hai Henrik annehmen“) bis zum Verfall. **Dialoge aus Vorlagen:** `ProceduralDialogBuilder` (Core, pure C#, Graph-Factory injizierbar) baut beim Ansprechen einen `DialogGraph`: Begrüßung → Anliegen (Zonen- bzw. Schwemme-Text) mit „Ich kümmere mich darum“ (`DialogAction.AcceptOffer`, Bedingung `QuestAvailable`) / „Was bekomme ich dafür?“ / „Wo genau?“ (Zone, Geologie, Tiefe; Kamera Wide; nur mit Zone) / „Gerade nicht“ (`DeclineOffer` → Decline-Cooldown); Belohnung und Wo zeigen danach dieselben Antworten (dieselben Option-Instanzen, also ausgegraut); angenommene Angebote starten auf der Zwischenstand-Zeile, abgeschlossene auf Dank. Neue Aktionen nur über die Aktionstabelle in `DialogService` (`AcceptOffer`, `DeclineOffer`, `FocusOffer`; `DialogService` bekommt `IProceduralQuestService` als optionalen dritten Parameter). `AnimalPersonality` (SO, Core/Config): Sprechername, Ton, je `DialogSituation` (Greeting, ZoneConcern, FloodConcern, Reward, Where, Accepted, Declined, Progress, Thanks) 3–4 Zeilen mit `{zone}` `{geology}` `{depth}` `{trash}` `{amount}` `{reward}` `{name}` `{progress}` `{remaining}`; `DialogLinePicker` wählt zufällig, nie zweimal hintereinander dieselbe; fehlt ein Asset oder eine Situation, gilt `AnimalPersonalityDefaults` (Krabbe Kalle knapp/praktisch, Schildkröte Selma weise/ruhig, Mantarochen Mira poetisch/mystisch, Hai Henrik grummelig-fürsorglich). Zonen-Namen tragen ihre Adjektivendung, daher stehen sie in den Zeilen in Anführungszeichen statt hinter einem Artikel. **Nach Abschluss:** ist das Tier ≤ 20 m entfernt, sagt es die Dank-Zeile über sich (Label, 6 s), sonst Notification „Schildkröte Selma: …“. **Story-Krabbe:** trägt sie zusätzlich `AnimalQuestGiver`, meldet sich dieser nicht als Interactable an (eine Krabbe, ein E-Handler); `QuestNpcHandler.Interact` baut bei vorhandenem Angebot per `ProceduralDialogBuilder.Combine` einen Graphen mit Einstieg `offer_chooser`: „Über die Aufgabe von vorhin …“ → Story-Graph, „Du hast noch etwas anderes?“ → `DialogAction.FocusOffer` (`IDialogTopicHost`) schaltet `CurrentQuest` auf das Angebot, bis der Dialog endet; ist die Story-Kette fertig, geht es direkt ins Angebot. Interaktions-Priorität bleibt allein `InteractionPriority` (Story = Kurier = 1 > Tausch = 0). **Kamera:** große/schwimmende Tiere — `DialogShotMath.CloseUpDistance` deckelt den Close-up-Abstand bei `closeUpMaxSeparation` × Abstand der beiden (sonst stünde die Kamera beim Hai hinter dem Spieler) und weitet dafür das FOV (gleiche Bildgröße, bis `maxFov` 70°); `FitFov` weitet das Over-Shoulder-FOV, bis der NPC höchstens `overShoulderMaxFill` × halbe Bildhöhe füllt; für Krabbe/Spieler ändert sich nichts. Höhe über Grund regelt weiter `KeepAboveTerrain`, Tiere halten im Dialog still (`Attend`). **Bugfix aus Prompt 3:** Der Wellness-0-Reset (`RiffGameLoop.ResetAfterDelay`) ruft vor dem Zerstören des Mülls `IProceduralQuestService.WithdrawAll(OfferWithdrawReason.ReefReset)` — einzige Stelle der Regel ist `ProceduralQuestDirector.WithdrawAll`: offene Angebote zurückgezogen, angenommene über das neue `IQuestService.Abandon` (aktiv → raus aus Log und Slot, keine Belohnung, `OnQuestWithdrawn`) beendet, beide mit `OnOfferWithdrawn` + `sourceCooldown`; der Dispatcher meldet das einmal („Das Riff wurde zurückgesetzt – offene Aufgaben sind verfallen.“). **Editor:** `Riff → Create Animal Personalities` (`Assets/Editor/AnimalPersonalitySetup.cs`: `Assets/Settings/AnimalPersonalities/{Crab,Turtle,MantaRay,Shark}Personality.asset` aus den Defaults, bestehende bleiben) → `Riff → Setup Animal Quest Givers` (`Assets/Editor/AnimalQuestGiverSetup.cs`: `QuestCourierConfig.asset` anlegen/zuweisen; jedes Prefab in `Assets/Art/Animals` mit `AnimalMovementBase` am Root — crab/ray/turtle Variant — bekommt `AnimalQuestGiver` mit Tierart aus der Bewegungsklasse, Persönlichkeit, `DialogLookTarget`, `CourierLabel`, `QuestAlert`; Szenen-Tiere ohne solches Prefab, also der Hai, bekommen es als Szenen-Override; Label/„!“ werden ersetzt, nichts verdoppelt) → Szene speichern. Voraussetzung: Setup Dialog UI (ohne `DialogController.IsReady` nimmt kein Tier Angebote an, sie warten bis zum Verfall) und Bake Reef Map (für das „!“-Sprite). Tests: `ProceduralDialogBuilderTests` (Platzhalter für alle Tiere, Fakten, Aktionen/Bedingungen, alle Pfade enden, Combine, Zeilen-Picker), `ProceduralDialogFlowTests` (Annehmen/Ablehnen/Zwischenstand/Story-Wahl durch `DialogService` + Director), `QuestCourierDispatchTests` (bevorzugter Typ, Nächstes, Kapazität 1, Warten, Fairness, Despawn), `AnimalApproachTests` (Hai/Krabbe erreichen Halteabstand ohne Überschießen, Mantarochen kreist, Wand wird umschwommen, Aufgeben nach 45 s / beim Wegschwimmen, Pause bei beschäftigtem Spieler), `DialogShotMathTests` (CloseUpDistance, FitFov — ohne Rotation testbar), `ProceduralQuestDirectorTests.WithdrawAll_ReefReset_…`, `QuestServiceTests.Abandon_…`. Offen: Menüs ausführen + Play-Test (Halteabstände/Tempo am echten Hai/Mantarochen prüfen); Story-Ketten für Schildkröte/Mantarochen gibt es weiterhin nicht
- **[DONE, Code]** Müll übers ganze Riff + diversere Müllsorten — **Verteilung:** `TrashSpawnerScript` sitzt nicht mehr auf `FishPlayer` (spawnte bei Spieler ± 5 m, 20 m hoch), sondern auf dem eigenen Szenen-Objekt `TrashSpawnSystem`; die Position kommt aus `TrashSpawnPlacement` (Core, pure C#): Punkte gleichverteilt über `Terrain.activeTerrain` (minus `edgeMarginFraction` 5 % je Rand), mit Zonen nur Punkte in einer Zone (`IReefZoneService.TryGetZoneAt`) → jede Zone bekommt Müll proportional zu ihrer Fläche, konkave Zonen ohne Sonderfall; leichter Bias zu vermüllten Zonen per Rejection (Gewicht `1 + litteredZoneBias × (1 − Cleanliness)`, Default 1 → stark vermüllt bis 2× je m², ermöglicht Hotspots/Schwemmen); Mindestabstand `minPlayerDistance` 15 m (XZ) zum Spieler; Höhe `heightAboveGroundMin/Max` 3–8 m über `SampleHeight`, die Prefabs sinken per Rigidbody (Schwerkraft, Drag 0) ab; Zufalls-Y-Drehung. Drop-Probe im Spawner: kein Spawn in/über einem Nicht-Terrain-Collider (CheckSphere + Raycast nach unten, Trigger ignoriert) — sonst blieben Teile auf den unsichtbaren Blocker-Cubes der Riff-Gruppen liegen. Best effort: nach `maxAttempts` (48) gilt der gültige Punkt am weitesten vom Spieler, nie wird ein Spawn ausgelassen. Ohne Zonen-Asset: ganze Terrain-Fläche mit Randabstand; ohne Terrain: ±30 m um das Spawner-Objekt. `GetScore()`, `_container.InjectGameObject` und die Bindung `RegisterComponentInHierarchy<TrashSpawnerScript>` bleiben (das Objekt wird in der Hierarchie gefunden, egal wo); `CoralPlantHandler`/`RiffGameLoop` hingen nie an der Spielerposition. **Sorten:** `TrashSpawnConfig` (`Assets/Settings/TrashSpawnConfig.asset`, Core/Config) mit einer `TrashSpawnSort` je trashId (Gewicht + Prefab-Varianten), `Pick` = erst Sorte nach Gewicht, dann Variante gleich wahrscheinlich (sieben Fass-Varianten machen Fässer nicht häufiger). Default-Gewichte: becher/strohhalm/random 3, fass 2, pylon/absperrung/stuhl 1, tisch 0,7 — bewusst so, dass der häufigste Anteil (~20 %) unter `floodShareFactor` 1,75 × Durchschnitt (8 Sorten → 21,9 %) bleibt, sonst wäre Kleinplastik eine Dauer-„Schwemme“. Ohne Config: alte Liste `objectsToSpawn`, gleich wahrscheinlich. **Prefabs:** `TrashCollectionSetup` nimmt neu `Barrels/Set_1/.../Dirt/Barrel_03` (fass) und `Concrete Barrier/barrier_warning` (gleiches Mesh wie `barrier_plastic`, daher Variante von `absperrung`, keine eigene Sorte) auf; ergänzt fehlende `TrashPickupHandler` + `TrashHighlight` + Rigidbody + (falls kein Collider) BoxCollider; skaliert Varianten einer Sorte auf die Größe des ersten Prefabs (= Icon), wenn sie um mehr als ×1,5 abweichen (sichtbare Meshes, Root-Skalierung inkl.; meldet jede Änderung); `TrashCollectionSetup.TrashTypes` ist die einzige Quelle der Sorten. Die Warnung „gespawntes Prefab ohne/mit unkatalogisierter trashId“ prüft jetzt die Sorten der zugewiesenen `TrashSpawnConfig` (auch trashId ≠ Sorte) + die Fallback-Liste. Tauschangebote (`ReefTrade_*`) nutzen weiter nur becher/strohhalm/fass/random — neue Sorten brechen nichts; Wellness zählt Müllobjekte, nicht Sorten. **Editor:** `Riff → Setup Trash Spawner` (`Assets/Editor/TrashSpawnerSetup.cs`): legt `TrashSpawnConfig.asset` an (bestehendes behält Gewichte + Platzierung, nur Prefab-Listen werden aufgefrischt, fehlende Sorten mit Default-Gewicht ergänzt; nur Prefabs, deren Handler die passende trashId trägt), entfernt den Spawner vom FishPlayer, legt/verwendet `TrashSpawnSystem`, übernimmt die alte Prefab-Liste als Fallback, setzt `_config` + `_player`, prüft die trashIds. **Editor-Reihenfolge:** Setup Trash Collection → **Setup Trash Spawner** → Szene speichern. Tests: `TrashSpawnPlacementTests` (in Zonen/nie in zonenloser Fläche, Verteilung nach Fläche, Bias, Mindestabstand, unerreichbarer Abstand, Höhe, Drop-Probe, Fallback ohne Zonen/Service) + `TrashSpawnConfigTests` (Gewicht je Sorte statt je Variante, alle Varianten, leere/0-Gewicht-Sorten, null, FindSort). Offen: Menüs im Editor ausführen + Play-Test (Größen der neuen Prefabs relativ zum Spieler, Spawn-Dichte bei 100+ m Terrain prüfen); `.unitypackage`s in `Assets/ThirdParty/Müll_gehirnkoralle_Staubsauger/` nicht importiert
- **[TODO]** Object Pool für Trash-Prefabs ([#2](https://github.com/flrnbr1998/PS__TiltFive_Riff/issues/2))
- **[TODO]** CI/CD-Pipeline ([#4](https://github.com/flrnbr1998/PS__TiltFive_Riff/issues/4))
- **[TODO]** Persistent Data (Highscores, freigeschaltete Korallen-Typen)
- **[TODO]** Schildkröte + Mantarochen als Story-Quest-Geber (je 3 Quests, Quest-Kette pro Zone) — prozedurale Angebote überbringen sie schon (Kurier-Tiere)
- **[TODO]** StaghornCoral + RedCoral (Prestige) freischalten via Quests (benötigt `ICoralUnlockService` aus Phase 1)
- **[DONE, Code]** Tier-Persönlichkeit — `AnimalPersonality` je Tierart mit 3–4 Zeilen je Dialog-Situation (Krabbe knapp/praktisch, Schildkröte weise/ruhig, Mantarochen poetisch/mystisch, Hai grummelig-fürsorglich), genutzt von den prozeduralen Dialogen; die statischen Story-Graphen bleiben handgeschrieben
- **[TODO]** Collectibles: Meeresschutt-Bestimmungsbuch (benötigt Persistent Data)
- **[TODO]** Kooperierende Tiere: Mantarochen boosted Wellness passiv (+0.05/min bei Wellness ≥ 1.6)

---

## Kurs-Anforderungen (GT7 Week 5)

### Abgabe-Termine
| Abgabe | Datum | Woche | Gewicht |
|--------|-------|-------|---------|
| Deliverable 1 | **08.01.2027** | Week 12 | 40 % |
| Deliverable 2 | **05.02.2027** | Week 16 | 60 % |

**Deliverable 1:** Core gameplay, Replayability, Architecture (VContainer/DI), Clean Code/SOLID, Git + GitHub Project Board  
**Deliverable 2:** UI/Animations/Juice, Meta-Game/Persistent Data, CI/CD, optional: Remote Config, Analytics/A-B-Tests

### Design Patterns (GoF → Unity-Mapping)

| Pattern | Kategorie | Unity-Umsetzung in diesem Projekt |
|---------|-----------|-----------------------------------|
| Singleton | Creational | `AudioManager` (FMOD-Wrapper); **vermeiden** für neue Services → DI bevorzugen |
| Prototype / Factory | Creational | Prefabs + `Instantiate()` in `TerrainSpawner` / `TrashSpawnerScript` |
| Object Pool | Creational | Noch nicht implementiert — sinnvoll für Trash-Prefabs bei hohem Spawn-Rate |
| Component | Structural | MonoBehaviours als Komponenten-Komposition |
| Observer | Behavioral | `IWellnessService.OnScoreChanged` (C# Event), VContainer-Injection statt UnityEvents |
| Command | Behavioral | Pickup-Aktion in `PickupInputHandler` / `TrashPickupHandler` |
| State | Behavioral | `ReefStateService` — `ReefState` enum (Degraded/Recovering/Restored) steuert Tier-Spawn |
| Strategy | Behavioral | `IHighlightable` — austauschbare Highlight-Implementierung für TrashHighlightHandler |

Ressourcen: [Game Programming Patterns](https://gameprogrammingpatterns.com/contents.html) · [Unity SOLID eBook](https://unity.com/resources/design-patterns-solid-ebook)

### Domain Driven Design (DDD)

Das Projekt folgt einem layered DDD-Ansatz:

- **Ubiquitous Language:** Begriffe aus dem Riff-Domänen-Modell konsequent in Code verwenden: `Wellness`, `Coral`, `Trash`, `Bleach`, `Recolor`, `Zone`, `Cleanliness`, `Restoration`, `Degradation`, `Animal`, `Highlight`, `ReefState`, `Quest`, `Dialog`, `Unlock` — nicht `health`, `plant`, `garbage`, `region`, `dirty`, `fix`, `creature`, `task`, `popup`, `enable`
- **Entities:** Korallen- und Müll-GameObjects (haben Identität + Lebenszyklus); Riff-Zonen (`IReefZone`: Identität = `zoneId`, Zustand = TrashCount/Cleanliness; im `ReefZoneService` als private Klasse)
- **Value Objects:** `WellnessConfig` (unveränderliche Konfiguration)
- **Services:** `WellnessService`, `CoralColorEffectService`, `ReefStateService` — zustandsbehaftete Domain-Logik ohne UI
- **Events:** `OnScoreChanged` → löst Bleaching/Recoloring/Audio-Änderungen aus (Domain Event); `OnReefStateChanged` → steuert Tier-Rückkehr
- **Repository-Muster:** `TerrainSpawner` als Coral-Repository (kennt alle lebenden Korallen, gibt Score zurück); `ReefZoneManager` als Zone-Repository
- **Layered Architecture:** Core (Domain) → Gameplay/Audio/Input (Application) → Infrastructure/Assembly-CSharp (Composition Root)

Nächste Woche in der Vorlesung: **Event Storming + Physical Prototyping + Speccing**

---

## Code-Qualität (SOLID / KISS / DRY)

### Prinzipien im Überblick

| Prinzip | Status | Wichtigste Regeln |
|---------|--------|-------------------|
| **S** Single Responsibility | ✅ | `TerrainSpawner` aufgeteilt (→ `TerrainTextureQuery`); `RiffGameLoop` (Music + Score-Reset; Fog liegt jetzt bei `UnderwaterCameraEffect`) |
| **O** Open/Closed | ✅ | CoralGrowthBase-Hierarchie offen für Erweiterung per Subklasse |
| **L** Liskov | ✅ | Alle Subklassen von CoralGrowthBase substituierbar; StubAudioService vollständig |
| **I** Interface Segregation | ✅ | Kleine Interfaces (IWellnessService 2 Methoden, IInputService 2 Methoden) |
| **D** Dependency Inversion | ✅ | Alle Violations behoben; AudioManager als IAudioService via VContainer |

### Bekannte D-Verstöße (mit TODO markiert)

- `CoralGrowthBase.cs:129` — `CoralColorManager.RegisterColorable(this)` → muss über injected `IColorEffectService` laufen (hängt an [#1](https://github.com/flrnbr1998/PS__TiltFive_Riff/issues/1) — CoralColorManager erst in Unity aus Szene entfernen)

### Verbindliche Coding-Regeln

1. **Keine Editor-using in Runtime-Skripten** — nur in `Assets/Editor/` oder hinter `#if UNITY_EDITOR`
2. **Interfaces immer in `Core/Interfaces/`** — nie im Root oder in Gameplay-Ordnern
3. **Kein `FindObjectOfType<ConcreteType>()`** für injizierbare Services — `[Inject]` verwenden
4. **Kein Singleton-Zugriff** (`AudioManager.instance`, `FMODEvents.instance`) in neuen Scripts — IAudioService per DI
5. **Keine direkte MonoBehaviour-Abhängigkeit** in Services — nur Interface-Typen
6. **Private Felder:** `_camelCase`-Konvention (wie in `PlayerController.cs`)
7. **Keine Kommentare** außer bei nicht-offensichtlichem Why (Einschränkung, Workaround, Invariante)

### DRY-Checkliste

- **Camera-Zugriff:** `Camera.main ?? Camera.allCameras[0]` — an zentraler Stelle (CameraHelper) nicht duplizieren
- **Spawn-Logik:** Kein Copy-Paste zwischen Coral- und Trash-Spawner
- **PlayerControll.cs** — veraltet; `PlayerController.cs` ist der Ersatz. `PlayerControll1.cs` gelöscht (war vereinfachte Kopie ohne Terrain-Height-Sampling)

---

## Git

Aktiver Branch: `refactor/vcontainer-clean-arch`  
Main-Branch: `main` — vor Merge `git pull origin main` ausführen
