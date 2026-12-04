# 7 — Blasenkoralle als Plerogyra-Hügel

## Ausgangslage
- `BubbleCoralGrowth` war ein L-System (`BubbleCoralGrowth.cs`, Bauteil `bubbleMaterial 1.prefab`, blaue Klumpen). Die Hilfsfunktionen für prozedurale Korallen (`SeedFrom`, `PerpendicularBasis`, `Cross`, `Noise3D`) lagen nur in `WildCoralSkeleton`/`WildCoralMesh`, das Wachstums-/Mesh-Gerüst nur in `WildCoralGrowth`.

## Änderungen
- Neu Core: `ProceduralCoralMath.cs` (SeedFrom, PerpendicularBasis, Cross, Noise3D unverändert verschoben + `RotateAround`), `BubbleCoralShape.cs`, `BubbleCoralLayout.cs` (+ `CoralBubble`), `BubbleCoralMesh.cs`.
- Neu Gameplay: `ProceduralCoralGrowth.cs` (abstrakte Basis: dynamische Mesh, 0,2-s-Rebuild, SmoothStep-Wachstum, `growthSpeed <= 0` sofort, Seed aus Position, `CompleteGrowth`; `Start` sealed).
- Geändert: `WildCoralGrowth` erbt jetzt von `ProceduralCoralGrowth` (Form/Verhalten unverändert, `_growSeconds` bleibt serialisiert), `WildCoralSkeleton`/`WildCoralMesh` ohne die verschobenen Helfer, `WildCoralTests` auf `ProceduralCoralMath` umgestellt, `WildCoralSetup` nutzt `ProceduralCoralPreview`.
- `BubbleCoralGrowth.cs` (Klasse/GUID bleiben) komplett ersetzt: `_shape`, `_growSeconds` 12, Farben mint/creme/lavendel, Feld `bubbleMaterial` entfällt.
- Shader `Assets/Shaders/Corals/BubbleCoral.shader` (`Riff/Bubble Coral`).
- Editor: `ProceduralCoralPreview.cs` (`WriteMesh`, `TryLoadShader`), `BubbleCoralSetup.cs` (Menü `Riff → Setup Bubble Coral`).
- Tests: neu `BubbleCoralTests` (8), `ProceduralCoralMathTests` (4).

## Tests / Compile
- Offline-Compile (Core, Input, Gameplay, Tests, Editor, Infrastructure) fehlerfrei.
- `BubbleCoralTests`, `ProceduralCoralMathTests`, `WildCoralTests` unter Unity-Mono: 20/20 grün (inkl. Winding gegen Normalen, Höhe 1,8–3,2 m über 50 Seeds, Vertex-Monotonie, nur Kern bei growth 0; Wild-Form unverändert).
- Shader nicht kompiliert (kein Unity-Editor); nur sorgfältig gegen `WildCoral.shader` abgeglichen.

## Abweichungen
1. **Rim im Shader in Weltraum** (`worldPos` + `worldNormal` statt `viewDir`): `viewDir` ist Tangentenraum, die prozedurale Mesh hat keine Tangenten, der Rim wäre unzuverlässig.
2. **Blasen-Zentren wandern mit der Kuppel-Skala** (`0,4 + 0,6 × growth`), nicht nur die Radien wachsen. Sonst schweben kleine Blasen beim Wachsen über dem geschrumpften Kern.
3. **Bulge-Rauschen** wird an der Objektraum-Position (Zentrum + Offset) gesampelt statt rein blasen-lokal, damit nicht alle Blasen dasselbe Muster haben.
4. `AxisShort = Cross(AxisLong, AxisOut)` (Rechtssystem im Sinne der Cross-Formel), damit die Dreiecks-Windung für Kern und Blasen gleich ist.
5. `BubbleCoralGrowth.OnStarted` setzt `material.color` schon beim Start auf die gewürfelte Farbe, damit creme/lavendel nicht erst am Ende der 12 s umspringen.
6. `minCenterY` wird mit `overallScale` skaliert (wie „alles × overallScale“).

## Im Editor (Reihenfolge)
**Setup Bubble Coral** → (**Setup Wild Coral** nur nötig, falls das Prefab neu zugewiesen werden soll; `WildCoralSetup` wurde nur intern umgestellt) → **Setup Coral Catalog** → Szene speichern.

## Offen / Play-Test
- Blasengröße und Dichte (120 Blasen, ~17 000 Vertices), Kuppel ragt bis ~0,5 m unter den Pivot (Äquator-Blasen sinken in den Boden).
- Adern nah/fern (Fade über `fwidth`), Glanz/Rim im trüben Wasser, Helligkeit des Kerns.
- Wachstum (12 s, Blasen von unten nach oben), Bleichen/Recolor über `_Color`, Kosten des Rebuilds alle 0,2 s bei ~17 000 Vertices.
- Altes Prefab-Feld `bubbleMaterial` bleibt als totes Feld im YAML, Unity ignoriert es.
