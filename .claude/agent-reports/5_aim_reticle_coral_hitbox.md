# 5 — Reticle statt Kugel + Ernte-Hitbox

## Ausgangslage
Kugel `CoralPlacementCursor` in `CoralPlantHandler.BuildCursor`; Fadenkreuz war nur ein Punkt (`CrosshairView`); Pickup-Suche in `PickupInputHandler` mit `RaycastAll` (allokiert).

## Änderungen
- NEU `Assets/Scripts/Core/AimReticle.cs`: `AimReticleState`, `AimTargetKind`, `PlantAim`, `AimReticleRules` (Resolve/ShowsRing/Caption), `CoralHitbox.Fit` (Padding 0,3, MinSize 1,5, MaxBelowPivot 0,2).
- NEU `Assets/Scripts/Gameplay/PickupTargeting.cs`: `TryFind(Ray, out IPickupTarget)` mit `RaycastNonAlloc` (Puffer 32), Insertion-Sort nach Distanz.
- `PickupInputHandler`: nutzt `PickupTargeting`.
- `CoralPlantHandler`: Kugel, Material, Farben, `BuildCursor` entfernt; `public static PlantAim CurrentPlantAim` (nur bei offenem Ring + Terrain-Treffer + Bewegung frei, sonst None; None in `OnDestroy`).
- `CrosshairView`: `Construct(IDecorBuildMode, IInputService)`; baut in `Awake` „Ring“ (`theme.categoryRing`, 26 px, Pop 0,7 → 1 in 0,08 s unscaled) und „Caption“ (TMP, Caption-Stufe 16, `ThemeText.Shadow`, 10 px unter dem Ring); je Frame eine Abfrage, Zustand nur bei Wechsel angewendet; im Deko-Bau immer Idle; PlantNoGround = Punkt α 0,4.
- `CoralHarvestTarget`: `FitHitbox()` + Aufruf in `Attach` (sofort, wenn ohne `CoralGrowthBase` oder schon `IsGrown`, sonst über `OnGrown`); ein Kind „HarvestHitbox“ (Trigger-BoxCollider, Layer der Koralle), wiederverwendet.
- NEU `Assets/Tests/EditMode/AimReticleTests.cs`.

## DI
Keine Änderung nötig: `GameLifetimeScope.cs:202` injiziert `CrosshairView` per `resolver.Inject`, die erweiterte `[Inject] Construct`-Signatur genügt (`IInputService` ist registriert).

## Tests / Compile
- Offline-Compile mit Roslyn aus Unity 2021.3.11: Core fehlerfrei; Gameplay nur die 3 bekannten `Unity.VisualScripting`-Fehler (RedComponentGrowth, StaghornCoralGrowth, TreeGrowth), keine in meinen Dateien. Test-Datei kompiliert im Mini-Runner.
- 13/13 Testfälle unter Unity-Mono grün (eigener Reflection-Runner mit NUnit-Attributen). `Bounds` als Struct läuft ohne Engine, `Bounds.Contains` nicht (nativer Aufruf), daher prüft der Wildkorallen-Test min/max manuell.

## Abweichungen
- `Fit_MeshFarBelowPivot`: Testmesh so gewählt (Höhe nach Clamp ≥ MinSize), weil MinSize sonst die Oberkante anhebt (bei sehr kleiner Restbox wächst die Box nach oben, Unterkante bleibt).
- `CurrentPlantAim` ist bei geschlossenem Ring None (wie im Prompt); die Idle-Regel greift zusätzlich in `Resolve`.

## Editor
Nichts auszuführen (kein Menü, `PlayerControlsSetup` unverändert). Der bestehende Punkt in der Szene bekommt Ring/Caption zur Laufzeit.

## Play-Test
Klickfläche Wildkoralle (alle sichtbaren Teile); Reticle-Wechsel über Müll/Koralle/Terrain; Ring offen (Valid/Keine Setzlinge/NoGround, Linksklick auf Müll/Koralle hat Vorrang); Lesbarkeit der Caption bei hellem Wasser; Hitbox bei Korallen, die erst beim Laden mit growthSpeed 0 wachsen (OnGrown); keine Blockade von Müll hinter Korallen ohne Ernte.
