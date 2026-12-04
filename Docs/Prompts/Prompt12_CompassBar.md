# Prompt 12 — Kompass-Leiste (Navigationsleiste oben am Bildschirm)

## Ziel
Oben mittig am Bildschirm eine horizontale Kompass-Leiste wie in Open-World-RPGs: dunkler,
schmaler Balken mit spitz zulaufenden Enden, darauf die Himmelsrichtungen, die beim Drehen der
Kamera seitlich durchlaufen, ein fester Mittelstrich als „Blickrichtung“ und Marker für:
1. Müll (liegender Müll in der Nähe)
2. Quest-Geber (Story-NPCs und Kurier-Tiere mit offenem Angebot oder laufender Quest)
3. Die besonderen Riffe (die vier `MapLandmark`-Riffe / Craft-Stationen)
Zusätzlich die Ziel-Zone aktiver Zonen-Quests (`TrashZoneClear` mit `zoneId` → `IReefZone.LabelPosition`).

Lies vorher CLAUDE.md, besonders: ReefMapPresenter/MapMarker (wie die Karte Marker sammelt),
ReefZoneNaming (Nord = +Z), PlayerCameraRig, ZoneEntryBanner (sitzt auch oben mittig),
ThemeText/Stencil Noir, InventoryTheme, InventoryUISprites.

## Aussehen
- Balken ca. 40 % der Bildschirmbreite, ~34 px hoch, oben mittig mit kleinem Abstand zum Rand.
  Tiefsee-dunkel, halbtransparent, dünner Messingrand, Enden als Spitze/Raute (wie im
  Referenzbild). Sprite per SDF aus `Riff → Generate Inventory UI Sprites` (9-Slice), Farben aus
  `InventoryTheme` (neue Felder `compass*`).
- Himmelsrichtungen **deutsch**: N, NO, O, SO, S, SW, W, NW. Haupt-Richtungen groß
  (Heading-Stufe über `ThemeText`), Neben-Richtungen kleiner (Caption), **N in Stencil-Gelb**.
  Feine Striche alle 15°, etwas längere alle 45°.
- Fester Mittelmarker (kleine Raute/Kerbe oben + unten), damit man die Blickrichtung ablesen kann.
- Die Leiste zeigt einen Ausschnitt von `fieldOfView` (Default 160°), also nicht 360°.
  Richtungen und Marker blenden zu den Enden weich aus (kein hartes Abschneiden).

## Marker
- Icons: die gebackenen Karten-Glyphen wiederverwenden (`ReefMap_QuestGiver.png`,
  `ReefMap_Trade.png`, `ReefMap_TrashSite.png`), wo das passt, sonst neue SDF-Sprites im selben
  Stil. Keine Unicode-Pfeile (fehlen im Font).
- **Riffe:** immer sichtbar (auch weit weg), Farbe = `MapLandmark`-Kartenfarbe; der Name des
  Riffs erscheint klein darunter, wenn der Marker nahe der Mitte ist (±10°).
- **Quest-Geber:** „!“-Marker, wenn das Tier ein offenes Angebot hat bzw. der Story-NPC eine
  startbare Quest (`QuestStatus.Available`); anderer Zustand (z. B. Häkchen/Ring), wenn eine
  Quest bei ihm läuft. Immer sichtbar, egal wie weit weg.
- **Quest-Ziel-Zone:** eigener Marker in `mapQuestZoneInk`; steht das Ziel außerhalb des
  Ausschnitts, klebt der Marker am passenden Rand (Clamp) als Hinweis „dreh dich dorthin“.
- **Müll:** nicht alles anzeigen. Nur die nächsten `maxTrashMarkers` (Default 6) innerhalb
  `trashRange` (Default 50 m), kleiner Punkt, Deckkraft mit der Entfernung abnehmend.
  Liegen mehrere in fast derselben Richtung (< `trashMergeAngle`, z. B. 4°), werden sie zu einem
  Marker mit „×n“ zusammengefasst.
- **Entfernung:** für den Marker, der der Mitte am nächsten ist (innerhalb ±8°), wird
  „42 m“ darunter angezeigt (Caption-Stufe).
- **Höhe (wir sind unter Wasser, 3D!):** liegt ein Ziel mehr als `heightHintThreshold` (Default
  6 m) über/unter dem Spieler, kleines ▲/▼-Dreieck (als Sprite) am Marker.
- Überlappung: Marker nach Priorität sortieren (Quest-Ziel > Quest-Geber > Riff > Müll);
  überlappen sie horizontal, wird der niedrigere leicht nach unten versetzt oder ausgeblendet.

## Logik / Architektur (wie gehabt: pure C# + passive View)
- **Core:** `CompassBarMath` (pure C#, getestet): Yaw aus Vorwärtsvektor (Nord = +Z, Ost = +X,
  passend zu `ReefZoneNaming`), Peilung Spieler → Ziel (nur XZ), `DeltaAngle` auf [−180, 180],
  Position auf der Leiste (`delta / (fov/2) * halbeBreite`), Sichtbarkeit, Kanten-Fade, Clamp
  für Ziele außerhalb, Höhen-Hinweis, Zusammenfassen von Müll nach Winkel, Auswahl der nächsten N,
  Auflösen von Überlappungen. `CompassMarker` (Value Object: Art, Weltposition, Icon-Key, Farbe,
  Label, Priorität, `clampToEdge`). `CompassMarkerKind` (enum).
