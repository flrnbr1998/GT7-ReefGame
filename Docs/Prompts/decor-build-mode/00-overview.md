# Deko-Bau-Modus — Gesamtbild (von allen Teil-Prompts zu lesen)

## Warum
Play-Test der Deko-Platzierung (Prompt „decor-placement-fix“): Drehen relativ zur aktuellen Rotation ist nach ein paar
Tastendrücken nicht mehr nachvollziehbar, die Steuerung liegt auf zu vielen Tasten, und man platziert, während man selbst
schwimmt. Vorbild (Referenz-Screenshot eines Skate-Spiels, „Place Object Mode“): ein eigener Modus, in dem der Spieler steht,
dieselben Bewegungstasten das **Objekt** bewegen, die Kamera um das Objekt kreist, unten eine Leiste mit Kategorien/Objekten,
dem Namen des gewählten Objekts und einer festen Tastenleiste (Move / Rotate Camera / Yaw / Roll / Pitch / Confirm / Back /
Recall). Wir bauen das für unser Unterwasser-Riff nach — im Stil unseres UI (`InventoryTheme`, `ThemeText`, Stencil Noir),
nicht im Look des Vorbilds.

## Verhalten
- **B** öffnet den Deko-Bau-Modus (nur bei freier Bewegung, nicht in Dialog/Inventar/Crafting/Pause). **B** oder **Esc**
  schließt ihn (Esc darf im Schließ-Frame kein Pause-Menü öffnen — Bewegung erst einen Frame später freigeben, wie beim
  Tauschmenü). Korallen-Ring und Deko-Modus schließen sich gegenseitig wie bisher.
- Im Modus: Spielerbewegung, Aufheben, Pflanzen, Inventar, E-Interaktion, Planungsansicht-Toggle gesperrt
  (`IInputService.SetMovementEnabled(false)`); Kompass-Leiste ausgeblendet; Cursor bleibt gesperrt (Maus = Kamera).
- **Eigene Kamera:** kreist um das Objekt (Maus = umkreisen, Mausrad = Zoom), folgt ihm weich, bleibt über dem Terrain,
  unter der Wasseroberfläche (`UnderwaterSurfaceMath.CameraSurfaceMargin`) und kollidiert nach `CameraObstacles`.
  Übergabe an/von `PlayerCameraRig` über `SetOverridden` + weiches Blend, wie der `DialogCameraDirector`.
- **Objekt bewegen:** W/A/S/D relativ zur Kamera-Blickrichtung (horizontal) auf dem Terrain, Shift gehalten = langsam/fein.
  Höchstens `maxDistanceFromPlayer` (60 m, XZ) vom Spieler; Startpunkt = vor dem Spieler.
- **Drehen — immer um feste, sichtbare Achsen, nie um die eigene Achse des Objekts:** neue Rotation =
  `AngleAxis(Δ, Achse) * alte Rotation`. Gieren um Welt-Hoch (bzw. Hang-Normale bei „am Hang“), Nicken um die horizontale
  Rechts-Achse der Kamera, Rollen um die horizontale Vorwärts-Achse der Kamera. Dadurch tut jede Taste immer dasselbe aus
  Sicht des Spielers („R kippt die Spitze von mir weg“), egal wie das Objekt schon gedreht ist. Gehalten = stufenlos
  (90°/s); mit Shift = 15°-Schritte je Druck. **Rücktaste** = Ausrichtung zurücksetzen (aufrecht, zur Kamera gedreht).
  Die Bodenregel `DecorPlacementMath.GroundedPosition` (vorhanden) gilt nach jeder Änderung.
- **Auswahl:** ←/→ = vorheriges/nächstes Deko-Stück der Kategorie, ↑/↓ = Kategorie. Kategorien kommen aus einem neuen
  Feld `category` im `DecorCoralCatalog.Entry` (Weichkorallen, Steinkorallen, Schwämme & Fächer — Zuordnung der 14
  vorhandenen Einträge durch `Riff → Setup Decor Corals`, leer = „Sonstiges“). Nur Stücke mit Bestand > 0 sind platzierbar,
  andere werden grau gezeigt.
- **Platzieren:** Leertaste oder Linksklick. Danach bleibt der Modus offen, das nächste Stück derselben Sorte hängt am
  selben Punkt (ohne Bestand: nächstes verfügbares Stück, sonst Hinweis).
