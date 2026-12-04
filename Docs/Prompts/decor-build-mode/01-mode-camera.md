# 01 — Agent A: Deko-Bau-Modus, Steuerung, Kamera, Presenter

Lies zuerst `docs/prompts/decor-build-mode/00-overview.md` (Verhalten, Tastenbelegung, Datei-Besitz) und `CLAUDE.md`.

## Ausgangslage
`Assets/Scripts/Gameplay/DecorPlacementHandler.cs` (≈350 Zeilen) macht heute Deko-Modus B, Vorschau, Platzieren, Zurücknehmen (F)
bei schwimmendem Spieler. `DecorPlacementMath` (`Assets/Scripts/Core/DecorPlacement.cs`) hat Lean-Vektor, `Orientation`,
`StepScale`, `GroundedPosition`. Gebaut wird „DecorSystem“ zur Laufzeit in `GameLifetimeScope` (≈Zeile 195).
`PlayerCameraRig.SetOverridden` + `Pose`, `DialogCameraDirector` als Vorbild für Kamera-Übernahme und Blend.

## Aufgabe
1. **Core (pure, getestet):**
   - `DecorBuildRotation` o. ä.: `Apply(Quaternion current, DecorRotateAxis axis, float degrees, Vector3 cameraForward, Vector3 groundNormal, bool align)`
     nach der Regel „feste Achsen, Vorab-Multiplikation“; `SnapStep` (15°); `Reset(cameraForward, groundNormal, align)`.
     Ersetzt Yaw/Lean-Zustand — die Rotation ist einfach ein `Quaternion`. Alte `Orientation`/`StepLean`/`ClampLean` entfernen,
     wenn ungenutzt (Tests anpassen).
   - `DecorBuildState` (pure Zustandsmaschine): offen/zu, Sub-Modus Place/Edit, Kategorie-/Stück-Index (Wrap, überspringt nichts,
     zeigt nicht verfügbare grau), Regeln „Öffnen nur bei freier Bewegung“, „Schließ-Taste wirkt im selben Frame nicht erneut“,
     Esc-Hold wie `ReefMapWindowState`. Edit-Logik selbst baut Agent C — sieh nur den Sub-Modus + Umschalten (G) vor.
   - Bewegung des Vorschau-Punkts: `DecorBuildMath.MoveTarget(pos, input2D, cameraYaw, speed, fine, dt, playerPos, maxDistance)`
     (XZ, auf Kreis um den Spieler geklemmt).
   - Kategorie: Feld `category` in `DecorCoralCatalog.Entry` + `DecorCoralCatalog.Categories` (stabile Reihenfolge, leer → „Sonstiges“).
     `Riff → Setup Decor Corals` (`Assets/Editor/DecorCoralSetup.cs`) setzt die Kategorie der 14 vorhandenen Einträge, wenn leer
     (Weichkoralle I–VI → Weichkorallen; Pilz, Euphyllia, Gehirnkoralle, Plattenkoralle, Elfenbeinbusch → Steinkorallen; Schwämme,
     Seefächer → Schwämme & Fächer), und trägt sie direkt in `Assets/Settings/DecorCoralCatalog.asset` ein.
2. **Input:** `IInputService` + `PCInputService` + alle Test-Doubles (`grep -rl "GetDecorTipAxis" Assets`) auf die Tabelle aus 00
   umstellen; alte Deko-Methoden entfernen. Kamera-Orbit nutzt `GetLookDelta` und `GetCameraZoom` weiter — beide liefern heute nur bei
   freier Bewegung; löse das sauber (z. B. eigene `GetBuildLookDelta`/Parameter), nicht durch Freigeben der Bewegung.
3. **Gameplay:** `DecorPlacementHandler` → `DecorBuildModeController` (MB oder EntryPoint, wie es besser passt; Datei/Klasse umbenennen
   ist ok, GameLifetimeScope anpassen): sperrt Bewegung, Korallen-Ring zu, Vorschau (durchscheinend grün/rot wie bisher, Welt-Label kann
   entfallen — das HUD zeigt Name/Größe), Platzieren, Bestandswechsel. Trägt die Daten für Agent C vor: Methode zum „Tragen“ einer
   bestehenden Platzierung (Startpose übergeben, Abbrechen stellt zurück) — Agent C nutzt sie.
   `DecorBuildCamera` (neu, an der MainCamera oder im Controller): Orbit um den Fokus, Abstand aus den Bounds × Zoom, Kollision nach
   `CameraObstacles`, Mindesthöhe Terrain, unter Wasseroberfläche, weiche Übergabe an/von `PlayerCameraRig`. Pure Mathe dazu (Orbit-Pose)
   möglichst in Core (`ThirdPersonCameraMath` wiederverwenden). Fadenkreuz: im Edit-Modus sichtbar (Agent C zielt damit), im Place-Modus aus.
   Kompass-Leiste im Modus ausblenden (`CompassBarPresenter` bekommt die Info — sauber über ein Interface, nicht über den Controller-Typ).
4. **Presenter:** `DecorBuildHudPresenter` (pure C#) füttert `IDecorBuildHudView` aus Zustand + `IDecorCoralService` + Katalog:
   Kategorien, Stücke (Icon, Name, Bestand), Titel/Detail („1,5× · ×3 im Lager · am Hang“), Tastenhinweise je Sub-Modus (Texte aus der
   Tabelle in 00, deutsch, kurz: „Bewegen“, „Kamera“, „Gieren“, „Nicken“, „Rollen“, „Größe“, „Platzieren“, „Bearbeiten“, „Zurück“),
   Status („Hier nicht möglich“, „Zu weit vom Spieler“, „Keine … im Lager“). Nur bei Änderung neu setzen, keine Allokationen je Frame.
   `DecorBuildHudView` (Platzhalter, gehört Agent B) per `AddComponent` an „DecorSystem“ hängen und injizieren/übergeben.
5. **Tests:** Rotation (jede Taste dreht um dieselbe Weltachse egal der Vorrotation; Q dann R ≠ R dann Q, aber jeweils wie erwartet;
   Snap; Reset aufrecht + zur Kamera; am Hang), Zustandsmaschine (Öffnen/Schließen, Esc-Hold, Kategorie-/Stück-Wrap, G), MoveTarget
   (kamerarelativ, Klemmen auf 60 m, fein), Presenter (Hinweise je Modus, Status, nur bei Änderung), Kategorien aus dem Katalog.

## Nicht deine Dateien
`DecorBuildHudView.cs`, `InventoryTheme.cs`/`.asset`, `InventoryUISprites.cs` (Agent B); `CLAUDE.md`, Memory (Agent C).
`IDecorBuildHudView.cs` nur additiv ändern und im Bericht nennen.
