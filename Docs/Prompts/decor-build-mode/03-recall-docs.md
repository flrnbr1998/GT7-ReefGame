# 03 — Agent C: Bearbeiten / Zurückholen, Integration, Doku

Lies zuerst `docs/prompts/decor-build-mode/00-overview.md`, `CLAUDE.md` und die Abschlussberichte von Agent A und B (stehen unten
in diesem Auftrag, falls vorhanden). A hat Modus, Steuerung, Kamera und Presenter gebaut, B die HUD-View.

## Aufgabe
1. **Bearbeiten-Sub-Modus (G):** Strahl durch die Bildmitte der Bau-Kamera (`IInputService.GetPointerRay` bzw. was A dafür vorsieht)
   trifft platzierte Deko (`PlacedDecorView`, Trigger-Collider — Raycast mit `QueryTriggerInteraction.Collide`, nur Deko-Treffer zählen,
   Terrain davor blockt). Hervorhebung der anvisierten Deko (heller Rand/Tint per `MaterialPropertyBlock`, keine Material-Kopien),
   HUD-Titel = Name, Detail „Leertaste: verschieben · Entf: ins Lager“. W A S D bewegen im Edit-Modus den Kamera-Fokus.
   - **Aufnehmen & verschieben:** Leertaste/Linksklick → Platzierung wird zum getragenen Vorschau-Objekt (Pose + Größe übernommen, über die
     Trage-Methode von A), Sub-Modus wechselt zu Platzieren; erneutes Platzieren schreibt die Platzierung neu (`IDecorCoralService`:
     zurücknehmen + neu platzieren oder eine neue Methode `Move` — sauber, ohne Bestandsfehler, getestet); Esc bricht ab und stellt sie an
     den alten Ort zurück (auch beim Schließen des Modus und beim Speichern mitten im Tragen: Spielstand enthält sie an der alten Stelle).
   - **Ins Lager:** Entf → `TakeBack`, Notification „Weichkoralle III zurück im Lager“, Feedback.
2. **Integration:** prüfen, dass A und B zusammenpassen (Hinweise, Status, Kategorien, Fade, Fadenkreuz je Modus); Reste des alten
   Deko-Modus entfernen (F, 1–9, T, Y/Z, Welt-Label, tote Methoden, Test-Doubles); Compile-Check aller Assemblies fehlerfrei;
   Tests unter Unity-Mono, wo möglich.
3. **Tests:** Move/TakeBack-Bestand (kein Duplikat, kein Verlust, Abbrechen stellt zurück, Speichern während Tragen), Auswahl-Regel
   (nur Deko-Treffer, Terrain davor blockt — als pure Funktion über Treffer-Liste).
4. **Doku:** `CLAUDE.md` — PC-Eingabe-Tabelle (alte Deko-Zeilen ersetzen durch den Deko-Bau-Modus), Architektur-Übersicht (neue
   Klassen von A, B, C), neuer **[DONE, Code]**-Eintrag „Deko-Bau-Modus“ unter Phase 2 (Warum, Verhalten, Entscheidungen inkl.
   „Drehen um feste Achsen“, Editor-Reihenfolge, Tests, Offen/Play-Test); den Eintrag zur Deko-Platzierung kurz auf den neuen verweisen.
   Memory: `architecture_refactor_state.md`, `vcontainer_bindings.md` (falls neue Bindings).

## Abschlussbericht
Deutsch, knapp, für den Nutzer: Tastenbelegung als Tabelle, was geändert wurde (je Agent-Teil zusammengefasst), Teststand,
welche Editor-Menüs laufen müssen (z. B. Setup Decor Corals für Kategorien, ggf. Generate Inventory UI Sprites), was nur im Play-Test prüfbar ist.
