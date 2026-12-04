# 04 — Objekt-Auswahl im Deko-Bau-Modus

Lies zuerst `docs/prompts/decor-build-mode/00-overview.md`, den CLAUDE.md-Eintrag **„Deko-Bau-Modus (B)“** und die PC-Eingabe-Tabelle.

## Warum
Play-Test: Man kann im Deko-Bau-Modus nicht erkennbar auswählen, **welches** Deko-Stück man platziert. Im Code gibt es zwar
Auswahl per ←/→ (Stück) und ↑/↓ (Kategorie) (`PCInputService.GetDecorBuildInput` → `DecorBuildInput.itemStep`/`categoryStep`
→ `DecorBuildState.StepItem`/`StepCategory`, HUD-Leiste in `DecorBuildHudView`), aber:
- Die Tastenhinweise (`DecorBuildHudPresenter.PlaceHints`) nennen die Auswahl gar nicht — niemand findet die Pfeiltasten.
- Pfeiltasten liegen weit weg von W A S D und der Maus; mit der Hand auf der Maus wählt man nichts aus.
- Man kann nicht einfach auf das gewünschte Stück zeigen und es nehmen (der Cursor ist im Modus gesperrt).

Ziel wie im Referenz-Screenshot („Place Object Mode“): Unten eine Leiste mit Kategorien und Objekten, in der man gezielt das
Objekt wählt, das man platzieren will — schnell per Taste **und** bequem per Maus.

## Schritt 0 — erst prüfen, dann bauen
Bevor du etwas Neues baust: prüfe den vorhandenen Weg Ende zu Ende und nenne im Bericht, was davon im Spiel tatsächlich nicht
geht (nicht raten — Code lesen, Reihenfolge der Aufrufe in `DecorBuildModeController.Update` / `DecorBuildState.Step`
nachvollziehen, mit EditMode-Tests absichern):
- Kommen `itemStep`/`categoryStep` im Place-Sub-Modus an, auch im Frame nach dem Öffnen (`_changedFrame`-Sperre)?
- Wird die Auswahl danach irgendwo zurückgesetzt (z. B. `SelectAvailable` beim Öffnen/Sub-Modus-Wechsel/nach dem Platzieren)
  und springt beim Wählen eines Stücks ohne Bestand sofort zurück?
- Wechselt die Vorschau wirklich auf das neue Stück (`BuildPreview` bei geändertem Eintrag), inkl. Größen-Clamp?
- Zeigt die Leiste Slots (Icons vorhanden? Kategorien leer, weil `Riff → Setup Decor Corals` nicht lief → alles „Sonstiges“?)
- Sind Kategorien mit 0 Stücken im Katalog ausgeschlossen?
Gefundene Fehler beheben, mit Regressionstest.

## Aufgabe
1. **Tastenauswahl, gut erreichbar und sichtbar**
   - Zusätzlich zu ←/→ und ↑/↓: **Mausrad mit gehaltener Shift-Taste** = vorheriges/nächstes Stück (ohne Shift bleibt das
     Mausrad Kamera-Zoom). Prüfe, dass Shift dort nicht mit „15°-Schritt“ kollidiert (Drehen nutzt Q/E/R/F/X/C, das Mausrad nicht).
   - **1–9** = direkt das n-te Stück der aktuellen Kategorie (nur im Place-Sub-Modus, nicht beim Tragen; kollidiert nicht mit dem
     Dialog, weil der Modus nur bei freier Bewegung offen ist).
   - In die Place-Hinweise aufnehmen: „‹ / ›“ bzw. Pfeil-Kappen → „Stück“, „↑ / ↓“ → „Kategorie“, „Tab“ → „Auswahl“ (siehe 2).
     Pfeil-Glyphen fehlen im Font (`FontCharset`) → Pfeile als Sprite-Kappe (`Assets/Editor/InventoryUISprites.cs`, mit Fallback
     „‹ ›“/„Pfeil hoch/runter“-Text, falls das Sprite fehlt) oder `KeyCapText` so erweitern, dass ein Hinweis mehrere Kappen mit
     Sprite zeigen kann. Die Hinweisleiste darf dafür eine Zeile/Spalte mehr bekommen; bei 16:9 nichts abschneiden.
