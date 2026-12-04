# Aufgabe 4: Korallen-Ring als Kachel-Ring um den Spieler
Bericht: `.claude/agent-reports/4_coral_ring_tiles.md`. Zuerst `.claude/skills/delegate/agent-rules.md` lesen, dann in `CLAUDE.md` per Grep die Einträge „Reiter „Sammlung““, „Korallen planbar“ (Prompt 14), „Geweih-/Rote Koralle im Korallen-Ring“, „Schriftstil „Stencil Noir““ und „Deko-Bau-Modus“ (nur HUD-Canvas-Teil).

## Soll (Spielersicht)
- Mausrad-Klick öffnet/schließt den Korallen-Ring wie bisher. Statt 3D-Vorschauen wachsender Korallen erscheinen **flache Kacheln im Stil der Sammlung-Slots** (dunkler Slot-Hintergrund, dünner Messingrahmen, Korallen-Icon aus dem `CoralCatalog`, Messing-Badge mit Setzling-Anzahl unten links).
- Die Kacheln liegen **auf einem horizontalen Kreis um die Mitte des Spielermodells** (Höhe = Mitte der Modell-Bounds, nicht darüber). Die **gewählte Koralle sitzt immer auf der Kamera zugewandten Seite**, also vorn-mittig im Bild, und ist am größten. Kacheln weiter hinten werden kleiner und blasser; Kacheln hinter dem Spieler liegen im Bild hinter den vorderen.
- Mausrad / 1–9 wählen wie bisher (`CoralPlantHandler`); der Ring **dreht weich** (0,12 s) auf dem kürzesten Weg zur neuen Auswahl, auch über den Umbruch (letzte → erste).
- Unter der gewählten Kachel: Name (z. B. „Geweihkoralle“), darunter „zersetzt: Absperrung, Pylon · 18 m“ + Müll-Icons; bei 0 Setzlingen zusätzlich „Keine Setzlinge – crafte sie an einem Riff“ in Mangel-Farbe; bei nicht wählbarer Koralle stattdessen „Noch nicht freigeschaltet“.
- Ring öffnet/schließt mit 0,12 s Fade (unscaled). Schließt wie bisher bei Dialog, Craft-Menü, Deko-Bau-Modus.

## Bereits belegt
- `Assets/Scripts/Gameplay/CoralRingInventory.cs` (424 Z.): Option A/B 3D-Vorschauen (`BuildOptionA`, `BuildOptionB`, `BuildFallbackSphere`, `HiddenPos` y = −500, L-System wächst unsichtbar), TMP-Welt-Labels `_countLabels`, `BuildDecomposeInfo` mit `WorldIconRow`, Highlight per `MaterialPropertyBlock`, `PositionRing` ab `playerTransform.position + up * 1.2` (Z. ~277–320). Szenen-Werte in `Assets/Scenes/Riff.unity` ~Z. 28234: `ringRadius: 5`, `previewScale: 0.1`, `selectedScale: 0.5`, `playerTransform` gesetzt. Das Spielermodell ist bis ~10 m groß → Ring lag über/in ihm.
- Wählbar-Regel: `CoralPlantability.CanSelect(type, unlocks, seedlings)` (`Assets/Scripts/Core/CoralPlantability.cs`) — **einzige Regel**, nicht duplizieren.
- Auswahl: `CoralPlantHandler.OnSelectionChanged(int)` (statisch), Index = Slot in `ICoralSpawnService` (`CoralCount`, `GetCoralName`), Typ über `CoralTypeResolver.FromPrefabName`.
- Spielermodell: `PlayerController` ist per DI registriert (`GameLifetimeScope.cs` ~Z. 165, `.AsSelf()`), `ModelBounds` (lokal zum Spieler) + `ModelRadius` (`PlayerController.cs:37–38`); Weltmitte = `player.transform.TransformPoint(ModelBounds.center)` (so macht es `PlayerCameraRig.cs:72–74`).
- Kamera: `PS_TiltFive.Core.CameraHelper.Main`. `PlayerCameraRig` hat `[DefaultExecutionOrder(900)]`, `DecorBuildCamera` 950, `DialogCameraDirector` 1000.
- Slot-Look: `InventoryTheme` Felder `slotBackgroundSprite`/`slotBackground`, `slotFrame`/`slotFrameColor`/`slotFrameHover` (gelb = gewählt), `badge`/`badgeColor`/`badgeTextColor`/`badgeFontSize`/`badgeHeight`, `slotSize` 88, `slotIconPadding` 12, `silhouetteTint`, `seedlingEmptyTint`, `tradeShortageColor`, `inactive`, `textMuted`, `iconUnlock`, `iconCoral`. Vorbild für Aufbau: `CollectionSlotView.cs` + der Slot-Bau in `CollectionPanel`. Vorbild für eigenen Overlay-Canvas: `DecorBuildHudView.cs` ~Z. 490–510 (ScreenSpaceOverlay, `CanvasScaler` 1920×1080, `matchWidthOrHeight = 1`).
- Planungs-Text: `CoralPlanningText.Describe(_ecology, type, trashCatalog)`, `.Line(info)`, `info.Icons(trashCatalog)`, `info.IsEmpty` (`Assets/Scripts/Core/CoralPlanning.cs`). Namen: `CoralTypeNames.DisplayName(type, coralCatalog)`. Kataloge per `_resolver.TryResolve(out CoralCatalog)` / `TrashCatalog` (wie jetzt im Ring).

