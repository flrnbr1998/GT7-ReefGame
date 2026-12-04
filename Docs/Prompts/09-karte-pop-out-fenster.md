# Prompt 09 — Karte als Pop-out-Fenster mit Reitern „Notizen“ und „Filter“

> Unabhängig von 01–08 (nach deren Commit). Fasst `ReefMapPanel`, `ReefMapPresenter`, `ReefMapLegend`,
> `HUDController`, `IInputService`/`PCInputService`, `InventoryTheme` und `InventoryPanelSetup` an — nicht parallel
> zu einem Prompt laufen lassen, der diese Dateien ändert.

Den **gemeinsamen Vorspann** aus `zones_quests_trade.md` (Projektregeln, keine Szene per Text editieren, keine
`.meta` von Hand, Tests per Batchmode, CLAUDE.md + Memory aktualisieren, ein Commit, Bericht) gilt auch hier.

## Kontext

Lies `CLAUDE.md` (Abschnitte „Pergament-Karte als eigener Reiter“, „Karten-Ebenen: Riffe, Korallen, Müll + Legende“,
„Inventar-Redesign“, „Riff-Zonen“ → Karte, „PC-Eingabe“) und die Dateien unten.

**Play-Test des Nutzers:** Die Karte im Inventar ist zu klein (Panel links angedockt, `InventoryTheme.dockWidth`
= 35 %), und Notizen-Box (oben links, 7–50 % × 68–93 % des Rahmens) sowie Legende (unten links) überdecken einen
großen Teil davon. Gewünscht: ein Button auf der Karte, der sie als großes **Pop-out-Fenster** öffnet, mit
**separaten Reitern für Notizen und Filter** statt Overlays auf dem Pergament.

**Ist-Zustand (vor dem Ändern selbst bestätigen):**
- `Assets/Editor/InventoryPanelSetup.cs` → `BuildReefMapPage` baut Rahmen, `MapContent` (Pergament, Zonen-Overlay,
  Marker), `BuildNotesBox`, `BuildKeyBar`, `BuildLegend` und `ReefMapZoom` direkt in die Karten-Seite des Inventars.
- `Assets/Scripts/Gameplay/ReefMapPanel.cs` ist die passive View (Marker-Pool, Spieler-Ping, Notizen, Legende,
  Zoom-Events); `ReefMapLegend.cs` meldet Ebenen-Klicks; `ReefMapZoom.cs` zoomt/verschiebt.
- `Assets/Scripts/Gameplay/ReefMapPresenter.cs` hält genau **eine** View (`_view`), Ebenen-Zustand
  `_layerVisible`, liest M/Z selbst in `Tick` und baut nur bei sichtbarer Karte.
- `Assets/Scripts/Gameplay/HUDController.cs` erzeugt den Presenter in `InitializeMap`, schaltet Sichtbarkeit über
  `IsPageShown(InventoryTab.Map)`, Q/E wechselt Reiter, Tab/I schließt das Inventar.
- `PauseMenuController` öffnet bei Esc nur, wenn `!_hud.IsVisible` — Esc ist bei offenem Inventar also frei.

## Ziel

1. **Inventar-Karte entlastet:** auf der Karten-Seite im Inventar liegen keine Notizen-Box und keine Legende mehr
   über dem Pergament. Es bleiben Karte, Tastenleiste und oben rechts ein Button „Karte öffnen“ (Icon + Tasten-Chip).
2. **Pop-out-Fenster:** großes Fenster über dem Inventar (≈ 85 % × 85 % des Bildschirms, mittig, abgedunkelter
   Hintergrund, Messingrahmen wie das Inventar). Links die Karte so groß wie möglich (Seitenverhältnis über
   `AspectRatioFitter`), rechts eine Seitenleiste (≈ 26 % Breite) mit zwei Reitern:
   - **Notizen** — der bisherige Notizen-Text (Spielerzone + Cleanliness, aktive Quests), scrollbar (`ScrollRect`),
     nicht mehr per Auto-Size gestaucht.
   - **Filter** — die Ebenen-Schalter (Korallen, Müll, Zonen; Klick oder M/Z) **und** darunter die Symbol-Legende
     (Spieler, Quest-Geber, Tiere, Tauschstation). Kein Overlay auf der Karte.
   Oben Titel „SEEKARTE“ (Titel-/Überschriften-Stufe über `ThemeText`) und ein ×-Button.
