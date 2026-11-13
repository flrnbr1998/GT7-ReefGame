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
│   │                             IQuestService, ICoralUnlockService, ITrashCollectionService
│   │                             — [GEPLANT] IHUDService, IHighlightable, IFeedbackService,
│   │                             IAnimalSpawnService, IReefZone, IReefZoneService, IReefStateService
│   ├── Services/               — WellnessService (pure C#), CoralColorEffectService (MB),
│   │                             QuestService (pure C#), CoralUnlockService (pure C#),
│   │                             TrashCollectionService (pure C#)
│   │                             — [GEPLANT] ReefStateService (pure C#)
│   └── Config/                 — WellnessConfig (ScriptableObject),
│                                 CoralType (enum + CoralTypeResolver), QuestType (enum),
│                                 QuestDefinition (ScriptableObject), QuestDialog (ScriptableObject),
│                                 TrashCatalog (ScriptableObject: trashId → displayName + Icon)
│                                 — [GEPLANT] AnimalType (enum), ReefState (enum)
│
├── PS_TiltFive.Gameplay        — RiffGameLoop, PlayerController, TrashPickupHandler,
│                                 PickupInputHandler, TerrainSpawner, TrashSpawnerScript,
│                                 CoralGrowthBase + alle Subklassen, Tierbewegungen,
│                                 CoralPlantHandler, CoralRingInventory, QuestNpcHandler,
│                                 TrashCollectionPanel (uGUI: Icon + Anzahl je Müllsorte)
│                                 — [GEPLANT] HUDController,
│                                 TrashHighlightHandler, AnimalSpawnService,
│                                 ReefZone, ReefZoneManager, PickupFeedbackService
├── PS_TiltFive.Audio           — StubAudioService (Entwicklung/Test), AudioManager/FMODEvents (FMOD-Build)
├── PS_TiltFive.Input           — PCInputService (Keyboard + Maus)
│
└── Assembly-CSharp             — GameLifetimeScope, QuestEventRelay (Infrastructure/) —
                                  leitet TrashPickupHandler.OnTrashCollected, CoralPlantHandler.OnCoralPlanted
                                  und den Frame-Tick an IQuestService / ITrashCollectionService weiter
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
- `== 0` → alle TrashPickupHandler-Objekte werden nach 60s zerstört, Score reset auf 1.0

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
| `TrashZoneClear` | „Räume Zone Nord von 5 Plastikflaschen" | `OnTrashCollected` + Zone-Filter |
| `CoralPlant` | „Pflanze 3 BubbleCoral in Zone West" | `OnCoralPlanted` + Zone-Filter |
| `TrashTypeCollect` | „Sammle 2 Strohhalme" | `OnTrashCollected` + Prefab-Tag |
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

### Geplante Features (Implementierungsreihenfolge)

**Phase 1 — Core Gameplay Loop (Deliverable 1):**
- **[DONE]** `CoralPlantHandler` — Koralle pflanzen per Raycast auf Terrain (RaycastAll durch Wasser), Prefab-Auswahl per Scroll/Zahlentasten, nur aktiv wenn Ring-Inventar offen; transparenter Cursor-Sphere
- **[DONE]** `CoralRingInventory` — Welt-Raum-Ring von Korallen-Previews um den Spieler (Mausrad-Mitte toggle); ausgewählter Slot immer kameranächste; Option A (SerializedField preview prefabs) + Option B (Koralle wächst bei y=-500, Sphere-Fallback bis Mesh kombiniert); `ICoralSpawnService.GetCoralPrefab()` + `OnSelectionChanged`-Event aus CoralPlantHandler
- **[TODO]** `HUDController` + `IHUDService` — Wellness-Anzeige, Zonen-Progress, Tier-Rückkehr-Meldungen
- **[TODO]** `TrashHighlightHandler` + `IHighlightable` — Outline/Glow auf Müll in Reichweite des Spielers
- **[TODO]** `PickupFeedbackService` + `IFeedbackService` — Partikel + Sound bei Pickup (Juiciness)
- **[TODO]** `ReefStateService` + `IReefStateService` — ReefState aus Wellness ableiten, `OnReefStateChanged` feuern
- **[TODO]** `AnimalSpawnService` + `IAnimalSpawnService` — Tiere per ReefState-Event spawnen/despawnen
- **[TODO]** Replayability-Loop — Endscreen (Score, Zeit, Tiere zurück), Restart ohne Unity-Reload
- **[DONE]** `QuestDefinition` (ScriptableObject) — `QuestType` enum (TrashZoneClear, CoralPlant, TrashTypeCollect, WellnessHold), Zielwert, `wellnessThreshold` (nur WellnessHold), optionale Zone-Referenz (`zoneId`, noch nicht ausgewertet), Belohnung-Enum
- **[DONE]** `IQuestService` + `QuestService` — aktive Quest tracken, Fortschritt per `NotifyTrashCollected`/`NotifyCoralPlanted`/`Tick` (von `QuestEventRelay` aus den statischen Handler-Events gespeist), `OnQuestCompleted` feuern, danach Unlock
- **[DONE]** `ICoralUnlockService` + `CoralUnlockService` — freigeschaltete Korallen-Typen; `IsUnlocked(CoralType)`, `Unlock(CoralType)`; `CoralRingInventory` zeigt gesperrte Slots abgedunkelt + verkleinert, `CoralPlantHandler` überspringt sie bei der Auswahl; Prefab-Name → `CoralType` via `CoralTypeResolver`. Offen: TreeCoral-Unlock bei Wellness ≥ 1.4
- **[DONE]** `QuestNpcHandler` (MB) — Trigger-Collider (3 m), E-Taste startet nächste Quest, zeigt Fortschritt/Belohnung/„Danke!" per World-Space-TextMeshPro-Label. Offen (Unity-Editor): Krabbe in `Riff.unity` damit bestücken + Quest-Assets anlegen
- **[DONE]** `QuestDialog` (ScriptableObject) — rotierende Begrüßungszeilen + Quest-Reihenfolge je NPC
- **[DONE]** Müll-Sammelanzeige — `TrashPickupHandler._trashId` identifiziert die Müllsorte (keine Unity-Tags; `QuestDefinition.trashTag` wird gegen die trashId verglichen), `ITrashCollectionService` + `TrashCollectionService` zählen je Sorte, `TrashCollectionPanel` zeigt Icon + Anzahl im HUD. Editor-Menü `Riff → Setup Trash Collection` (`Assets/Editor/TrashCollectionSetup.cs`) setzt trashIds auf den Prefabs, rendert Icons nach `Assets/Sprites/TrashIcons/`, legt `Assets/Settings/TrashCatalog.asset` an und baut das Panel in die Szene

**Phase 2 — Juice & Meta (Deliverable 2):**
- **[TODO]** `ReefZone` + `ReefZoneManager` + `IReefZone`/`IReefZoneService` — Riff in räumliche Zonen aufteilen, Zone-Cleanliness-Tracking
- **[TODO]** Object Pool für Trash-Prefabs ([#2](https://github.com/flrnbr1998/PS__TiltFive_Riff/issues/2))
- **[TODO]** CI/CD-Pipeline ([#4](https://github.com/flrnbr1998/PS__TiltFive_Riff/issues/4))
- **[TODO]** Persistent Data (Highscores, freigeschaltete Korallen-Typen)
- **[TODO]** Schildkröte + Mantarochen als Quest-Geber (je 3 Quests, Quest-Kette pro Zone; benötigt `ReefZone`)
- **[TODO]** StaghornCoral + RedCoral (Prestige) freischalten via Quests (benötigt `ICoralUnlockService` aus Phase 1)
- **[TODO]** Tier-Persönlichkeit — 3–5 Textzeilen pro Tier je Quest-Phase (Krabbe: knapp/praktisch, Schildkröte: weise/ruhig, Mantarochen: poetisch/mystisch)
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
- **Entities:** Korallen- und Müll-GameObjects (haben Identität + Lebenszyklus); `ReefZone` (hat Identität + Cleanliness-Zustand)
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
| **S** Single Responsibility | ✅ | `TerrainSpawner` aufgeteilt (→ `TerrainTextureQuery`); `RiffGameLoop` (Fog + Music + Score-Reset — akzeptabel) |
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