## Entscheidungen (verbindlich)
1. **Bildschirm-Overlay statt Welt-Objekte:** Ringpunkte werden in der Welt berechnet und per `cam.WorldToScreenPoint` auf einen eigenen Overlay-Canvas projiziert. Grund: Kacheln bleiben scharf, ungefoggt, stecken nie im Terrain. Punkte mit `z <= 0` (hinter der Kamera) → Kachel ausblenden.
2. **Core, pure C#: `CoralRingLayout`** (`Assets/Scripts/Core/CoralRingLayout.cs`) + `[Serializable] CoralRingSettings` (gleiche Datei):
   - Felder mit Defaults: `radiusFactor` 1.3, `minRadius` 2, `maxRadius` 14, `tileSize` 88 (Referenz-px bei 1080p), `selectedScale` 1.25, `backScale` 0.6, `backAlpha` 0.45, `rotateSmoothTime` 0.12, `fadeSeconds` 0.12, `captionGap` 12 (px unter der gewählten Kachel).
   - `static float RingRadius(float modelRadius, CoralRingSettings s)` = clamp(modelRadius × radiusFactor, min, max).
   - `static float SlotAngle(int index, float shownSelection, int count)` = (index − shownSelection) × 360 / count, gewrappt auf [−180, 180).
   - `static Vector3 SlotOffset(float angleDeg, Vector3 towardCamera, float radius)`: `towardCamera` y = 0, normalisiert (Länge < 0,001 → `Vector3.forward`), um Welt-Hoch um `angleDeg` gedreht, × radius. Winkel 0 = zur Kamera.
   - `static float Frontness(float angleDeg)` = (cos(angle) + 1) / 2 (1 vorn, 0 hinten).
   - `static float SlotScale(float frontness, bool selected, CoralRingSettings s)` = lerp(backScale, 1, frontness) × (selected ? selectedScale : 1).
   - `static float SlotAlpha(float frontness, CoralRingSettings s)` = lerp(backAlpha, 1, frontness).
   - `static float StepSelection(float shown, int target, int count, ref float velocity, float smoothTime, float dt)`: Differenz kreisförmig auf [−count/2, count/2) wrappen, `Mathf.SmoothDamp(shown, shown + delta, ref velocity, smoothTime, Infinity, dt)`, Ergebnis auf [0, count) wrappen. `count <= 1` → `target`.
   - `static void OrderBackToFront(IReadOnlyList<float> angles, List<int> result)`: Indizes nach Frontness aufsteigend (hinten zuerst; gleiche Frontness → kleinerer Index zuerst).