3. Zoom/Verschieben, Marker, Clustering, Zonen-Overlay, Quest-Ziel-Zonen funktionieren im Fenster genauso wie im
   Inventar; Ebenen-Zustand ist **einer** für beide Ansichten.

## Bedienung

| Eingabe | Wirkung |
|---|---|
| Klick auf „Karte öffnen“ oder **V** (nur auf dem Karten-Reiter) | Fenster öffnen |
| Esc, Klick auf ×, erneut **V** | Fenster schließen, zurück zum Karten-Reiter |
| Tab / I | Fenster **und** Inventar schließen |
| Q / E | Im Fenster: Seitenleisten-Reiter Notizen ↔ Filter (nicht die Inventar-Reiter) |
| M / Z, Mausrad, Ziehen | wie bisher (Ebenen, Zoom, Verschieben) |

Prüfe, dass **V** nirgends belegt ist (`PCInputService`, CLAUDE.md-Tabelle); sonst eine freie Taste wählen und im
Bericht nennen. Esc darf das Pause-Menü im selben Frame nicht öffnen (beim Schließen einen Frame verzögert
freigeben, wie beim Tauschmenü). Das Fenster öffnet sich nur bei offenem Inventar — es ist eine Ansicht des
Inventars, kein eigener Bewegungs-Sperrer; Cursor/Bewegung bleiben vom Inventar gesperrt.

## Aufgabe — Dateien

### Neu (Gameplay, `Assets/Scripts/Gameplay/`)
- **`ReefMapWindow.cs`** — passive View des Fensters (CanvasGroup-Fade unscaled, wie `ReefTradePanel`): Referenz auf
  seine eigene `ReefMapPanel`-Instanz, Seitenleisten-Reiter (`MapSidebarTab` Notes/Filter), `SetOpen(bool)`,
  `ShowSidebarTab(tab)`, Events `OnCloseRequested`, `OnSidebarTabClicked`.
- **`ReefMapWindowState.cs`** — pure C#, die Regeln an einer Stelle: öffnen nur bei offenem Inventar + Karten-Reiter,
  Schließen bei Esc/×/V/Inventar zu, Taste des Öffnens im selben Frame ignorieren, Esc-Freigabe einen Frame später,
  Q/E = Seitenleisten-Reiter solange offen. Getestet.

### Ändern
- **`Assets/Scripts/Gameplay/ReefMapPresenter.cs`** — statt fester `_view` eine **aktive** View: `SetActiveView(ReefMapPanel)`
  (Events um-abonnieren, `SetAspectRatio`, alle Ebenen aus `_layerVisible` anwenden, Notizen + Korallen dirty, sofort
  `Tick`). Die inaktive View bekommt nichts (keine doppelte Marker-Arbeit). Notizen nur in die View schreiben, die
  ein Notizen-Feld hat (die Inventar-Karte hat keins mehr).
- **`Assets/Scripts/Gameplay/ReefMapPanel.cs`** — optionaler `_popOutButton` + Event `OnPopOutRequested`;
  `_notesLabel`/`_legend` dürfen null sein (Inventar-Instanz). `MapSize` muss für die Fenster-Instanz stimmen
  (Clustering in Karten-Pixeln).
- **`Assets/Scripts/Gameplay/ReefMapLegend.cs`** — unverändert nutzbar im Filter-Reiter; nur anpassen, falls das
  Layout im Reiter (vertikale Liste statt Overlay-Box) es braucht.
- **`Assets/Scripts/Gameplay/HUDController.cs`** — `[SerializeField] ReefMapWindow reefMapWindow`; Presenter bekommt
  beide Views; `ReefMapWindowState` ticken; Q/E-Reiterwechsel des Inventars sperren, solange das Fenster offen ist;
  `SetInventoryVisible(false)` schließt das Fenster; `IsPageShown`/`UpdatePageVisibility` berücksichtigen das
  Fenster (Karte gilt als sichtbar, wenn Reiter **oder** Fenster offen). Wird die Klasse dadurch spürbar größer,
  die Fenster-Logik in `ReefMapPresenter` oder einen kleinen eigenen Presenter legen, nicht in den HUDController.
- **`Assets/Scripts/Core/Interfaces/IInputService.cs`** + **`Assets/Scripts/Input/PCInputService.cs`** —
  `IsMapWindowToggleTriggered()` (V), `IsMapWindowCloseTriggered()` (Esc). Alle Implementierungen nachziehen:
  **`Assets/Tests/EditMode/MainMenuTestDoubles.cs`**, **`Assets/Tests/EditMode/TradeTestDoubles.cs`** (und jede
  weitere, die der Compiler meldet).
