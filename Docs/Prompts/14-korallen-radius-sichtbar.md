# Prompt 14 — Korallen planbar machen: Radius sichtbar, zersetzte Müllsorte erkennbar

> Läuft nach Prompt 13 (Korallen-Ernte: Vorrat je Koralle, Ernte per Linksklick, Ernte-Partikel).
> Im Working Tree liegen fremde, nicht committete Änderungen (Underwater, Kompass-Leiste, Szenen …). **Nicht
> committen, nicht zurücksetzen, nicht überschreiben.** Am Ende nur die eigenen Dateien stagen (`git add <pfad>`),
> nie `git add -A`/`.`; musst du eine Datei ändern, die schon fremde Änderungen hat, nenne sie im Abschlussbericht.
> Lies zuerst `CLAUDE.md` vollständig (Architektur, Coding-Regeln, Workflow-Regeln) — alles dort gilt.

## Ziel

Der Spieler soll seine Korallen **planen** können: sehen, welchen Bereich eine Koralle sauber hält (Radius aus
`CoralEcologyEntry`), und erkennen, **welche Müllsorte** eine Koralle zersetzt — sowohl bevor er sie pflanzt als auch
bei bereits gewachsenen Korallen.

## Entscheidungen (nicht neu verhandeln)

1. **Planungsansicht per Taste H** (frei; über `IInputService.IsPlanningViewToggleTriggered`, Test-Doubles in
   `TradeTestDoubles`/`MainMenuTestDoubles` u. a. nachziehen). Nur bei freier Bewegung. An/Aus bleibt bis zum
   erneuten Drücken; aus beim Öffnen von Inventar/Dialog/Craft-/Pause-Menü (oder nur ausgeblendet — dokumentieren).
2. **Radius-Ringe auf dem Boden**: für gewachsene Korallen in der Nähe (z. B. ≤ 60 m, nächste N, LOD) ein Ring in
   der `seedColor` des Typs, der der Terrain-Höhe folgt (LineRenderer mit gesampelten Punkten über `SampleHeight`,
   leicht über Grund; kein Projector-/Decal-Shader nötig). Leicht gefüllte Innenfläche optional. Noch nicht
   gewachsene Korallen gestrichelt/blasser (wirken erst, wenn gewachsen).
3. **Beim Pflanzen** (Korallen-Ring offen) zeigt der Pflanz-Cursor **immer** (auch ohne H) den Radius des gewählten
   Typs am Zielpunkt, plus ein Welt-Label mit Icon(s) + Name der zersetzten Sorte(n) („zersetzt: Strohhalm“).
   Überlappung mit gleichartigen Korallen sichtbar machen (z. B. Ring heller/Hinweis „überlappt“), damit man
   Abstände plant.
4. **Welcher Müll gehört zu welcher Koralle**: in der Planungsansicht bekommt liegender Müll, den eine gewachsene
   Koralle in Reichweite zersetzen wird, eine dezente Markierung in deren Farbe (z. B. Tönung des Müll-Locators
   oder kleiner Ring/Punkt). Während des Zersetzens (immer, auch ohne H) ein sichtbarer Strom/Faden von Partikeln
   vom Müllteil zur Koralle in der Koralle-Farbe — kurz, dezent, endet mit dem Zersetzen.
5. **UI**: Korallen-Ring-Slots und Craft-Menü-Zeilen für Korallen-Setzlinge zeigen klein „zersetzt:“ + Icon(s) der
   Sorte(n) aus `TrashCatalog` und den Radius („14 m“). Tooltip im Sammlung-Reiter für Korallen ebenso.
6. **Eine Stelle für die Regel**, welche Sorte/welcher Radius zu einem `CoralType` gehört:
   `CoralEcologySettings.Find(type)` (+ `TrashId.Matches`). Keine zweite Tabelle.
7. Optional, nur wenn einfach: auf der Karte (Korallen-Ebene) Radien als dünne Kreise bei hohem Zoom.

## Teil A — Core (pure, getestet)

- Ring-Geometrie: Punkte auf einem Kreis mit Höhen-Sampler-Delegate, Segmentanzahl aus Radius, Offset über Grund.
- Auswahl: welche Korallen bekommen einen Ring (Distanz, Max-Anzahl, Hysterese gegen Flackern).
- Zuordnung Müll → zuständige Koralle (gleiche Logik wie `CoralDecomposition.FindTarget`, nicht duplizieren —
  ggf. dort eine Abfrage herausziehen).
- Überlappungs-Erkennung für den Pflanz-Cursor.
- Text-Helfer „zersetzt: Strohhalm · 14 m“ (Namen über `TrashCatalog`, Fallback trashId).

## Teil B — Gameplay

- `PlanningViewController` o. ä. (EntryPoint oder MB per Build-Callback injiziert): liest H, baut/poolt Ringe,
  markiert Müll. Ringe/Labels auf Layer „Ignore Raycast“, ohne Collider (Pickup-/Pflanz-Strahl unberührt).
- `CoralPlantHandler`/Cursor: Radius-Ring + Label für den gewählten Typ.
- Zersetzungs-Strom in `DecomposeEffect` bzw. `CoralEcologyDirector` (kennt Koralle + Teil).
- `CoralRingInventory`, `ReefTradeOfferView`/`ReefTradePresenter`, Sammlung-Tooltip: „zersetzt“-Zeile.
- Theme-Felder für Farben/Größen nur, wo nötig (`InventoryTheme`), keine neue Revision nötig, wenn nur neue Felder.

## Tests (EditMode, pure C#)

- Ring-Punkte folgen dem Höhen-Sampler, Segmentzahl wächst mit Radius, geschlossen.
- Auswahl: Distanzgrenze, Max-Anzahl, Hysterese.
- Müll-Zuordnung: richtige Sorte, nächste Koralle, außerhalb Radius keine, nicht gewachsene keine.
- Überlappung, Text-Helfer.
- `ReefTradePresenterTests` um die „zersetzt“-Angabe erweitern.
- Compile-Check ohne Editor (Roslyn aus dem Unity-Install, Core → Gameplay → Tests → Editor), pure Tests unter
  Unity-Mono, soweit möglich. Ehrlich berichten, was nicht lief.

## Doku (Workflow-Regel aus `CLAUDE.md`)

- `CLAUDE.md`: PC-Eingabe-Zeile für H, neuer Eintrag unter „Geplante Features“, neue Klassen in der
  Architektur-Übersicht.
- Memory: `architecture_refactor_state.md`, `vcontainer_bindings.md`.
- `Docs/Prompts/STATUS.md` ergänzen.

## Nicht-Ziele

- Keine Änderung an Radius-/Zersetzungsregeln oder Ernte (Prompt 13), keine neuen Shader außer wenn unvermeidbar,
  keine SDK-Ordner.

## Abnahme (Play-Test im Editor — beschreibe, was nicht geprüft werden konnte)

- H zeigt Ringe um gewachsene Korallen, die über Hügel/Senken dem Boden folgen; passender Müll im Ring ist markiert.
- Korallen-Ring offen: Cursor zeigt Radius + „zersetzt: …“, Überlappung erkennbar.
- Zersetzung zeigt einen kurzen Partikelstrom Müll → Koralle.
- Craft-Menü und Korallen-Ring zeigen die zersetzte Sorte.
- Am Ende ein Commit `feat: …` nur mit den eigenen Dateien auf dem aktuellen Branch, nicht pushen.