- **Bearbeiten / Zurückholen (G):** schaltet zwischen „Platzieren“ und „Bearbeiten“. In „Bearbeiten“ zielt das Fadenkreuz der
  Bau-Kamera auf platzierte Deko (Hervorhebung), Leertaste/Linksklick = aufnehmen und verschieben (wird zum Vorschau-Objekt mit
  Rotation + Größe, Esc bricht ab und stellt es an den alten Platz), **Entf** = zurück ins Lager. Ersetzt die alte Taste F.
- **Größe:** + / − wie bisher (0,5–10×). **N** = am Hang ausrichten wie bisher.

## Tastenbelegung (einzige Quelle — alle Agents halten sich daran)
| Taste | Platzieren | Bearbeiten |
|---|---|---|
| B / Esc | Modus schließen (Esc beim Tragen: abbrechen) | Modus schließen |
| Maus / Mausrad | Kamera umkreisen / zoomen | dito |
| W A S D (+Shift fein) | Objekt bewegen | – (Kamera folgt der Auswahl nicht) |
| Q / E | gieren | – |
| R / F | nicken | – |
| X / C | rollen | – |
| Shift + Q/E/R/F/X/C | 15°-Schritt | – |
| + / − | Größe | – |
| N | am Hang an/aus | – |
| Rücktaste | Ausrichtung zurücksetzen | – |
| ← / → , ↑ / ↓ | Stück / Kategorie | – |
| Shift + Mausrad | Stück (ohne Shift: Zoom) | – |
| 1–9 | n-tes Stück der Kategorie (nicht beim Tragen) | – |
| Tab | Auswahl-Zustand an/aus: Cursor frei, Kamera + Objekt stehen, Leiste klickbar | – |
| Klick (Auswahl) | Slot = Stück wählen + Auswahl beenden; Reiter / Schild-Pfeile = Kategorie; ‹ › / Rad über der Leiste = blättern; Hover = Name + Bestand | – |
| Esc / Rechtsklick (Auswahl) | Auswahl beenden (Modus bleibt offen, kein Pause-Menü, kein Platzieren) | – |
| Leertaste / Linksklick | platzieren | aufnehmen & verschieben |
| Entf | – | zurück ins Lager |
| G | zu Bearbeiten | zu Platzieren |
Im Bearbeiten-Modus bewegt W A S D die Kamera-Mitte (frei schwebender Fokuspunkt auf dem Terrain), damit man zu Deko hinfahren kann.
Alte Deko-Tasten (G-Zyklus, T, Y/Z, F) entfallen (1–9 kam mit 04 als Direktwahl zurück); `IInputService` nur so viele Methoden wie nötig, gruppiert unter einem
Kommentar „Decor build mode“. Alles Eingabe nur über `IInputService`.

## Aufteilung + Datei-Besitz (nicht in fremde Dateien schreiben)
- **01 Agent A — Modus, Steuerung, Kamera, Presenter** (Core-Logik, Input, Controller, Kamera, Scope, Tests).
- **02 Agent B — HUD-View** (`DecorBuildHudView`, Theme-Felder, ggf. Sprites) — parallel zu A.
- **03 Agent C — Bearbeiten/Zurückholen, Integration, Doku** — nach A und B.
Vertrag zwischen A und B (schon angelegt, nur additiv ändern und das im Bericht nennen):
`Assets/Scripts/Core/Interfaces/IDecorBuildHudView.cs` (+ `DecorBuildSubMode`, `DecorBuildItemLine`, `DecorKeyHint`) und der
Platzhalter `Assets/Scripts/Gameplay/DecorBuildHudView.cs` (gehört B; A hängt ihn nur per `AddComponent` an „DecorSystem“).

## Gemeinsame Regeln
- Lies `CLAUDE.md` (Architektur, Coding-Regeln, Deko-Abschnitte Prompt 10 + Deko-Platzierung). Clean Architecture/VContainer,
  pure Logik in Core mit EditMode-Tests, keine Editor-usings in Runtime, `_camelCase`, keine überflüssigen Kommentare.
- SDK-Ordner nie anfassen. Nichts committen, nichts zurücksetzen (viele uncommittete Änderungen im Arbeitsbaum).
- `CLAUDE.md` und Memory-Dateien **nur Agent C** — A und B schreiben ihre Doku-Notizen in den Abschlussbericht.
- Compile-Check offline mit Roslyn aus Unity 2021.3.11f1 (Vorlage: `C:\Users\flrnb\AppData\Local\Temp\claude\s\945747088149\scratchpad\build.sh`).
  Läuft parallel ein anderer Agent, können Fehler in **seinen** Dateien auftreten — die ignorieren und im Bericht nennen.
- Abschlussbericht deutsch, knapp: Änderungen je Datei, Abweichungen vom Plan, Teststand, was nur im Play-Test prüfbar ist.
