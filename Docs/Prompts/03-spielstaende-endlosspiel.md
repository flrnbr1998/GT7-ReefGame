# Prompt 03 — Endlosspiel + Spielstände (Persistenz, Spieler-Tier, Name)

> Läuft **nach** Prompt 02 und **vor** Prompt 04 (04 baut die Menü-Oberfläche auf diesen Service).

## Spielidee (Entscheidung des Nutzers)

Das Spiel hat **kein Ende** — ähnlich wie ein gemütliches Lebens-Sim: in Ruhe sammeln, das Riff gestalten,
sich dort zu Hause fühlen. Der geplante Endscreen + Restart (TODO „Replayability-Loop“ in CLAUDE.md) **entfällt**.
Stattdessen: mehrere Spielstände; zu jedem wählt man ein Tier, das man spielt, und einen Namen.
Replayability = mehrere Riffe/Spielstände parallel + Story-Ketten + prozedurale Quests ohne Ende.

## Kontext

Lies `CLAUDE.md` vollständig (Architektur, VContainer-Regeln, Coding-Regeln). Persistent Data ist eine
Kursanforderung für Deliverable 2. Alle Services sind pure C# hinter Interfaces in `Core/` — nutze das.

## Teil A — Speichersystem (Core)

- `ISaveGameService` (Core/Interfaces) + `SaveGameService` (pure C#): `Slots` (Metadaten aller Spielstände),
  `ActiveSlot`, `Create(playerName, PlayerAnimal)`, `Load(slotId)`, `Save()`, `Delete(slotId)`, `OnSaved`.
  Max. 6 Slots (Config).
- Speicherformat JSON (`JsonUtility` oder vorhandene Bibliothek prüfen) unter
  `Application.persistentDataPath/saves/<slotId>.json`; Dateisystem hinter einem kleinen Interface, damit
  EditMode-Tests ohne Platte laufen. Atomar schreiben (Temp-Datei + Replace), `version`-Feld + Migrationspunkt,
  kaputte Datei → Slot als beschädigt markieren statt Absturz.
- **Beitragende Services:** Interface `ISaveContributor` (Core) mit `Capture(SaveGameData)` /
  `Restore(SaveGameData)`; jeder Service mit Zustand implementiert es selbst (Single Responsibility, kein
  Gott-Objekt), `SaveGameService` bekommt `IEnumerable<ISaveContributor>` injiziert. Zu speichern:
  - Spieler: Name, Tier, Position/Rotation, Spielzeit, angelegt/zuletzt gespielt
  - Wellness-Score
  - Müll: Lebenszeit-Statistik + Bestand (`ITrashCollectionService`)
  - Setzlinge, freigeschaltete Korallen, Korallen-Sammlung
  - Quest-Log (Story-Ketten + Status + Fortschritt). Prozedurale **Angebote nicht** speichern (werden neu
    erzeugt); angenommene prozedurale Quests entweder speichern oder beim Laden sauber per `Abandon` verwerfen —
    entscheide und begründe.
  - Gepflanzte Korallen (Typ, Position, Rotation) — beim Laden ausgewachsen wiederherstellen (L-System ohne
    Wachstumsanimation, falls möglich). Prüfe, wie `TerrainSpawner`/`ICoralRegistry` Korallen kennt; nur vom
    Spieler gepflanzte speichern, oder alle — begründe.
  - Trade-Bestand je Station
  - Müll in der Welt **nicht** speichern (spawnt neu). Tiere leiten sich aus dem ReefState ab.
- Autosave: alle N Minuten (Config, Default 3), beim Beenden, beim Zurückkehren ins Hauptmenü, nach Quest-
  Abschluss. Kleiner „Gespeichert“-Hinweis (über `IHUDService`), unaufdringlich.
- Wellness-0-Reset (`RiffGameLoop.ResetAfterDelay`) passt nicht mehr zu „kein Ende“? Prüfe und schlage im
  Abschluss vor, ob er bleibt oder abgemildert wird — **nicht** eigenmächtig entfernen.

## Teil B — Szenenfluss + Composition Root

- Neues Hauptmenü kommt als eigene Szene `MainMenu.unity` (UI baut Prompt 04). Hier nur der Fluss:
  Menü → Spielstand wählen/anlegen → `Riff.unity` laden mit diesem Slot → im Spiel Pause-Menü (Esc) mit
  „Weiterspielen / Speichern / Hauptmenü / Beenden“ (Escape ist im Dialog/Tauschmenü bereits belegt — dort
  bleibt es dabei; Pause nur bei freier Bewegung).
- Slot-Übergabe zwischen Szenen sauber über VContainer: Root-/Parent-`LifetimeScope` (projektweit,
  `DontDestroyOnLoad`) mit `ISaveGameService` + Session-Kontext, `GameLifetimeScope` als Child-Scope. Keine
  statischen Singletons. Startet man `Riff.unity` direkt im Editor (ohne Menü), wird ein Dev-Slot benutzt,
  damit der Play-Mode-Workflow erhalten bleibt.

## Teil C — Spieler-Tier + Name

- `PlayerAnimal` (enum, Core): aktueller Fisch (Default) + Krabbe, Schildkröte, Mantarochen, Hai — prüfe, welche
  Modelle in `Assets/Art/Animals` sauber nutzbar sind. Das Spieler-Tier ist **nur Optik**: das Modell wird als
  Kind des Spielers instanziiert (keine `AnimalMovementBase`, kein `AnimalQuestGiver`, keine Collider-Dopplung),
  Bewegung bleibt `PlayerController`. Größe normalisieren (Bounds), Kamera-Abstand ggf. je Tier.
- Prüfe Nebenwirkungen: `DialogCameraDirector`/`DialogShotMath` nutzen Spieler-Bounds; Karten-Spielermarker;
  Portrait im Inventar (`CharacterPanel`) → je Tier ein Portrait-Icon über den vorhandenen Icon-Renderer.
- Spielername: im `CharacterPanel` statt festem Namen, und als Platzhalter `{player}` in Dialogen
  (Story-Graphen + `AnimalPersonality`-Zeilen + `ProceduralDialogBuilder`).
- Eine Preview-Komponente (Modell drehen, zoomen, Idle-Animation) so bauen, dass Prompt 04 sie in der
  Charaktererstellung wiederverwenden kann.

## Abschluss

- EditMode-Tests: Roundtrip je Contributor, ganzer Spielstand, Versions-Migration, kaputte Datei, Slot-CRUD,
  Max-Slots, Autosave-Takt.
- `CLAUDE.md`: Endscreen-TODO durch „Endlosspiel + Spielstände“ ersetzen, Persistent Data DONE, neue Klassen,
  Bindings; Memory (`architecture_refactor_state.md`, `vcontainer_bindings.md`) aktualisieren; Design-Entscheidung
  „Spiel ohne Ende“ als Projekt-Memory festhalten.
- Committen (`feat:`), nicht pushen. Editor-Schritte am Ende auflisten.