2. **Auswahl-Leiste mit der Maus (Tab)**
   - **Tab** (im Place-Sub-Modus) schaltet den **Auswahl-Zustand** um: Cursor frei + sichtbar (über `CursorLockDirector` —
     er ist die einzige Stelle, die den Cursor setzt; neue Info über `IDecorBuildMode`, z. B. `IsPicking`), Kamera-Orbit und
     Objekt-Bewegung pausieren, die Leiste wird hervorgehoben und ist klickbar:
     - Klick auf ein Slot-Icon = dieses Stück wählen (auch ohne Bestand: grau + Status „Keine … im Lager“, wie bisher).
     - Klick auf das Kategorie-Schild bzw. dessen ↑/↓-Pfeile = Kategorie wechseln; besser noch: Kategorien als kleine Reiter
       über den Slots (Name + Anzahl verfügbarer Stücke), Klick wählt sie.
     - ‹ › am Leistenrand blättern, Mausrad über der Leiste blättert die Slots.
     - Hover zeigt Name + Bestand im Namensfeld des Balkens (ohne die Auswahl zu ändern).
     - Klick auf ein Stück, Tab, Rechtsklick oder Esc beendet den Auswahl-Zustand (Esc dort schließt **nicht** den ganzen Modus und
       öffnet kein Pause-Menü — gleiche Frame-Regel wie `HoldsEscape`). Leertaste/Linksklick in die Welt platziert **nicht**.
   - Die View bleibt passiv: sie meldet Klicks/Hover als Events (`IDecorBuildHudView` additiv erweitern: z. B.
     `OnItemClicked(int)`, `OnCategoryClicked(int)`, `OnItemHovered(int)`, `SetPicking(bool)`), der Presenter/Controller
     entscheidet. uGUI-Events wie im `ReefTradePanel`/`CollectionPanel` (Canvas braucht `GraphicRaycaster`; EventSystem ist da).
   - Regeln (wann Tab wirkt, was Esc/Klick im Auswahl-Zustand tun, Frame-Sperren) als pure Logik in `DecorBuildState`
     bzw. einer kleinen eigenen Klasse in Core, getestet.
3. **Vorschau und Rückmeldung**
   - Nach jedem Wechsel sofort die neue Vorschau am selben Punkt mit derselben Drehung; Größe auf die Grenzen des neuen Eintrags
     geklemmt; kurzer Status „Weichkoralle III gewählt“ ist nicht nötig — Name + Detail im Balken reichen, der gewählte Slot ist
     gelb umrandet und größer.
   - Beim Öffnen des Modus steht die Auswahl auf dem zuletzt gewählten Stück (nicht immer dem ersten), sofern es Bestand hat;
     sonst `SelectAvailable` wie bisher. Die letzte Auswahl muss nicht gespeichert werden (Sitzung reicht).
4. **Doku + Tests**
   - `00-overview.md` Tastentabelle und CLAUDE.md (PC-Eingabe-Tabelle, Eintrag „Deko-Bau-Modus“: Absatz „Auswahl“ + neue
     Klassen/Interface-Member) aktualisieren, Memory `architecture_refactor_state.md` (+ `vcontainer_bindings.md` nur bei neuen
     Bindings).
   - Tests: Schritt-0-Regressionen; 1–9 (außerhalb der Anzahl = nichts), Shift+Mausrad wählt, ohne Shift nicht; Tab-Zustand
     (nur Place, nicht beim Tragen, Esc beendet nur die Auswahl + hält Esc im Frame, Klick wählt + beendet, kein Platzieren im
     Auswahl-Zustand, Cursor-Regel); Presenter: Place-Hinweise enthalten Stück/Kategorie/Auswahl, Hover ändert die Auswahl nicht;
     letzte Auswahl beim Wiederöffnen.

## Regeln
- Eingabe nur über `IInputService` (Methode `GetDecorBuildInput` bzw. Struct `DecorBuildInput` erweitern, alle Test-Doubles
  nachziehen: `grep -rl "GetDecorBuildInput" Assets`). Keine neue Eingabe außerhalb des Structs.
- Clean Architecture/VContainer, pure Logik in Core mit EditMode-Tests, `_camelCase`, keine überflüssigen Kommentare, keine
  Editor-usings in Runtime. SDK-Ordner nie anfassen. Nichts committen, nichts zurücksetzen.
- Compile-Check offline mit Roslyn aus Unity 2021.3.11f1 (Vorlage:
  `C:\Users\flrnb\AppData\Local\Temp\claude\s\945747088149\scratchpad\build.sh` bzw. `buildB.sh`), Tests unter Unity-Mono wo möglich.

## Abschlussbericht
Deutsch, knapp: was in Schritt 0 tatsächlich kaputt bzw. nur unauffindbar war, neue Tasten als Tabelle, Änderungen je Datei,
Teststand, welche Editor-Menüs laufen müssen (z. B. Generate Inventory UI Sprites für Pfeil-Kappen), was nur im Play-Test prüfbar ist.
