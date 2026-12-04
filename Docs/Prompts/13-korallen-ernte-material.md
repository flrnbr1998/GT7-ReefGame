# Prompt 13 — Korallen-Ernte: zersetzter Müll wird Crafting-Material, Samen an der Koralle

> Läuft nach Prompt 10 (Commit `7d07abd`: Crafting, Zersetzung, Samen-Kapseln, Deko).
> Im Working Tree liegen fremde, nicht committete Änderungen (Underwater, Kompass-Leiste, Szenen …). **Nicht
> committen, nicht zurücksetzen, nicht überschreiben.** Am Ende nur die eigenen Dateien stagen (`git add <pfad>`),
> nie `git add -A`/`.`; musst du eine Datei ändern, die schon fremde Änderungen hat, nenne sie im Abschlussbericht.
> Lies zuerst `CLAUDE.md` vollständig (Architektur, Coding-Regeln, Workflow-Regeln) — alles dort gilt.

## Ziel

Bisher verschwindet Müll, den eine Koralle zersetzt, einfach (Prompt 10, Entscheidung 5). Der Nutzer will das nicht
mehr: sonst gehen auf Dauer die Crafting-Materialien aus, weil gute Korallen genau den Müll wegfressen, den man an
den Stationen braucht. Neuer Ansatz **„Ernte an der Koralle“**:

- Eine gewachsene Koralle **sammelt jedes zersetzte Teil in ihrem eigenen Vorrat** („Ernte“, je trashId).
- Die **Samen** entstehen weiter aus dem Zersetzungs-Fortschritt, bleiben aber **an der Koralle** statt als Kapsel
  daneben zu fallen.
- Der Spieler **erntet per Linksklick auf die Koralle** (derselbe Pickup-Strahl wie Müll): er bekommt den ganzen
  Vorrat als **Müll-Bestand** (Crafting-Material) plus alle Samen als Setzlinge.
- Ist der Vorrat voll, **pausiert die Zersetzung** dieser Koralle, bis geerntet wird. Damit lohnt es sich, seine
  Korallen zu pflegen, und der Kreislauf Müll → Koralle → Material → Koralle geht nie aus.
- Korallen mit Erntbarem **machen per Partikel auf sich aufmerksam**.

## Entscheidungen (nicht neu verhandeln)

1. **Geerntetes Material zählt nur als Bestand**: `ITrashCollectionService` bekommt `AddHeld(trashId, amount)`
   (feuert `OnHeldCountChanged`, nicht `OnTrashCollected`). Keine Lebenszeit-Statistik (`Counts`/`TotalCount`/
   Sammlung-Reiter bleiben „selbst eingesammelt“), **kein Quest-Fortschritt** (`TrashRemovalRules` bleibt: nur
   Einsammeln zählt für Quests/Statistik). Zersetzen senkt weiterhin sofort den Müll-Score (Wellness) und den
   Zonen-Müll.
2. **Vorrat je Koralle mit Obergrenze** `CoralEcologyEntry.stashCapacity` (Default 6, Rote Koralle 4). Voll =
   keine neue Zielsuche/Reservierung für diese Koralle; ein bereits laufendes Zersetzen darf fertig werden
   (Vorrat darf dabei nicht überlaufen — Reservierung nur, wenn noch Platz ist).
3. **Samen an der Koralle**: Fortschritt → Samen wie bisher (`piecesPerSeed`, `maxSeeds` pausiert ebenfalls).
   `SeedCapsule` als liegendes Objekt entfällt; prüfe, ob die Klasse noch gebraucht wird, sonst löschen (inkl.
   `.meta`, Editor-/Setup-Referenzen). `IPickupTarget` bleibt die gemeinsame Schnittstelle.
4. **Ernten = Linksklick auf die gewachsene Koralle** im Fadenkreuz, über `PickupInputHandler` /
   `IPickupTarget` (ein Strahl, erstes Ziel) — keine neue Taste. Nichts erntbar → nichts passiert (kein Fehlerton).
   Die Koralle braucht dafür einen Collider, den der Pickup-Strahl trifft (Trigger reicht, `QueryTriggerInteraction`
   ist schon `Collide`); er darf Pflanzen per Rechtsklick und Müll dahinter nicht unnötig blockieren — dokumentiere
   die Wahl.
5. **Feedback beim Ernten**: Notification „Geerntet: 2× Strohhalm, 1× Blasenkoralle-Setzling“ (Namen über
   `TrashCatalog` / `CoralTypeNames`), `IFeedbackService.PlayPickupFeedback` an der Koralle, Partikel hören auf.
6. **Aufmerksamkeits-Partikel** an Korallen mit Erntbarem: sanft aufsteigender Glitzer/Glow in der `seedColor` des
   Typs, deutlich anders als der türkise Müll-Locator (z. B. wärmer/pulsierend, größer bei vollem Vorrat oder
   vorhandenem Samen). Distanz-LOD + Staffelung wie beim Müll-Locator (`TrashLocatorMath`/`TickStagger`
   wiederverwenden, wo es passt — DRY). Zur Laufzeit angehängt, nicht auf Prefabs. Ohne Prefab im Code gebaut.
   Pure Regeln (Intensität aus Vorrat/Samen, LOD) in Core, getestet.
