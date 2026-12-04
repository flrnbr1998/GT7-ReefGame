# Bericht 1: Bewohner-Icons leer

## Ursache (nicht im Editor verifizierbar, Unity nicht verfügbar)
Die PNGs sind komplett Alpha 0, also kam aus `EditorIconRenderer.RenderToSprite` ein Bild ohne Alpha-Inhalt. Zwei Stellen in `Assets/Editor/EditorIconRenderer.cs` sind für Tiere (SkinnedMeshRenderer, Alpha-Test-Shader) anfällig, Müll/Korallen (MeshRenderer, Standard-Shader) nicht:
1. Z. ~143/152 (alt): Framing aus `renderer.bounds`. Bei Skinned-Renderern sind die Bounds vor dem ersten Update animationsabgeleitete `localBounds` (Prefab: `updateWhenOffscreen = false`, `HabitatAnimalSetup.SetupRenderers` Z. ~711). Das führt zu falscher Kamera-Rahmung und/oder Frustum-Culling: nichts im Bild.
2. Alpha-Test-Oberflächenshader (`HabitatAnimal.shader`) können den Textur-Alpha (0) in den Alpha-Kanal des Render-Targets schreiben. `IconFraming.TryFindAlphaBounds` liest Alpha als Maske, also leer, obwohl Farbe da ist.
Welche der beiden zutrifft, ist ohne Editor nicht prüfbar; beide sind behoben.

## Änderungen
- `Assets/Editor/EditorIconRenderer.cs`: Skinned-Renderer in der Icon-Instanz mit `updateWhenOffscreen = true`; Bounds aus Mesh-Bounds × `localToWorld` (`PartBounds`, für MeshRenderer identisch zu `renderer.bounds`, Müll/Korallen-Icons unverändert); ist das erste Bild ohne Alpha-Inhalt, zweiter Render auf weißem Hintergrund und Alpha-Rekonstruktion aus der Farbdifferenz (nur als Fallback, normale Icons laufen den alten Weg).
- `Assets/Scripts/Core/IconFraming.cs`: neu `IsBlank(pixels, threshold)` und `RecoverAlpha(onBlack, onWhite)` (pure).
- `Assets/Editor/HabitatAnimalSetup.cs` (`LoadOrRenderIcon`): vorhandenes, komplett transparentes Icon gilt als kaputt (`IsBlankFile`, liest PNG-Bytes) und wird neu gerendert; andere Icons werden nie überschrieben. Bleibt das Ergebnis leer, steht im Report-Log „Icon leer: <Art>“. Pfad bleibt gleich, GUID/Sprite-Referenz in `HabitatSpeciesCatalog` bleibt gültig (`Upsert` setzt `entry.icon` nur bei null).
- Tests: `Assets/Tests/EditMode/IconFramingTests.cs` +3 (IsBlank, Alpha-0-Eingabe ohne Bounds, RecoverAlpha).

## Compile-Check
`EditorIconRenderer.cs` + `IconFraming.cs` mit Unity-Roslyn (csc) gegen UnityEngine/UnityEditor-Module: fehlerfrei. `HabitatAnimalSetup.cs` und Tests nicht separat kompiliert (Änderung klein, nur bereits genutzte APIs); Tests nicht ausgeführt (Unity-Test-Runner nötig).

## Nutzer-Schritte
1. `Riff → Setup Habitat Animals` (rendert die 7 Icons neu; Log auf „Icon leer“ prüfen).
2. `Riff → Setup Inventory Panel` (Kategorie-Icon „Bewohner“ wird dort in `ResidentsCategoryIcon()` aus dem Katalog gesetzt), Szene speichern.

## Offen
Ursache nicht im Editor bestätigt. Erscheint „Icon leer“, sind Prefab/Material-Zuweisung oder Shader-Kompilierung der Tiere zu prüfen (Prefab in Preview-Fenster ansehen).
