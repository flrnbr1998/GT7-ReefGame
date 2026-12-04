# 5 — Ziel-Anzeige (Reticle) statt Kugel + Ernte-Hitbox der Korallen

Bericht nach `.claude/agent-reports/5_aim_reticle_coral_hitbox.md`.
Zuerst `.claude/skills/delegate/agent-rules.md` lesen, dann in `CLAUDE.md` per Grep: „Korallen-Ernte“, „Spieler steckt nicht mehr im Boden“ (Cursor/Fadenkreuz/CameraObstacles), „PC-Eingabe“ (Linksklick/Rechtsklick).

## Soll (Spielersicht)
1. **Keine Ziel-Kugel mehr.** Die halbtransparente Kugel am Terrain-Treffer (`CoralPlacementCursor`) entfällt komplett. Der Radius-Ring + „zersetzt“-Label (`PlantCursorPreview`) bei offenem Korallen-Ring bleibt unverändert.
2. **Fadenkreuz in der Bildmitte zeigt, worauf man zielt** (Bildschirm-Overlay, immer sichtbar, nie verdeckt — wie ein Shooter-Reticle):
   | Zustand | Bedingung | Darstellung |
   |---|---|---|
   | `Idle` | nichts davon | Punkt 7 px, Weiß α 0,75 (wie heute) |
   | `Pickup` | erstes aufhebbares `IPickupTarget` auf dem Strahl ist Müll | Punkt + Ring 26 px Weiß α 0,9, Text „Aufheben“ |
   | `Harvest` | erstes aufhebbares Ziel ist eine Koralle (`CoralHarvestTarget`) | Punkt + Ring in `TextStyleSpec.StencilYellow`, Text „Ernten“ |
   | `PlantValid` | Korallen-Ring offen, kein aufhebbares Ziel, Terrain getroffen, Setzling vorhanden | Punkt + Ring Grün `(0.45, 0.95, 0.55, 0.9)`, kein Text |
   | `PlantNoSeedling` | wie oben, aber 0 Setzlinge des gewählten Typs | Punkt + Ring `theme.tradeShortageColor`, Text „Keine Setzlinge“ |
   | `PlantNoGround` | Korallen-Ring offen, kein Ziel, kein Terrain-Treffer | nur Punkt, α 0,4 |
   Priorität: aufhebbares Ziel vor Pflanz-Zuständen (Linksklick funktioniert auch bei offenem Ring). Text: `ThemeText.Apply(…, TextTier.Caption, 16, …)`, 10 px unter der Bildmitte unterhalb des Rings, mit `ThemeText.Shadow`. Ring erscheint mit Pop: Skala 0,7 → 1 in 0,08 s (unscaled), beim Wechsel zu einem Zustand ohne Ring sofort aus. Sichtbarkeit insgesamt wie heute (`CrosshairView`: nur bei gesperrtem Cursor; im Deko-Bau-Modus nur in „Bearbeiten“ und dort immer `Idle`).
3. **Korallen sind leicht zu ernten:** jede gewachsene Koralle hat eine Ernte-Hitbox, die ihre gewachsene Form umschließt. Bei der Wildkoralle trifft der Klick auf jeden sichtbaren Teil.