7. **Spielstand**: Vorrat je Koralle wird gespeichert (`CoralSaveData`, neue Liste `stash` je trashId + Anzahl).
   Save-Version 3, Migration in `SaveGameMigrations` (v2 → v3: alte liegende Kapseln `seeds` bleiben als Samen an
   der Koralle, Vorrat leer). Nichts darf beim Laden doppelt ausgezahlt werden.
8. Der **Müll-Spawn-Strömungsfang** (`catchSharePerCoral`, `maxCatchShare`) bleibt — er füttert die Korallen.

## Teil A — Core

- `PlantedCoral`: Vorrat (`IReadOnlyDictionary<string,int>` o. ä., Schlüssel über `TrashId` normalisiert),
  `StashCount`, `IsStashFull(capacity)`, `HasHarvest`; `ToSave`/`ApplySave` erweitern.
- `CoralEcologyService`: `CompleteDecompose` legt das Teil in den Vorrat (statt nur Fortschritt); Zielsuche
  respektiert vollen Vorrat; neue Methode `Harvest(coralId)` → Ergebnis-Value-Object (Teile je trashId, Samen,
  CoralType), bucht über `ITrashCollectionService.AddHeld` + `ICoralSeedlingService.Add`, setzt Vorrat/Samen
  zurück, Event `OnHarvested`. `CollectSeed` entfällt oder wird intern. Event bei Änderung des Erntbaren
  (`OnHarvestableChanged(coralId)`), damit Partikel/Karte nicht pollen müssen.
- `CoralEcologySettings`/`CoralEcologyEntry`: `stashCapacity`; `Setup Coral Ecology` ergänzt das Feld in bestehenden
  Assets nur, wenn es fehlt/0 ist (Tuning bleibt).
- `ITrashCollectionService.AddHeld` + Implementierung + Test-Doubles nachziehen.

## Teil B — Gameplay

- Ernte-Ziel an jeder gewachsenen Koralle (MB, implementiert `IPickupTarget`, wird beim Spawn/Laden von
  `TerrainSpawner` bzw. `CoralEcologyDirector` angehängt), ruft `ICoralEcologyService.Harvest`.
- `CoralEcologyDirector`: keine Kapseln mehr; Partikel-Komponente je Koralle an/aus über `OnHarvestableChanged`.
  Hinweis-Notification „Deine Blasenkoralle ist bereit zur Ernte“ nur gedrosselt und nur in der Nähe (≤ 25 m, wie
  bisher bei den Samen).
- Optional, wenn einfach: Karten-Marker für erntbare Korallen über die bestehende Korallen-Ebene (z. B. Glyphe
  hervorgehoben). Nicht nötig für die Abnahme.

## Tests (EditMode, pure C#)

- Zersetztes Teil landet im Vorrat der richtigen Koralle mit der richtigen trashId.
- Voller Vorrat: keine neue Reservierung, laufendes Zersetzen läuft nicht über.
- `Harvest`: Bestand steigt (`GetHeld`), Lebenszeit-`Counts` unverändert, kein Quest-Fortschritt
  (`QuestService` mit TrashTypeCollect bleibt bei 0), Setzlinge +Samen, Vorrat/Samen danach leer, leere Ernte = no-op.
- Speichern: Roundtrip Vorrat + Samen; Migration v2 → v3; keine Doppel-Auszahlung beim Laden.
- Partikel-Regel (Intensität/LOD) pure getestet.
- Bestehende Tests grün halten bzw. bewusst anpassen (`CoralEcologyTests`, `CoralEconomyTests`,
  `SaveContributorTests`, `TrashCollectionServiceTests`).
- Compile-Check ohne Editor: Roslyn aus dem Unity-Install (Core → Gameplay → Tests → Editor), wie in den
  bisherigen Prompts; pure Tests unter Unity-Mono ausführen, soweit möglich. Ehrlich berichten, was nicht lief.

## Doku (Workflow-Regel aus `CLAUDE.md`)

- `CLAUDE.md`: Projekt-Übersicht (Kreislauf), Abschnitt „Spawn-Timing“ und den Prompt-10-Eintrag (Entscheidung
  „zersetzter Müll zählt nicht“ → jetzt: Bestand über Ernte, keine Statistik/Quests), PC-Eingabe (Linksklick
  erntet Korallen), neuer Eintrag unter „Geplante Features“, neue Klassen in der Architektur-Übersicht.
- Memory: `architecture_refactor_state.md`, `vcontainer_bindings.md`.
- `Docs/Prompts/STATUS.md` ergänzen.

## Nicht-Ziele

- Keine Radius-/Planungs-Visualisierung und keine Anzeige, welche Sorte eine Koralle zersetzt — das macht
  Prompt 14 (eigener Agent danach). Lass dafür eine saubere Abfrage übrig (`CoralEcologySettings.Find(type)`
  reicht).
- Kein Object Pool, keine SDK-Ordner, keine neuen Korallentypen.

## Abnahme (Play-Test im Editor — beschreibe, was nicht geprüft werden konnte)

- Blasenkoralle zersetzt Strohhalme → Vorrat füllt sich, Partikel erscheinen, bei vollem Vorrat stoppt sie.
- Linksklick auf die Koralle → „Geerntet: …“, HUD-Bestand steigt, Sammlung-Statistik und Quests unverändert,
  Partikel aus, Zersetzung läuft weiter.
- Speichern/Laden mit gefülltem Vorrat und Samen.
- Am Ende ein Commit `feat: …` nur mit den eigenen Dateien auf dem aktuellen Branch, nicht pushen.
