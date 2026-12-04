# 8 — Geweihkoralle (Acropora cervicornis)

## Ausgangslage
`StaghornCoralGrowth` war ein L-System (Script-GUID `e1c54af4e9fe9e646804dd4b6a9f765c`, `treePrefab`, `isStaghornCoral`). Neu: eigenes prozedurales Mesh wie Wild-/Blasenkoralle.

## Änderungen
- Neu Core: `CoralBranch.cs` (aus `WildCoralBranch` umbenannt), `CoralTubeMesh.cs` (`AddStrips`/`AddCap` aus `WildCoralMesh`, optional `colors` + `colorAt`), `StaghornCoralShape.cs`, `StaghornSkeleton.cs` (ein `CoralBranch` je Segment, `Level` = Segmente ab Boden, nach Level sortiert), `StaghornMesh.cs` (Vertexfarbe r Basis-Verdunklung, b helle Spitze).
- Geändert: `WildCoralSkeleton.cs`, `WildCoralMesh.cs` (nutzt `CoralTubeMesh`), `WildCoralGrowth.cs` (Typname), `StaghornCoralGrowth.cs` (Inhalt ersetzt, GUID/Datei bleiben, erbt `ProceduralCoralGrowth`, 18 s, Farben orange/violett/rosa).
- Neu: `Assets/Shaders/Corals/StaghornCoral.shader` (`Riff/Staghorn Coral`), `Assets/Editor/StaghornCoralSetup.cs` (Menü `Riff → Setup Staghorn Coral`), Test `StaghornCoralTests.cs`; `WildCoralTests` um Snapshot-Test ergänzt; Kommentar in `ProceduralCoralPreview.cs`.
- Keine neuen DI-Bindings.

## Tests / Compile
- Wildkoralle bitgleich: Snapshot Seed 1234 vor dem Umbau gemessen (4140 Vertices, 21672 Indizes, Summen x/y/z) und danach identisch; als `Mesh_Seed1234_MatchesSnapshotBeforeTubeRefactor` im Test.
- Unter Unity-Mono (Roslyn + mono.exe, Reflection-Runner): `WildCoralTests`, `StaghornCoralTests`, `BubbleCoralTests` 27/27 grün (inkl. Winding, Größe über 50 Seeds, Segmente <= 400, Spitzenfarbe, Monotonie).
- Offline-Compile: Core, Input, Gameplay (mit Stub für `FMODEvents` aus Assembly-CSharp) fehlerfrei; Editor + Infrastructure: nur Fehler in `Assets/VRM/Editor` (Drittanbieter, nicht von mir), keine in meinen Dateien. Tests-Assembly: nur der bekannte Editor-Bezug in `StoryChainFlowTests` (AssetDatabase), nicht meine.

## Abweichungen
- `overallScale` Default **1,0 statt 1,5**: mit 1,5 ergaben die vorgegebenen Defaults Höhen 4,6–8,0 m (Ø 6,3), der Test (2,5–6 m) und das Soll (3–5 m) waren so nicht erfüllbar. Mit 1,0: Höhe 3,1–5,3 m (Ø 4,2), Breite Ø 5,0 m, max. Breite/Höhe 1,8, Ø 155 Segmente (max. 250).
- Seitenast-/Ast-Endradius = min(`tipRadius`, Startradius), damit Radien nie steigen (kleiner Seitenast sonst unter `tipRadius`).
- Im Test „Segment-Ende über `minEndHeight`“ nur für Segmente mit Eltern geprüft (Stamm-Start liegt per Vorgabe unter dem Boden; die Regel hebt aber auch Stämme an).

## Editor-Reihenfolge
**Setup Staghorn Coral** → **Setup Coral Catalog** → Szene speichern. (Menü legt `StaghornCoral.mat`, `StaghornCoralPreview.asset` in `Assets/Art/Corals/Stackhorn/` an und belegt nur `StackhornCoralObject.prefab`; `treePrefab`-Feld im Prefab bleibt als totes Serialisierungsfeld, Unity ignoriert es.)

## Offen / Play-Test
Astdichte und -dicke, Leuchten der Spitzen, Koralliten nah/fern (Ausblenden), Kosten bei bis zu ~250 Segmenten (Rebuild alle 0,2 s während des Wachstums), Collider-Größe des ausladenden Busches (BoxCollider = Preview-Bounds, Seed 1234; andere Seeds können abweichen), Gelenke/Spitzen-Übergang.