3. **Core, pure: `CoralRingSlotLine`** (View-Model, readonly struct oder Klasse): `Type`, `Name`, `Icon` (Sprite, Fallback `theme`-frei: null erlaubt), `Count`, `Selectable`, `DecomposeLine` (string, leer wenn `IsEmpty`), `DecomposeIcons` (List<Sprite>). Builder `static class CoralRingLines` mit `static List<CoralRingSlotLine> Build(int count, Func<int, CoralType> typeAt, ICoralUnlockService unlocks, ICoralSeedlingService seedlings, CoralCatalog coralCatalog, CoralEcologySettings ecology, TrashCatalog trashCatalog)` — `Selectable` ausschließlich über `CoralPlantability.CanSelect`.
4. **Gameplay: `CoralRingView`** (`Assets/Scripts/Gameplay/CoralRingView.cs`, MonoBehaviour, passive View, baut sich in `Awake` aus Code; `Initialize(InventoryTheme theme)` vor dem ersten Gebrauch):
   - Eigener `Canvas` ScreenSpaceOverlay, `sortingOrder` 90 (unter Deko-HUD 101), `CanvasScaler` wie `DecorBuildHudView`, kein `GraphicRaycaster`, `CanvasGroup` für den Fade (blocksRaycasts false).
   - API: `SetSlots(IReadOnlyList<CoralRingSlotLine>)` (poolt Kachel-Objekte, baut nur bei geänderter Anzahl neu), `SetAlpha(float)`, `SetSlotPose(int index, Vector2 screenPoint, float scale, float alpha, bool selected)`, `HideSlot(int index)`, `SetDrawOrder(IReadOnlyList<int> backToFront)` (`SetSiblingIndex`), `SetCaption(Vector2 screenPointBelowTile, CoralRingSlotLine line)`, `HideCaption()`. Bildschirm → Canvas über `RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, p, null, out local)`.
   - Kachel: Hintergrund (`slotBackgroundSprite`, Farbe `slotBackground`), Icon mit `slotIconPadding`, Rahmen (`slotFrame`, `slotFrameColor`; gewählt `slotFrameHover`), Badge unten links wie `CollectionSlotView` (Text = Anzahl, max „99+“). Zustände: wählbar + Anzahl > 0 → Icon weiß, Badge-Text `badgeTextColor`; wählbar + 0 → Icon × `seedlingEmptyTint`, Badge „0“ in `tradeShortageColor`; nicht wählbar → Icon × `silhouetteTint`, kein Badge, Schloss `iconUnlock` 22 px oben rechts in `inactive`. Icon null → `theme.iconCoral`. Alpha je Kachel über eine `CanvasGroup` auf der Kachel.
   - Caption: Name über `ThemeText.Apply(…, TextTier.Heading, 22, theme.text, …)`, Zeile 2 `TextTier.Caption` 16 in `textMuted` (= `DecomposeLine`), Icon-Reihe 22 px (Image-Pool, max. 4), Zeile 3 Caption 16: bei `!Selectable` „Noch nicht freigeschaltet“ in `inactive`, sonst bei `Count == 0` „Keine Setzlinge – crafte sie an einem Riff“ in `tradeShortageColor`, sonst ausgeblendet. Zentriert, oberer Rand `captionGap` px unter der Unterkante der gewählten Kachel.
