# Prompt: Deko-Platzierung reparieren (Größe, Bodenkontakt, Neigen)

Lies zuerst `CLAUDE.md` (Abschnitt „Deko-Korallen“, PC-Eingabe B/R/T/+/−/N/F, Prompt 10). Betroffen:
`Assets/Scripts/Core/DecorPlacement.cs` (`DecorPlacementMath`), `Assets/Scripts/Gameplay/DecorPlacementHandler.cs`,
`Assets/Scripts/Input/PCInputService.cs` (`GetDecorTiltAxis` = `HeldWithShift(KeyCode.T)`), `DecorGardenView`/`PlacedDecorView`,
`Config/DecorCoralCatalog`, `DecorCoralService` (Save), Tests `CoralEconomyTests` + ggf. neue `DecorPlacementMathTests`.

## Probleme aus dem Play-Test
1. **Größe:** maximal 2× — gewünscht bis **10×**. Grenzen kommen per `ClampScale(scale, min, max)` von außen (Katalog/Handler):
   finde, wo 0,5/2 herkommen, hebe das Maximum auf 10 (eine Stelle, ggf. Feld im `DecorCoralCatalog` je Eintrag mit Default 10).
   Bei 10× soll `ScaleFactorPerSecond` sich nicht träge anfühlen (z. B. 2,5/s, multiplikativ bleibt). Größen-Anzeige im Label prüfen.
   Gespeicherte Spielstände mit Werten ≤ 2 bleiben gültig.
2. **Schweben:** Korallen schmiegen sich nicht an den Boden. Ursachen prüfen: Pivot „unten mittig“ stimmt bei geneigten/gedrehten
   oder skalierten Modellen nicht mehr (Unterseite der Bounds ragt über den Grund, am Hang hängt eine Seite in der Luft);
   Raycast trifft evtl. etwas anderes als das Terrain (Müll, Trigger, Deko selbst). Lösung als **pure Funktion in Core**
   (wie `PlayerMotionMath.MinPivotHeight`): Unterseite der lokalen Mesh-Bounds als Probenraster, mit Rotation × Skalierung
   transformiert, je Probe Bodenhöhe per Sampler-Delegate, Pivot so setzen, dass der **höchste Kontakt** den Boden berührt,
   plus kleines Einsinken (`sinkDepth`, z. B. 5 % der Höhe, damit kein Spalt bleibt). Gilt für Vorschau **und** Platzieren.
   Nur Terrain als Boden (oder `CameraObstacles`-Regel wiederverwenden), nie andere Deko/Müll/Trigger.
3. **Rotation:** R funktioniert „einigermaßen“, **T macht gar nichts**. Debuggen: kommt `GetDecorTiltAxis` ≠ 0 an (T evtl. von
   anderer Stelle belegt/abgefangen, Bewegungs-Sperre im Deko-Modus)? Wird `_tilt` in `Orientation` wirklich sichtbar
   (Neigung um die lokale X-Achse eines rotationssymmetrischen Modells ist kaum zu sehen; Vorschau übernimmt Rotation?).
   Ziel „beliebig rotieren“: Neigen ohne ±35°-Grenze-Gefühl → Grenze auf z. B. ±90° anheben, zweite Neigeachse (Rollen, z. B.
   Taste Y/Z oder Shift-Variante klar dokumentiert), R/T flüssiger (Tempo prüfen, optional Mausrad + Taste gehalten). Alle Eingaben
   nur über `IInputService` (+ Test-Doubles nachziehen). Bodenkontakt aus Punkt 2 muss nach jedem Drehen/Neigen neu gelten.

## Regeln
- Clean Architecture/VContainer wie im Projekt; Mathe in Core, pure, mit EditMode-Tests (Bodenkontakt flach/Hang/Stufe,
  geneigt, skaliert 0,5/1/10×, Neigen ändert Orientierung, Grenzen, Scale-Clamp 10).
- Kein Anfassen von `Assets/Tilt Five/`, `Assets/Plugins/FMOD/`, `Assets/UniGLTF/`, `Assets/VRMShaders/`.
- Compile-Check offline wie in früheren Prompts (Roslyn aus dem Unity-Install), Tests wo möglich unter Unity-Mono.
- Danach `CLAUDE.md` aktualisieren (PC-Eingabe-Tabelle, Deko-Abschnitt, neue Klassen) und Memory-Dateien
  (`architecture_refactor_state.md`, ggf. `vcontainer_bindings.md`). Nicht committen.
- Am Ende berichten: Ursache von „T tut nichts“, was geändert wurde, was nur im Editor/Play-Test prüfbar bleibt.