- **Core/Interfaces:** `ICompassBarView` (passive View: `SetVisible`, `SetHeading`,
  `SetMarkers(IReadOnlyList<CompassMarkerLine>)`).
- **Config:** `CompassBarConfig` (ScriptableObject in Core/Config: fov, Breite, Tick-Abstand,
  Reichweiten, maxTrashMarkers, trashMergeAngle, heightHintThreshold, Distanz-Anzeige an/aus,
  Fade-Zeiten). Ohne Asset gelten Defaults + Warnung (wie bei den anderen Configs).
- **Gameplay:** `CompassBarPresenter` (pure C#) + `CompassBarController` (MonoBehaviour oder
  EntryPoint, baut den Presenter, tickt ihn) + `CompassBarView` (uGUI, gepoolte Marker- und
  Tick-Objekte, keine Allokationen pro Frame).
- **Blickrichtung:** aus der Kamera-Vorwärtsrichtung (`PlayerCameraRig`), nicht aus der
  Körperrichtung, damit die Leiste zum Bild passt.
- **Marker-Quellen:** Prüfe, ob `ReefMapPresenter` das Sammeln der Weltpositionen (Quest-Geber
  aus `QuestNpcHandler.Active` / `AnimalQuestGiver.Active`, Riffe aus `MapLandmark` /
  `ReefTradeStation.Active`, Müll aus `TrashPickupHandler.Active`, Quest-Zonen aus
  `IQuestService` + `IReefZoneService`) schon so macht, dass es sich teilen lässt. Wenn ja: in
  einen gemeinsamen Sammler auslagern statt zu kopieren (DRY); die Karte nutzt dann denselben.
  Die Regel „wann ist ein Quest-Geber hervorgehoben“ darf es nur an einer Stelle geben.
- **Performance:** Positionen jeden Frame (billig); die Müll-Auswahl (nächste N) nur nach
  `TrashPickupHandler.OnActiveChanged` und zusätzlich alle 0,5 s neu berechnen (Spieler bewegt
  sich, Müll sinkt). Quest-Geber/Riffe nur bei Quest-/Angebots-Events neu sammeln.
- **DI:** Bindings in `GameLifetimeScope` (Config-Feld `_compassBarConfig`, Presenter/Controller),
  Injection per Build-Callback wie bei den anderen HUD-Controllern.

## Sichtbarkeit
Leiste blendet weich aus (unscaled time), solange: Dialog läuft (Letterbox), Inventar offen,
Pop-out-Karte offen, Crafting-Menü offen, Pause-Menü offen. Im Hauptmenü gibt es sie nicht.
Der `ZoneEntryBanner` sitzt ebenfalls oben mittig → unter die Kompass-Leiste verschieben, damit
sich beide nicht überdecken (im Setup-Menü anpassen). Ein Notification-Label oben ebenfalls prüfen.

## Optional (nur wenn einfach)
- Einstellung „Kompass: Müll anzeigen“ An/Aus im Pause-Menü + Hauptmenü-Einstellungen über
  `ISettingsStore` (PlayerPrefs).
- Samenkapseln (`SeedCapsule`) als eigene kleine Marker-Art.

## Editor
`Riff → Setup Compass Bar` (`Assets/Editor/CompassBarSetup.cs`, idempotent): ruft den
Sprite-Generator auf, legt `Assets/Settings/CompassBarConfig.asset` an (nie überschreiben),
baut die Leiste am HUD-Canvas (ersetzt eine vorhandene, unterhalb von Dialog/Pause, über dem
Fadenkreuz), verschiebt den ZoneEntryBanner, weist alles dem `GameLifetimeScope` zu.
Danach Szene speichern.

## Tests (EditMode)
`CompassBarMathTests`: Yaw für N/O/S/W, Wrap über 180°/−180°, Peilung → Position (Ziel genau
voraus = Mitte, 90° rechts bei fov 160° = außerhalb), Kanten-Fade monoton, Clamp für Quest-Ziele,
Höhen-Hinweis über/unter/innerhalb Schwelle, nächste-N-Auswahl mit Reichweite, Zusammenfassen nach
Winkel inkl. „×n“, Überlappung nach Priorität, Distanz-Label nur für den mittigsten Marker.
`CompassBarPresenterTests`: Sichtbarkeit je Sperrzustand, Quest-Geber-Zustände, Müll-Update nur
bei Event/Intervall.

## Abschluss
CLAUDE.md aktualisieren (neuer [DONE, Code]-Eintrag unter Phase 2, Klassen in der
Architektur-Übersicht, Setup-Menü in der Editor-Reihenfolge) und die Memory-Dateien
`architecture_refactor_state.md` + `vcontainer_bindings.md`. Offen-Punkte für den Play-Test
nennen (Lesbarkeit bei 16:9/21:9, Dichte der Müll-Marker, Überlappung mit dem Banner).