- **`Assets/Scripts/Gameplay/PauseMenuController.cs`** — nur prüfen: Esc, das das Fenster schließt, darf kein
  Pause-Menü öffnen (sollte über `_hud.IsVisible` schon gelten; sonst über `IHUDService` absichern).
- **`Assets/Scripts/Core/Config/InventoryTheme.cs`** — neue Felder mit Initialisierern: `mapWindowSize` (0,85/0,85),
  `mapWindowSidebarWidth` (0,26), `mapWindowBackdrop` (Farbe), ggf. Icon-Sprite `iconExpand`. Keine Revision nötig,
  solange keine bestehenden Defaults geändert werden.
- **`Assets/Editor/InventoryUISprites.cs`** — Icon „Vergrößern“ (`Icon_Expand`, zwei Pfeile nach außen, SDF wie die
  übrigen Icons) erzeugen und ins Theme eintragen. Kein Unicode-Pfeil als Ersatz — `⤢`/`↗` fehlen im
  Font-Zeichensatz (siehe `FontCharset`).
- **`Assets/Editor/InventoryPanelSetup.cs`** —
  - `BuildReefMapPage` aufteilen: gemeinsamer Teil `BuildMapFrame(parent, terrain)` (Rahmen, Content, Pergament,
    Zonen-Overlay, Spieler-Ping, Marker-Container, Zoom, `ReefMapPanel` + Sprites) für beide Instanzen.
  - Inventar-Seite: `BuildMapFrame` + Tastenleiste + Pop-out-Button oben rechts, **ohne** `BuildNotesBox`/`BuildLegend`.
  - Neu `BuildReefMapWindow(hudCanvas, terrain)`: Fenster am HUD-Canvas (über dem Inventar, unter Dialog/Pause),
    Hintergrund-Abdunklung, Rahmen, Titel, ×, Karte via `BuildMapFrame`, Seitenleiste mit Reiter-Leiste (Stil wie
    `InventoryTabBar`), Notizen-Seite (ScrollRect), Filter-Seite (`BuildLegend` umgebaut zur vertikalen Liste:
    Ebenen-Zeilen oben, Symbol-Zeilen darunter). Startet geschlossen.
  - `HUDController.reefMapWindow` per `SerializedObject` zuweisen; idempotent (vorhandenes Fenster ersetzen).
- **`Docs/Prompts/README.md`** — Zeile für 09 ergänzen.

### Tests (`Assets/Tests/EditMode/`)
- **`ReefMapWindowStateTests.cs`** — öffnen nur auf Karten-Reiter bei offenem Inventar; V öffnet und schließt; Esc
  schließt und gibt Esc erst nächsten Frame frei; Tab/I schließt beides; Q/E wechselt im Fenster nur die
  Seitenleiste; Öffnen-Taste im selben Frame wird nicht als Schließen gewertet; Schließen des Inventars schließt
  das Fenster.
- Falls sich die View-Umschaltung im Presenter ohne MonoBehaviour testen lässt (z. B. über einen schmalen
  Gameplay-internen View-Vertrag), Test „Ebenen-Zustand bleibt beim Wechsel Inventar ↔ Fenster erhalten“. Sonst im
  Bericht als nicht getestet nennen.

## Abschluss

- `CLAUDE.md`: neuer Eintrag unter Phase 2 („Karte als Pop-out-Fenster“, `[DONE, Code]`), Karten-Einträge
  anpassen (Notizen/Legende nicht mehr auf der Inventar-Karte), neue Klassen in der Architektur-Übersicht, Tasten V
  und Esc/Q/E im Fenster in der PC-Eingabe-Tabelle.
- Memory: `architecture_refactor_state.md` (neue Klassen); `vcontainer_bindings.md` nur, falls ein Binding dazukommt.
- **Editor-Reihenfolge für den Nutzer:** Generate Inventory UI Sprites (läuft in Setup Inventory Panel mit) →
  **Setup Inventory Panel** → Szene speichern. Play-Test: Fenster bei 16:9 und 21:9, Zoom/Pan im Fenster,
  Clustering bei großer Karte, Esc öffnet kein Pause-Menü, Notizen mit 3 aktiven Quests scrollen.
