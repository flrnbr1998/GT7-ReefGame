# 6 — Wildkoralle als Fingerkoralle (Stylophora)

## Ausgangslage
`LSystemGrowth` (Prefab RandomCoral) setzte ~100 `CoralSeed`-Instanzen (je 12 Kugeln) zu langen Ketten zusammen. Jetzt prozedurales Einzel-Mesh.

## Änderungen
- `git mv` `LSystemGrowth.cs(.meta)` -> `Assets/Scripts/Gameplay/WildCoralGrowth.cs(.meta)` (GUID `681eed5f…` erhalten), neue Klasse `WildCoralGrowth : CoralGrowthBase` (Mesh-Wachstum 15 s, Rebuild alle 0,2 s, growthSpeed <= 0 = sofort fertig, Seed aus `SeedFrom(position)`, Bleach/Recolor blenden zusätzlich `_PolypColor`/`_PolypEmission` 1 s; Property `Shape`).
- `CoralGrowthBase.cs`: `InitCoralLight()` und `CompleteGrowth(Color)` herausgezogen; L-System-Pfad ruft sie auf (Verhalten der anderen Korallen unverändert).
- Core neu: `WildCoralShape.cs`, `WildCoralSkeleton.cs` (+ `WildCoralBranch`), `WildCoralMesh.cs` (pure, ohne Quaternion/Mesh).
- `Assets/Shaders/Corals/WildCoral.shader` (`Riff/Wild Coral`).
- `Assets/Editor/WildCoralSetup.cs` (Menü `Riff → Setup Wild Coral`).
- `Assets/Tests/EditMode/WildCoralTests.cs` (8 Tests).

## Tests / Compile
- Offline-Compile (Core, Input, Gameplay, Tests, Editor, Infrastructure) fehlerfrei.
- `WildCoralTests` 8/8 grün unter Unity-Mono (inkl. Höhe 3–7 m und Breite <= 1,6 × Höhe für 50 Seeds, Windungsrichtung gegen Normalen, Monotonie über growth).
- Shader NICHT kompiliert (kein fxc/Editor geprüft); Unity prüft ihn beim Import, `Setup Wild Coral` bricht bei Shader-Fehler ab.

## Abweichungen
- `Quaternion`-freie Basis `PerpendicularBasis`/`Cross` als öffentliche Helfer in `WildCoralSkeleton`.
- Alte `defaultReferences` (branchPrefab) bleiben in der .meta stehen (harmlos).

## Editor-Reihenfolge
**Setup Wild Coral** → **Setup Coral Catalog** → Szene speichern.

## Offen / Play-Test
Größe (4–6 m?), Polypen-Dichte aus Nähe/Ferne (`_PolypSpacing`/`_PolypSize`), Wachstums-Animation (Mesh-Rebuild-Kosten), Bleichen/Recolor der Polypen, gleiche Form nach Laden, Box-Collider-Größe, Prefab-Material-Instanz.
