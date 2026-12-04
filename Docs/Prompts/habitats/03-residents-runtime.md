# 03 — Agent C: Bewohner zur Laufzeit

Lies zuerst `Docs/Prompts/habitats/00-overview.md`, `CLAUDE.md` (Tierbewegung + Schwarmverhalten: `AnimalSteering`,
`AnimalMovementBase`, `FlockManager`, `SteeringMath`, `SpatialHashGrid`; Unterwasser-Look: `UnderwaterCameraEffect.Clarity`,
`SurfaceHeight`, `UnderwaterSurfaceMath.CameraSurfaceMargin`; `TickStagger`, `TrashLocatorMath.Lod`) und die
Abschlussberichte von Agent A (API `IHabitatService`) und B (Prefabs, Clips) am Ende dieses Auftrags.

## Aufgabe
1. **Director (Gameplay, EntryPoint oder MB per Build-Callback an einem Laufzeit-Objekt „HabitatSystem“):** hört auf
   `OnHabitatInhabited(habitat, restored)`, `OnHabitatVacated`, `OnHabitatMoved`; baut je bewohntem Lebensraum eine
   Bewohner-Gruppe aus `HabitatSpeciesCatalog` (Gruppengröße im Bereich, deterministisch aus der Habitat-Id gewürfelt,
   damit sie nach dem Laden gleich ist; `alternatePrefab` mit `alternatePrefabChance`; Größe ± `sizeVariance`).
   Fehlt ein Prefab: Warnung einmal je Art, Lebensraum bleibt ohne Tiere (Logik + Bonus laufen weiter).
2. **Bewegung je `HabitatMovementStyle`** — Mathe pure in Core (`HabitatResidentMath` o. ä., getestet), Gameplay nur
   Transform/Animation:
   - *Family:* dicht an der Anker-Deko (Position aus `IDecorCoralService.Find(anchorHandle)`), kurze Ausflüge im
     `homeRadius`, zurückhuschen; die Jungen folgen den Eltern.
   - *School:* Boids (Separation/Alignment/Cohesion) in einer Kugel um das Zentrum. Prüfe, ob `FlockManager` sauber je
     Gruppe zur Laufzeit konfigurierbar ist (Bounds Sphere relativ zum Manager, Prefab, Anzahl); wenn ja wiederverwenden,
     sonst `SteeringMath`/`SpatialHashGrid` direkt nutzen — **kein** Copy-Paste des FlockManagers. Flucht vor dem Spieler
     kurz und weich, danach zurück in den Radius.
   - *Drift:* langsames Schweben mit Puls (Mantel zusammenziehen = Schub), leichte Strömungsdrift, bleibt im Radius.
   - *Glide:* weite Kreise über dem Zentrum mit Banking + Höhenwelle (vgl. `MantaRayMovement`/`AnimalApproach.circleWhenArrived`).
   - *Patrol:* zwei Tiere patrouillieren versetzt am Rand von `homeRadius`, Schwanzwedeln prozedural falls kein Clip.
   Für alle: Höhenband über `Terrain.SampleHeight`, unter `SurfaceHeight − Marge`, weiches Wenden statt Springen, Ausweichen
   vor sichtbaren Collidern nach `CameraObstacles`-Regel nur wo billig (Raycast gestaffelt), sonst nicht nötig.
   Modelle ohne Animation: prozedurales Wackeln (Yaw-Sinus), mit Clip: Animationstempo ∝ Geschwindigkeit.
3. **Einzug/Auszug:** bei `restored` sofort am Platz; sonst starten die Tiere 20–30 m außerhalb (Richtung weg vom Spieler,
   über Grund) und schwimmen herein; ist der Spieler > 60 m entfernt, direkt im Radius. Auszug: Richtung nach außen,
   ausblenden (Skalierung/Alpha), dann zerstören. `OnHabitatMoved`: Ziel umsetzen, Tiere schwimmen hinterher.
4. **Leuchtkalmar:** Emission per `MaterialPropertyBlock` (keine Material-Kopien) pulsierend je Tier versetzt, heller bei
   trübem Wasser (`UnderwaterCameraEffect.Clarity`) — Formel pure + getestet, `glowIntensity` aus dem Katalog.
5. **LOD/Performance:** Distanz zur Kamera gestaffelt alle 0,3 s (`TickStagger`, Hysterese wie `TrashLocatorMath.Lod`):
   > 70 m → Renderer + Simulation + Animator aus. Keine Allokationen je Frame, Gruppen-Pooling ist optional.
6. **Isolation:** keine Collider, Layer „Ignore Raycast“, nicht in `SharkMovement.Active`, keine Quest-Komponenten, nicht im
   `IAnimalSpawnService`. Prüfe, dass `FlockManager`-Schwärme der Szene die Bewohner nicht als Hindernis sehen.
7. **DI:** Bindings/Build-Callback im `GameLifetimeScope` ergänzen (A hat Service + Felder angelegt).
8. **Tests:** Ziele bleiben im Radius + Höhenband, Family bleibt nah am Anker, Glide-Kreis, Patrol versetzt, Einzug-Startpunkt
   außerhalb + weg vom Spieler, deterministische Gruppengröße je Id, Glow-Formel, LOD-Hysterese.

## Nicht deine Dateien
Core-Regeln/Service (A — Bugs dort nur minimal fixen und im Bericht nennen), Editor-Menü/Prefabs (B), UI, `CLAUDE.md`,
Memory (D).