## Bereits belegt
- Kugel: `Assets/Scripts/Gameplay/CoralPlantHandler.cs` `BuildCursor` (Z. 58–75), Felder `_cursor/_cursorRenderer/_cursorMat`, Farben `_colorValid/_colorInvalid`, Nutzung in `Update` (Z. 77–128), Aufräumen in `OnDestroy`. Sonst referenziert nichts die Kugel.
- Fadenkreuz: `Assets/Scripts/Gameplay/CrosshairView.cs` (Graphic-Punkt, Sichtbarkeit in `LateUpdate`), gebaut von `Assets/Editor/PlayerControlsSetup.cs` (~Z. 155–165, `CrosshairSize` 7, Sprite `UI/Skin/Knob.psd`, Weiß α 0,75) am HUD-Canvas.
- Pickup-Regel: `Assets/Scripts/Gameplay/PickupInputHandler.cs` (`RaycastAll` 200 m, `QueryTriggerInteraction.Collide`, sortiert, erstes `IPickupTarget` mit `CanBePickedUp`). Allokiert je Klick.
- Wildkoralle `Assets/Art/Corals/RandomCoral/RandomCoral.prefab`: Wurzel-`BoxCollider` fest, Size 4/10/4, **Center 0/0/0** → halbe Box im Boden, die gewachsene L-System-Form ragt seitlich heraus. Blase/Geweih: 4×4×4, Center y 2,36/2,5.
- `CoralGrowthBase.CombineMeshesAfterGrowing` (Z. 82–137): nach dem Wachsen liegt die kombinierte Mesh in der Wurzel-`MeshFilter` (lokaler Raum), Kinder inaktiv, dann `IsGrown = true` + `OnGrown`.
- `TerrainSpawner` Z. 83–91: `CoralHarvestTarget.Attach(obj, planted)`, danach `OnGrown`-Verdrahtung.
- `CoralHarvestTarget.Attach` (Z. 32–45) legt nur bei Korallen ohne Collider eine 3-m-Trigger-Box an.
- `PlayerAvatarFactory.TryLocalMeshBounds(space, parts, visibleOnly, out bounds)` (Z. 95) — wiederverwenden.
- `CameraObstacles`: Trigger blocken weder Spieler noch Kamera; `DecorPick.Select` ignoriert Nicht-Deko-Treffer; `CoralPlantHandler.FindTerrainHit` sucht nur das Terrain → eine zusätzliche Trigger-Box stört keinen dieser Strahlen.
- Theme: `categoryRing` (Ring-Sprite), `tradeShortageColor`; `TextStyleSpec.StencilYellow`.

## Entscheidungen (verbindlich)
1. **Core, pure:** `Assets/Scripts/Core/AimReticle.cs` mit
   - `enum AimReticleState { Idle, Pickup, Harvest, PlantValid, PlantNoSeedling, PlantNoGround }`
   - `enum AimTargetKind { None, Trash, Coral }`, `enum PlantAim { None, Valid, NoSeedling }`
   - `static class AimReticleRules { AimReticleState Resolve(AimTargetKind target, bool ringOpen, PlantAim plant); bool ShowsRing(state); string Caption(state); }` — Caption: „Aufheben“, „Ernten“, „Keine Setzlinge“, sonst leer. Nur ASCII + „ü“ (im Font vorhanden).
   - `static class CoralHitbox { Bounds Fit(Bounds localMesh); }` mit Konstanten `Padding = 0.3f` (je Seite), `MinSize = 1.5f` (je Achse), `MaxBelowPivot = 0.2f` (Unterkante nie tiefer als −0,2 m lokal; Höhe dafür von oben behalten).
