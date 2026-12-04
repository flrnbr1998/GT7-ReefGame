# Prompt 02 — Korallen-Freischaltung über Story-Quests + ReefStateService

> Muss **vor** Prompt 03 laufen (03 speichert den Freischalt-Zustand, den dieser Prompt erzeugt).

## Kontext

Lies `CLAUDE.md` vollständig, besonders: „Korallen-Freischaltung“, „RPG-Gespräche mit Quest-Tieren“,
„Quest-Tiere kommen auf dich zu“, „Riff-Tauschstationen“ (Lücke: Baum- und Rote Koralle haben keinen
Freischalt-Weg) und den TODO `ReefStateService`.

Problem heute: Nur `RandomCoral` (erste Krabben-Quest) und Teile per `rewardUnlock` sind freischaltbar.
`TreeCoral` und `RedCoral` haben keinen Weg → Tauschangebote am Blauen/Roten Riff zeigen dauerhaft
„Noch nicht freigeschaltet“, und prozedurale Belohnungen enthalten diese Typen nie.

**Entscheidung des Nutzers:** Alle Korallen werden über **Story-Quests bei Tier-NPCs** freigeschaltet, nicht über
Wellness-Schwellen. Das Spiel hat kein Ende (siehe Prompt 03) — die Story-Ketten sind der rote Faden.

## Teil A — ReefStateService (Grundlage)

- `ReefState` (enum: `Degraded`, `Recovering`, `Restored`) und `AnimalType` liegen ggf. schon vor — prüfen,
  nicht duplizieren. `IReefStateService` in `Core/Interfaces/`, `ReefStateService` pure C# in `Core/Services/`:
  leitet den State über `ReefStateThresholds` (einzige Stelle der Schwellen) aus `IWellnessService.OnScoreChanged`
  ab und feuert `OnReefStateChanged(previous, current)` nur bei Wechsel. Hysterese (z. B. 0,05), damit der State
  an der Schwelle nicht flackert.
- `AnimalSpawnService` auf `IReefStateService` bzw. `ReefStateThresholds.AnimalReturn` + Events umstellen
  (TODO aus CLAUDE.md), Verhalten gleich lassen.
- Bestehende Stellen, die ReefState selbst aus Wellness rechnen (CharacterPanel, ReefStatusPanel, …), auf den
  Service umstellen, wo es ohne großen Umbau geht.
- Binding in `GameLifetimeScope`, Tests `ReefStateServiceTests` (Schwellen, Hysterese, Event nur bei Wechsel).

## Teil B — Story-Ketten, die Korallen freischalten

Neue Verteilung (Tabelle „Korallen-Freischaltung“ in CLAUDE.md ersetzen):

| Koralle | Freischaltung |
|---|---|
| BubbleCoral | Start |
| RandomCoral | Krabbe Kalle, Quest 1 (besteht) |
| TreeCoral | Schildkröte Selma, Quest 1 |
| StaghornCoral | Schildkröte Selma, Quest 3 |
| RedCoral | Mantarochen Mira, Quest 3 (Prestige) |

- Je **3 Story-Quests** für Schildkröte und Mantarochen (`QuestDefinition`, `QuestOrigin.Story`, Belohnung per
  `rewardUnlock` + passende Setzlinge über `rewardSeedlingType/Amount`, damit man die neue Koralle sofort
  pflanzen kann). Quest-Typen mischen (TrashZoneClear mit Zone, CoralPlant, TrashTypeCollect, WellnessHold),
  Ziele moderat — das Spiel soll entspannt bleiben. Zonen-IDs nicht hart erraten: entweder leer (= überall) oder
  aus dem gebackenen `ReefZoneMap.asset` lesen, falls vorhanden.
- Je ein `QuestDialog` + `DialogGraph` (Einstiege `entry_available`/`entry_active`/`entry_done`) in der Stimme
  aus `AnimalPersonalityDefaults` (Selma weise/ruhig, Mira poetisch/mystisch). Erweitere `Riff → Create Example
  Dialogs` (`Assets/Editor/DialogContentSetup.cs`) so, dass es die Assets anlegt (bestehende nie überschreiben).
- Die Tiere sind gespawnte Prefabs (`turtle Variant`, `ray Variant`) mit `AnimalQuestGiver`. Story-Geber brauchen
  `QuestNpcHandler`; nutze das bestehende Muster der Story-Krabbe (`AnimalQuestGiver` meldet sich dann nicht als
  Interactable an, `QuestNpcHandler.Interact` kombiniert Story + Angebot per `ProceduralDialogBuilder.Combine`).
  Prüfe, ob `QuestNpcHandler` auf einem gespawnten/despawnenden Prefab sauber funktioniert (Registry
  `Active`, Kettenzustand kommt aus dem Quest-Log → überlebt Despawn). Setup über `Riff → Setup Animal Quest
  Givers` erweitern.
- Mantarochen kommt erst bei `Restored` — seine Kette ist damit automatisch das Endziel. Optional: Mira gibt die
  dritte Quest erst, wenn Selmas Kette fertig ist (`DialogCondition.QuestCompleted` mit questId).
- Notification beim Freischalten: „Neue Koralle freigeschaltet: Baumkoralle“ (über `IHUDService`), falls nicht
  schon vorhanden.
- Die Tauschangebote (`ReefTrade_*`) behalten `CoralUnlocked`-Bedingungen — sie werden jetzt erreichbar.
  `RedCoral` in `ProceduralQuestConfig.rewardCoralTypes` greift automatisch, sobald freigeschaltet.

## Vorbereitung für Prompt 03 (Spielstände)

`ICoralUnlockService` bekommt eine Lese-Seite für alle freigeschalteten Typen und eine Restore-Methode (oder
nutze direkt das in Prompt 03 geplante `ISaveContributor`-Muster, falls du es schon einführen willst). Story-Quest-
Fortschritt muss aus dem Quest-Log rekonstruierbar bleiben.

## Abschluss

- Tests: `ReefStateServiceTests`, erweitert `QuestServiceTests`/`DialogServiceTests` wo nötig, ein Test, dass
  jede `CoralType` außer Bubble genau eine Freischalt-Quest hat (gegen die Content-Definition).
- `CLAUDE.md` (Freischalt-Tabelle, TODOs → DONE, neue Klassen, Editor-Reihenfolge) + Memory aktualisieren.
- Committen (`feat:`), nicht pushen. Menüs, die der Nutzer im Editor ausführen muss, am Ende auflisten.
