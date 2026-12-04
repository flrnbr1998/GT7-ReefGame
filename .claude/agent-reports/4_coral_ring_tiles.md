# Bericht 4: Korallen-Ring als Kachel-Ring

## Ausgangslage
`CoralRingInventory.cs` baute 3D-Vorschauen (Option A/B, `HiddenPos`, Welt-TMP-Labels) und positionierte sie ab `playerTransform.position + up * 1.2` mit festem Radius (Szene 5 m) -> bei bis ~10 m großen Spielermodellen lag der Ring im/über dem Modell.

## Änderungen
- NEU `Assets/Scripts/Core/CoralRingLayout.cs`: `CoralRingSettings` + `CoralRingLayout` (RingRadius, SlotAngle, SlotOffset, Frontness, SlotScale, SlotAlpha, StepSelection, OrderBackToFront).
- NEU `Assets/Scripts/Core/CoralRingSlotLine.cs`: `CoralRingSlotLine` + `CoralRingLines.Build` (Wählbarkeit nur über `CoralPlantability.CanSelect`).
- NEU `Assets/Scripts/Gameplay/CoralRingView.cs`: passive Overlay-View (Canvas 90, Kacheln im Sammlung-Slot-Stil, Caption).
- UMGEBAUT `Assets/Scripts/Gameplay/CoralRingInventory.cs`: Controller, `[DefaultExecutionOrder(1100)]`, `[Inject] PlayerController`, `_settings`, Projektion in `LateUpdate`, Fade 0,12 s, Rebuild bei Öffnen/Auswahl/Setzlinge/Unlock/UnlocksRestored.
- NEU Tests `Assets/Tests/EditMode/CoralRingLayoutTests.cs`, `CoralRingLinesTests.cs`.

## DI
Keine neuen Bindings (`PlayerController` und `CoralRingInventory` waren registriert). `CoralRingView` wird per `AddComponent` am Ring-GameObject angelegt.

## Tests / Compile
- Offline-Compile (Roslyn aus Unity 2021.3.11): Core fehlerfrei; Gameplay nur die 3 vorbestehenden `Unity.VisualScripting`-Fehler (TreeGrowth, RedComponentGrowth, StaghornCoralGrowth), keine in meinen Dateien; Tests kompiliert.
- Unter Unity-Mono ausgeführt: 13/13 grün (keine native API nötig).
- Grep nach entfernten Feldern/Methoden (BuildOptionA/B, BuildFallbackSphere, _countLabels, coralPreviews, previewScale, HiddenPos …): keine Treffer in Assets/*.cs.

## Abweichungen
- `SlotOffset` dreht per ausgeschriebener Sinus/Kosinus-Rotation um Welt-Hoch statt `Quaternion.AngleAxis` (nativer Aufruf, sonst nicht unter Mono testbar); gleiches Ergebnis (Unity-Konvention).
- `CoralRingView.Initialize(theme, tileSize = 88)` hat einen optionalen zweiten Parameter, damit die Kachelgröße aus `CoralRingSettings.tileSize` kommt; zusätzlich Property `ScaleFactor` (Canvas-Skalierung), damit der Controller Caption-Abstand in Bildschirm-Pixeln rechnen kann.
- `Hide()` blendet nur über den Fade aus (Kacheln bleiben bis Alpha 0 sichtbar); `IsVisible` wird sofort false (wie vorher).
- Alte serialisierte Felder in Riff.unity (`playerTransform`, `ringRadius`, …) werden von Unity ignoriert; `_settings` kommt mit Defaults (Szene nicht editiert).

## Im Editor
Kein Menü nötig. Nur Play-Test.

## Offen / Play-Test
- Ring-Höhe/-Radius bei allen Spieler-Tieren (Radius = ModelRadius × 1,3, 2–14 m).
- Lesbarkeit bei 16:9 / 21:9 (Canvas height-matched).
- Drehung über den Umbruch (letzte -> erste), Kacheln hinter dem Spieler (Draw-Order).
- Caption-Layout (Name, zersetzt-Zeile, Icons, Hinweiszeile) und Zeichen „–“ im Hinweistext.