2. **Ziel-Suche an einer Stelle (Gameplay):** neue `static class PickupTargeting` in `Assets/Scripts/Gameplay/PickupTargeting.cs`: `bool TryFind(Ray ray, out IPickupTarget target)` mit statischem Puffer `RaycastHit[32]`, `Physics.RaycastNonAlloc(ray, buffer, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)`, Treffer nach Distanz sortieren (nur die gefüllten), erstes `GetComponentInParent<IPickupTarget>()` mit `CanBePickedUp`. `PickupInputHandler` nutzt das (Verhalten gleich, nur ohne Allokation). `AimTargetKind` ableiten: `CoralHarvestTarget` → Coral, sonst Trash.
3. **Pflanz-Zustand:** `CoralPlantHandler` bekommt `public static PlantAim CurrentPlantAim { get; private set; }` — `None`, wenn Ring zu, Bewegung gesperrt oder kein Terrain-Treffer; sonst `Valid`/`NoSeedling` aus dem bestehenden `canPlant`. In `OnDestroy` auf `None`. Kugel-Code (BuildCursor, Felder, Material, Farben) löschen.
4. **Reticle-View:** `CrosshairView` erweitern (bleibt die einzige Fadenkreuz-Klasse). `[Inject] Construct(IDecorBuildMode, IInputService)` (Signatur erweitern; Injection läuft schon über den Scope — prüfen, wie `CrosshairView` heute injiziert wird, und die Registrierung anpassen, falls sie `Construct` explizit aufruft). Baut in `Awake` selbst zwei Kinder unter seinem eigenen RectTransform: „Ring“ (`Image`, `theme.categoryRing`, Fallback `Knob`-Sprite des eigenen Graphics nicht verwenden → ohne Sprite einfach kein Ring zeichnen) und „Caption“ (`TextMeshProUGUI`, zentriert, Breite 200). Theme über `InventoryTheme.OrDefault(null)`. Alle Kinder `raycastTarget = false`. In `LateUpdate`: Sichtbarkeit wie heute; wenn sichtbar und nicht im Deko-Bau: `PickupTargeting.TryFind(_input.GetPointerRay(), …)` (eine Abfrage je Frame, keine Allokation), `AimReticleRules.Resolve(kind, CoralRingInventory.IsVisible, CoralPlantHandler.CurrentPlantAim)`, Darstellung laut Tabelle. Farbe/Text nur bei Zustandswechsel setzen. Kein Editor-Menü nötig; `PlayerControlsSetup` nicht ändern.
5. **Hitbox (Gameplay):** in `CoralHarvestTarget` eine Methode `FitHitbox()`: misst `PlayerAvatarFactory.TryLocalMeshBounds(transform, new[] { transform }, true, out b)`, legt/aktualisiert ein Kind „HarvestHitbox“ (Layer = Layer der Koralle, `BoxCollider` `isTrigger = true`, Center/Size aus `CoralHitbox.Fit(b)`). Aufruf: in `Attach` direkt, wenn die Koralle kein `CoralGrowthBase` hat oder schon `IsGrown`; sonst einmal über `growth.OnGrown`. Genau ein Kind je Koralle (wiederverwenden bei erneutem Aufruf). Die bestehende Wurzel-Box und die Trigger-Fallback-Box bleiben unverändert (Spieler-/Kamera-Kollision ändert sich nicht). Keine MeshCollider (Performance), keine Prefab-Änderung.

## Nicht
- Keine Prefabs/Szenen/`Riff.unity` ändern, keine Editor-Menüs, keine neuen Theme-Felder, keine Aim-Assist-SphereCasts.
- `PlantCursorPreview`, `DecorBuildModeController`, `CameraObstacles` nicht anfassen.
- CLAUDE.md und Memory nicht anfassen.

## Tests
`Assets/Tests/EditMode/AimReticleTests.cs`:
- Resolve: Trash/Coral → Pickup/Harvest, auch bei offenem Ring und jedem `PlantAim`; Ring zu + None → Idle; Ring offen: Valid/NoSeedling/None → PlantValid/PlantNoSeedling/PlantNoGround; Ring zu + Valid → Idle.
- ShowsRing: true nur für Pickup, Harvest, PlantValid, PlantNoSeedling. Caption-Texte.
- CoralHitbox.Fit: Padding auf allen Achsen; winzige Mesh → MinSize; Mesh weit unter dem Pivot → Unterkante −0,2, Oberkante bleibt; Wildkorallen-Fall (breite Form 7×6×7 m bei Center (0,3,0)) wird vollständig umschlossen.

## Fertig, wenn
- Offline-Compile (Core → Gameplay → Tests, Vorgehen aus agent-rules) fehlerfrei, neue Tests unter Unity-Mono grün (die, die keine Engine brauchen; `Bounds` ist ein Struct — prüfen, ob es ohne Engine läuft, und im Bericht nennen).
- Keine Referenz mehr auf die Kugel.
- Bericht: geänderte Dateien, Abweichungen, Play-Test-Punkte (Klickfläche Wildkoralle, Reticle-Wechsel über Müll/Koralle/Terrain, Ring offen).
