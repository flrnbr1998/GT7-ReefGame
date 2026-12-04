# Prompt 05 — Müll wird nach einer Zeit automatisch gelöscht: finden und entfernen

## Kontext

Lies `CLAUDE.md`, besonders „Wellness-Formel“ (Wellness-0-Reset), „Endlosspiel + Spielstände“ und
„Müll übers ganze Riff“.

**Beobachtung des Nutzers:** Im Riff verschwindet liegender Müll nach einer Weile von selbst, ohne dass der
Spieler ihn einsammelt. Das soll nicht mehr passieren — Müll bleibt liegen, bis der Spieler ihn aufhebt.
Das Spiel hat kein Ende (Entscheidung des Nutzers), ein „Reset“ des Riffs passt nicht mehr dazu.

## Hauptverdacht (zuerst prüfen)

`Assets/Scripts/Gameplay/RiffGameLoop.cs`: `OnScoreChanged` startet bei `score == 0f`
`StartCoroutine(ResetAfterDelay(60f))`; nach 60 s werden per `FindObjectsOfType<TrashPickupHandler>()` **alle**
Müllobjekte zerstört (vorher `IProceduralQuestService.WithdrawAll(OfferWithdrawReason.ReefReset)`).
Bei viel Müll klemmt der Wellness-Score auf 0 → genau das Symptom „nach einer Zeit ist der Müll weg“.
Zusätzlich startet jede erneute 0-Meldung eine weitere Coroutine.

## Aufgabe

1. **Ursache(n) vollständig finden**, nicht nur den Hauptverdacht abhaken. Durchsuche mindestens:
   - alle `Destroy(`/`SetActive(false)`/`FindObjectsOfType<TrashPickupHandler>` in `Assets/Scripts`
     (Gameplay, Infrastructure, Core) — u. a. `RiffGameLoop`, `TrashSpawnerScript`, `TrashPickupHandler`,
     `PickupInputHandler`, `TrashHighlightHandler`, `PickupFeedbackService`, `ReefZoneManager`, `QuestEventRelay`;
   - die Müll-Prefabs (Sorten aus `TrashCollectionSetup.TrashTypes` / `Assets/Settings/TrashSpawnConfig.asset`)
     auf Fremd-Skripte wie `TimedObjectDestructor`/`ParticleSystemDestroyer` (StandardAssets) oder
     Partikelsysteme mit `stopAction: Destroy` am Root;
   - Physik: fällt Müll durch den Terrain-Collider (Rigidbody mit Schwerkraft, Drag 0, kleiner Collider,
     `CollisionDetectionMode.Discrete`) und verschwindet so aus dem Blick? Falls ja: Collision Detection auf
     `ContinuousDynamic`/`Continuous` stellen bzw. Absicherung, die Müll unter `SampleHeight` wieder auf den
     Boden setzt (kein Zerstören!).
   Dokumentiere jede gefundene Ursache kurz im Abschlussbericht (Datei:Zeile).
2. **Wellness-0-Reset entfernen:** `ResetAfterDelay` und dessen Start in `RiffGameLoop` löschen. Der Score bleibt
   bei 0, bis der Spieler aufräumt. Prüfen, ob `IProceduralQuestService.WithdrawAll` / `OfferWithdrawReason.ReefReset`
   / `IQuestService.Abandon` danach noch einen Aufrufer haben. `WithdrawAll` + `Abandon` sind getestete, sinnvolle
   API → behalten; nur die Notification „Das Riff wurde zurückgesetzt …“ im `QuestCourierDispatcher` und
   `ReefReset` entfernen, wenn sie ohne Aufrufer tote Pfade wären (Tests entsprechend anpassen, nichts löschen,
   was andere Tests noch abdecken).
3. Keine anderen Verhaltensänderungen: Einsammeln (Flug zur Kamera, dann `Destroy`) bleibt so.
4. **Tests:** EditMode-Test, sofern sinnvoll in pure C# abbildbar; sonst begründen, warum nicht. Bestehende Tests
   (`ProceduralQuestDirectorTests.WithdrawAll_ReefReset_…` usw.) grün halten bzw. konsistent anpassen.
5. **Doku:** `CLAUDE.md` — Abschnitt „Wellness-Formel“ (`== 0`-Zeile) und die Stellen, die den Reset als
   Bugfix beschreiben, auf den neuen Stand bringen; Eintrag unter „Bekannte Probleme“ als `[FIXED]` mit Ursache.
   Memory `architecture_refactor_state.md` nur anpassen, falls sich Klassen ändern.

## Fertig, wenn

- Kein Code-Pfad mehr existiert, der liegenden Müll ohne Einsammeln zerstört oder deaktiviert.
- Projekt kompiliert (keine verwaisten Referenzen), Tests angepasst.
- Abschlussbericht nennt alle gefundenen Ursachen und was im Unity-Editor noch zu tun ist (z. B. Play-Test,
  Prefab-Änderungen speichern).