5. **`CoralRingInventory` umbauen** (bleibt Controller, Name + GUID bleiben, statisches `IsVisible` bleibt, Öffnen/Schließen-Regeln Z. 75–80 und Decor-Kopplung bleiben):
   - Entfernen: alles zu 3D-Vorschauen und Welt-Labels (`BuildOptionA/B`, `BuildFallbackSphere`, `TryRemoveFallbackSphere`, `RemoveColliders`, `SetLayerRecursive`, `HiddenPos`, `_previews`, `_previewIsGrowing`, `_countLabels`, `BuildCountLabel`, `BuildDecomposeInfo`, `UpdateHighlight`-MPB, `_lockedColor`, `LockedScaleFactor`), Felder `playerTransform`, `ringRadius`, `previewScale`, `selectedScale`, `coralPreviews`, `countLabelOffset`.
   - Neu: `[Inject] private PlayerController _player;`, `[SerializeField] private CoralRingSettings _settings = new CoralRingSettings();`, `_theme` bleibt. In `Awake`: `CoralRingView` per `AddComponent` auf demselben GameObject (falls schon vorhanden: wiederverwenden), `Initialize(InventoryTheme.OrDefault(_theme))`.
   - `[DefaultExecutionOrder(1100)]`; Positionierung in `LateUpdate`, nur wenn sichtbar oder am Ausblenden: Mitte = Weltmitte der Modell-Bounds, Radius = `RingRadius(_player.ModelRadius)`, `towardCamera` = Kamera − Mitte; `_shownSelection` per `StepSelection` mit `Time.unscaledDeltaTime`; je Slot Welt-Punkt → Screen → `SetSlotPose`; Reihenfolge per `OrderBackToFront`; Caption an der gewählten Kachel (Screen-Punkt minus halbe skalierte Kachelhöhe). Kein `_player`/keine Kamera → nichts zeigen.
   - Neu aufbauen (`CoralRingLines.Build` → `SetSlots`): beim Öffnen, bei `OnSelectionChanged`, `OnSeedlingsChanged`, `OnCoralUnlocked`, `OnUnlocksRestored`. Beim Öffnen springt `_shownSelection` direkt auf die Auswahl (keine Dreh-Animation beim Öffnen).
6. `ICoralSpawnService.GetCoralPrefab` bleibt (nicht entfernen). `WorldIconRow` bleibt (nutzt `PlantCursorPreview`).

## Nicht
- Keine 3D-Modelle/RenderTextures im Ring, keine Maus-Klick-Auswahl im Ring (Cursor ist gesperrt).
- `CoralPlantHandler` nicht ändern (Auswahl-Logik und `PlantCursorPreview` bleiben). `CoralPlantability` nicht ändern.
- Keine neuen `InventoryTheme`-Felder, kein Editor-Menü, `Riff.unity` nicht von Hand editieren (überflüssige serialisierte Felder ignoriert Unity).
- Nicht anfassen: `CLAUDE.md`, Memory, SDK-Ordner.

## Tests
`Assets/Tests/EditMode/CoralRingLayoutTests.cs`:
- Gewählter Slot hat Winkel 0, `SlotOffset` zeigt genau zur Kamera (horizontal) mit Länge = Radius, auch wenn die Kamera schräg oben steht.
- Abstände 360/count; Wrap auf [−180, 180).
- `towardCamera` senkrecht (nur y) → Fallback forward.
- `Frontness` 1 vorn / 0 hinten; `SlotScale`/`SlotAlpha` monoton in Frontness; gewählt × selectedScale.
- `RingRadius` klemmt unten/oben, skaliert dazwischen.
- `StepSelection`: shown 4,0 → target 0 bei count 5 läuft nach oben über 5 ≡ 0 (nie über 3, 2 …), konvergiert ohne Überschießen (Simulation 60 Frames à 1/60 s), Ergebnis stets in [0, count); count 1 → target.
- `OrderBackToFront`: hintere zuerst, gewählter zuletzt, Gleichstand nach Index.
`Assets/Tests/EditMode/CoralRingLinesTests.cs` (echte `CoralUnlockService`/`CoralSeedlingService`, Kataloge null):
- gesperrt ohne Setzlinge → nicht wählbar; gesperrt mit Setzlingen → wählbar mit Anzahl; freigeschaltet mit 0 → wählbar, Count 0; Name-Fallback über `CoralTypeNames`; ohne Ecology → `DecomposeLine` leer.

## Fertig, wenn
- Offline-Compile (Core → Gameplay → Tests, Vorgehen siehe agent-rules) fehlerfrei; die neuen Tests unter Unity-Mono grün (Zahlen im Bericht; Tests, die native Unity-APIs brauchen, benennen).
- Keine Referenzen mehr auf die entfernten Felder/Methoden (Grep im Bericht).
- Bericht enthält: geänderte/neue Dateien, Abweichungen mit Begründung, Play-Test-Punkte (Ring-Höhe bei allen Spieler-Tieren, Lesbarkeit bei 16:9/21:9, Drehung über den Umbruch, Kacheln hinter dem Spieler), keine Editor-Menüs nötig.
