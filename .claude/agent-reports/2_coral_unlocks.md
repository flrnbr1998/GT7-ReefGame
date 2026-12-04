# Bericht: Rote Koralle / Geweihkoralle nie freischaltbar

## Ursache
1. **Hauptursache: `Assets/Settings/QuestCatalog.asset` enthielt nur die 3 Krabben-Quests** (Zeilen 16-18). `GameLifetimeScope.cs:244` setzt ihn als Lookup; `QuestService.Restore` (QuestService.cs, `_findQuest(saved.questId)` -> null) verwirft mit Katalog jede unbekannte questId. Folge: Nach jedem Laden/Neustart war `turtle_01` (abgeschlossen) weg, Selma bot wieder `turtle_01` an, `turtle_02`/`03` wurden nie erreicht (Baum kam dank gespeichertem Unlock-Set, Rot/Geweih nie). Dasselbe galt für Mira.
2. **`turtle_03` praktisch unschaffbar:** `fringe_c` hat 34.002 m2 von 1.004.004 m2 Zonenfläche (3,4 %); 25 Startmüll -> im Schnitt < 1 Teil in der Zone, Ziel 6.
3. Kein Nachtragen von Freischaltungen alter Spielstände (Quest abgeschlossen, Unlock fehlt, z. B. `turtle_02` früher ohne RedCoral).
Geprüft ohne Fund: `QuestNpcHandler` (Kettenposition aus Quest-Log, `RegisterCurrentQuest` bei Abschluss; unabhängig vom Despawn), `TurtleDialogGraph` (generische Einträge, keine feste questId, Bedingungen `QuestAvailable` = `CanStart`), Quest-Assets (rewardUnlock 2/4/3, GUIDs in `TurtleDialog` stimmen), `CoralTypeResolver`/`NotifyCoralPlanted` (Typvergleich korrekt), `QuestEventRelay` (zoneId per `GetZoneIdAt`).

## Änderungen
- `Assets/Settings/QuestCatalog.asset`: alle 9 Story-Quests eingetragen (Hand-YAML, Menü baut ihn ohnehin identisch).
- NEU `Assets/Scripts/Core/QuestZoneFilter.cs`: einzige Zonen-Filter-Regel (leer = überall, `geologie_*` = alle Zonen der Geologie, sonst exakt; case-insensitiv), `ForGeology`, `GeologyName`.
- `QuestService.cs`: nutzt `QuestZoneFilter`; neu `ReconcileUnlocks` (nach `Restore`, bei `OnUnlocksRestored` -> reihenfolgeunabhängig, und beim lazy `RestorePending`): `rewardUnlock` aller abgeschlossenen Story-Quests wird nachgetragen, Setzlinge nie erneut; `UnlockReward` wird auch von `Complete` genutzt.
- `QuestGiverMarkerRules.cs`, `QuestObjectiveFormatter.cs` (zeigt „Riffsaum“ statt Roh-ID): Wildcard-fähig (Kompass/Karte markieren alle Riffsaum-Zonen).
- `StoryQuestContent`-Quelle: `Editor/DialogContentSetup.cs` `ZoneFor` liefert jetzt `fringe_*` statt der größten Einzelzone.
- `Assets/Quests/Turtle_03_Fringe.asset`: `zoneId: "fringe_*"` (Hand).
- Test NEU `Assets/Tests/EditMode/StoryChainFlowTests.cs`: komplette Selma-Kette (Tree -> Rot + 2 Setzlinge -> Geweih), nur Tree zählt bei turtle_02, Riffsaum-Filter, Restore mit fehlendem Unlock (beide Reihenfolgen, ohne Katalog, keine Doppel-Setzlinge), Katalog-Asset enthält alle Story-Quests, `QuestZoneFilter`.

## Compile-Check / Tests
Core komplett (+ neue Testdatei) offline mit Unity-Roslyn gegen Unity-Mono kompiliert: fehlerfrei. Hinweis: `Assets/Scripts/Core/Interfaces/IHUDService.cs` (Zeile 12) ist von einem anderen Agenten gerade kaputt editiert (Zeilenumbruch im String-Kommentar) – ich habe mit der HEAD-Version kompiliert; bitte dort prüfen. Gameplay/Editor-Änderungen (je 1-2 Zeilen) nicht separat kompiliert. Tests konnten nicht laufen (brauchen Unity-Runner wegen ScriptableObject/AssetDatabase).

## Nutzer im Editor
1. `Riff -> Create Example Dialogs` (baut QuestCatalog neu; bestehende Quest-Assets bleiben, `Turtle_03` ist schon per Hand auf `fringe_*`).
2. Szene speichern (Ctrl+S). EditMode-Tests laufen lassen (`StoryChainFlowTests`).
Bestehender Spielstand: lädt nun turtle_01 (und folgende) als abgeschlossen und trägt fehlende Unlocks nach.

## Wie freischalten (Spielanleitung)
Selma (Schildkröte, steht ständig im Riff): Quest 1 „4 Strohhalme sammeln“ -> Baumkoralle. Quest 2 „3 Baumkorallen pflanzen“ (Baum-Setzlinge kommen aus Quest 1/Craften am Blauen Riff) -> **Rote Koralle** + 2 Setzlinge. Quest 3 „6 Müllteile im Riffsaum (jede Riffsaum-Zone, auf Karte/Kompass markiert)“ -> **Geweihkoralle** + 3 Setzlinge. Je Quest vorher bei Selma mit E sprechen und „Kann ich dir helfen?“ wählen; nur eine Story-Quest gleichzeitig.

## Offen
Play-Test; Mira-Kette bleibt an Wellness >= 1,6 gebunden.
