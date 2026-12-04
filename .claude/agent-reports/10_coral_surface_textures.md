# 10 — Oberflächen-Texturen für Geweih- und Wildkoralle

## Ausgangslage
Beide Shader hatten nur prozedurale Farben; die Meshes haben keine UVs/Tangenten (`ProceduralCoralGrowth.RebuildMesh`, `ProceduralCoralPreview.WriteMesh`).

## Änderungen
- Neu `Assets/Scripts/Core/SeamlessTile.cs` (Crop, Resample, MakeSeamless, ToDetail, RenormalizeNormals) + `Assets/Tests/EditMode/SeamlessTileTests.cs`.
- `ProceduralCoralMath.Tangents` (+ Test in `ProceduralCoralMathTests`); `ProceduralCoralGrowth` (Feld `_tangents`, `SetTangents`) und `ProceduralCoralPreview.WriteMesh` setzen Tangenten.
- Neu `Assets/Editor/CoralSurfaceTextureSetup.cs` (Menü `Riff/Setup Coral Surface Textures`, `ApplyTo(Material, name)`); `StaghornCoralSetup`/`WildCoralSetup` rufen `ApplyTo` am Ende.
- `StaghornCoral.shader`, `WildCoral.shader`: `_DetailTex` (grey), `_DetailStrength` (0,5 / 0,4), `_SurfaceNormal`, `_NormalStrength` 0,8, `_TileSize` (0,6 / 0,5), `_TriplanarSharpness` 4; Input `objN/wT/wB/wN`; triplanares Detail auf den Körper, Whiteout-Relief mit Fade und Maske (Geweih `1-color.b`, Wild `1-ring`); Header-Kommentar ergänzt. Alles andere unverändert.

## Tests / Compile
- Unter Unity-Mono (csc aus DotNetSdkRoslyn + mono.exe, Reflection-Runner): `SeamlessTileTests` 9/9, `ProceduralCoralMathTests` 5/5 grün. Wild-/Staghorn-/Bubble-/Table-Tests nicht neu gelaufen (Formcode unverändert; nur die Mesh-Schreibstellen bekamen Tangenten).
- Compile fehlerfrei: SeamlessTile, ProceduralCoralMath, ProceduralCoralGrowth, CoralSurfaceTextureSetup, ProceduralCoralPreview, Staghorn-/WildCoralSetup gegen Library/ScriptAssemblies + Unity-Module.
- Shader: Surface-Shader lassen sich ohne Unity nicht kompilieren. Der CG-Körper (surf + Hilfsfunktionen) wurde mit Stubs für Unity-Makros per fxc (ps_3_0) kompiliert: fehlerfrei, ~316 (Geweih) / ~309 (Wild) Slots, 6 Texture-Samples. Die vertex-Funktion und der Surface-Compile selbst sind ungeprüft.
- Kachel-Pipeline offline (Python/PIL, gleiche Schritte) auf die echten PNGs: Vorschauen `*_preview_2x2.png` im Scratchpad angesehen.

## Abweichungen
- **Wild-Ausschnitt geändert: x 418, y 520, w 148, h 490** (statt 400/520/180/490). Im Quellbild liegen bis x≈415 und ab x≈572 gestreckte Padding-Streifen (v. a. bei y 780–880); mit 400–580 erschienen sie als Streifen in der Kachelung. Geweih bleibt x 556, y 400, w 180, h 580 (sauber von x≈548 bis zur Naht bei 744).
- In der 2×2-Kachelung bleiben dezente Nähte bei 50 % der Kachel nahe den Rändern (Kante des Original-Ausschnitts im verschobenen Anteil); inhärent im vorgegebenen MakeSeamless, nicht korrigiert. Geweih-Muster wirkt durch das Seitenverhältnis 180×580 → 512² horizontal gestreckt.
- Textur-Hilfsfunktion im Shader aufgeteilt in `TriplanarDetail` + `ApplyRelief` (gleicher Code wie vorgegeben).

## Editor-Reihenfolge
**Setup Coral Surface Textures** → **Setup Coral Catalog** (Icons) → Szene speichern. (Alternativ nach dem ersten Lauf Setup Staghorn/Wild Coral erneut.) Es werden nur `Assets/Art/Corals/SurfaceTextures/*` erzeugt; Quell-Importer bleiben unberührt.

## Offen / Play-Test
Relief-Stärke nah/fern (Fade bei 64 px Kachel), Triplanar-Übergänge an schrägen Ästen, Kachelgröße 0,6/0,5 m, Polypen/Spitzen noch klar, Bleichen/Recolor, Kosten der 6 zusätzlichen Samples, Shader-Compile in Unity, Tangenten bei Mesh-Rebuild (Kosten minimal).
