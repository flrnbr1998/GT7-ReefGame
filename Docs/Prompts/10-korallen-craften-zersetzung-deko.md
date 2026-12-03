# Prompt 10 — Korallen craften statt wachsen lassen, Müll-Zersetzung + Samen, Deko-Korallen

> Läuft nach Prompt 08/09 (Fadenkreuz, `GetPointerRay` durch die Bildmitte, Third-Person-Kamera).
> Vorher den Working Tree committen, damit die Session sauber startet.
> Lies zuerst `CLAUDE.md` vollständig (Architektur, Coding-Regeln, Workflow-Regeln) — alles dort gilt.

## Ziel

Der Gameloop wird umgestellt: **Von Natur aus wächst keine Koralle mehr.** Der Spieler sammelt Müll, craftet
daraus an den Riff-Stationen Korallen-Setzlinge (nur freigeschaltete Rezepte) und pflanzt sie. Gepflanzte,
ausgewachsene Korallen **zersetzen in ihrem Umfeld je eine bestimmte Müllsorte** und erzeugen daraus über lange
Zeit **Samen**, die der Spieler an der Koralle einsammelt (= neue Setzlinge derselben Art). Zusätzlich gibt es
**statische Deko-Korallen** ohne Effekt, die frei platziert, gedreht und skaliert werden können.

## Entscheidungen des Nutzers (nicht neu verhandeln)

1. **Crafting nur an den Tauschstationen** (die vier `MapLandmark`-Riffe, `ReefTradeStation` / `ReefTradeService` /
   `ReefTradePanel`). Kein Crafting im Inventar. Die bestehende Tausch-Infrastruktur wird zum Crafting ausgebaut,
   nicht ersetzt.
2. **Freischaltung bleibt über Story-Quests** (Kalle/Selma/Mira, `StoryQuestContent`, `ICoralUnlockService`).
   Freigeschaltet = Rezept craftbar. Blasenkoralle ab Start freigeschaltet.
3. **Startzustand neuer Spielstand:** leeres Riff (keine Korallen), es liegt bereits etwas Startmüll,
   **0 Setzlinge** (`CoralSeedlingConfig`-Startvorrat leer). Erster Schritt: Müll sammeln → Blasenkoralle craften.
4. **Samen werden per Linksklick eingesammelt** wie Müll: eine Samen-Kapsel erscheint als eigenes Objekt neben der
   Koralle und wird über das Fadenkreuz aufgehoben.
5. **Zersetzter Müll zählt nicht für den Spieler:** er verschwindet aus der Welt (Müll-Score sinkt → Wellness steigt,
   Zonen-Müll/Cleanliness aktualisiert sich), gibt Samen-Fortschritt, aber **keinen** Müll-Bestand, keine
   Sammlungs-Statistik und **keinen** Quest-Fortschritt (auch nicht `TrashZoneClear`).
6. **Deko-Korallen sind reine Deko:** kein Wellness-Beitrag, keine Zersetzung, keine Samen. Werden gespeichert und
   können wieder aufgenommen werden (zurück in den Bestand).
7. **Deko-Verfügbarkeit nach Riff-Fortschritt:** ein paar Deko-Rezepte ab Start, weitere erscheinen an den
   Stationen ab `ReefState.Recovering` bzw. `Restored` (Belohnung fürs Aufräumen).
8. **ThirdParty-Assets kopieren:** `Assets/ThirdParty/` ist gitignored. Alles, was die Deko nutzt (Meshes,
   Materialien, Texturen), wird in einen versionierten Ordner übernommen, z. B. `Assets/Art/DecorCorals/`.

## Teil A — Kein natürliches Wachstum, neuer Start

- `RiffGameLoop`: der Korallen-Spawn-Takt (`CoralInterval`, `_corals.SpawnCoral()`) entfällt. Müll-Takt bleibt.
  Prüfe alle Aufrufer von `ICoralSpawnService.SpawnCoral()`; was nicht mehr gebraucht wird, entfernen (Interface
  schlank halten), `WellnessConfig.spawnCoralBase` als veraltet entfernen oder klar markieren.
- Prüfe `Riff.unity` auf vorplatzierte Korallen-Instanzen / Start-Spawns in `TerrainSpawner` — ein neuer Spielstand
  startet ohne Korallen. Gespeicherte Korallen alter Spielstände werden weiter geladen.
- **Startmüll:** bei frischem Slot (`SaveGameData.hasGameState == false`) und im Dev-Slot einmalig N Müllteile
  über `TrashSpawnPlacement` verteilen (Anzahl in einer Config, Vorschlag 25–40). Beim Laden eines bestehenden
  Stands nicht (Müll wird nicht gespeichert und spawnt wie bisher neu — entscheide, ob beim Laden ebenfalls ein
  Grundbestand gespawnt werden muss, damit das Riff nicht leer wirkt; begründen).
- **Balancing prüfen und dokumentieren:** `wellness = 1 + coralCount·0,01·coralValue − trash·0,01·trashValue`.
  Ohne natürliches Wachstum bräuchte Kalle (1,2) ~20, Mira (1,6) ~60 gepflanzte Korallen bei null Müll. Rechne
  durch, ob das mit Crafting-Kosten + Samen in vernünftiger Spielzeit erreichbar ist, und passe `coralValue` /
  Rezeptkosten / Samen-Takt an (Schwellen nur über `ReefStateThresholds` ändern, nicht verstreut). Story-Quest
  `manta_01` (WellnessHold ≥ 1,65) mitbedenken.

## Teil B — Crafting an den Stationen

- Die Tauschstationen werden für den Spieler zu **Werkbänken**: UI-Texte „Craften“ statt „Tauschen“
  („E – Craften“, Button „Craften“, Titel). Ob Klassen umbenannt werden (`ReefTrade*` → `ReefCraft*`), entscheidest
  du — wenn ja, GUIDs/serialisierte Referenzen erhalten (Datei + Klasse gemeinsam umbenennen, `.meta` behalten,
  `[FormerlySerializedAs]` wo Felder umbenannt werden). Ubiquitous Language ergänzen: `Craft`, `Recipe`, `Seed`,
  `Decompose`, `Decor`.
- **Rezepte:** `ReefTradeOffers`/`TradeOffer` bleiben das Datenmodell (Müll-Eingaben → Ergebnis). Ergebnis ist
  entweder ein Korallen-Setzling (`CoralType`) **oder** eine Deko-Koralle (neue Ergebnisart, siehe Teil E).
  Korallen-Rezepte erscheinen nur, wenn der Typ freigeschaltet ist (gesperrt: ausblenden oder als
  „Noch nicht freigeschaltet“ mit Hinweis auf den Quest-Geber — entscheide, was klarer ist). Neue
  `TradeCondition` `ReefStateAtLeast` für Deko-Stufen; Bewertung weiter über die feste Grund-Reihenfolge in
  `ReefTradeService.Evaluate`.
- Rezepte neu verteilen: jede Station soll einen Grund haben, sie zu besuchen (z. B. Gelb = Blasenkoralle günstig +
  Einsteiger-Deko). Neue Müllsorten (pylon, absperrung, stuhl, tisch) dürfen jetzt in Rezepten vorkommen.
  `Riff → Setup Reef Trade` überschreibt bestehende Assets bisher nie — ergänze einen expliziten Weg, die
  Default-Rezepte neu zu schreiben (eigener Menüpunkt mit Bestätigungsdialog), und melde Abweichungen.
- Story- und prozedurale Quests zahlen weiterhin Setzlinge (`rewardSeedling*`), daran nichts ändern.

## Teil C — Zersetzung durch gepflanzte Korallen

- Neue Config (ScriptableObject in `Core/Config`, z. B. `CoralEcologyConfig`): je `CoralType` die zersetzte
  `trashId`, Radius (m), Zeit pro zersetztem Teil, wie viele zersetzte Teile einen Samen ergeben, max. liegende
  Samen je Koralle. Vorschlag zum Start (prüfen, ob die Sorten in `TrashSpawnConfig` spawnen):
  Blasenkoralle → strohhalm, Wildkoralle → becher, Baumkoralle → random (Papier), Geweihkoralle → absperrung/pylon,
  Rote Koralle → fass. Ohne Asset: Defaults + Warnung (wie die anderen Configs).
- Nur **ausgewachsene** Korallen zersetzen (L-System fertig — prüfe, ob `CoralGrowthBase` das meldet, sonst ein
  `IsGrown`/Event ergänzen). Gilt auch für aus Spielständen geladene Korallen.
- Logik als **pure C#** in Core (Regeln: welches Teil im Radius, Takt, Fortschritt → Samen), getickt von einem
  Gameplay-EntryPoint; Müll-Kandidaten aus `TrashPickupHandler.Active` (nach Abstand, nur passende trashId über
  `TrashId.Matches`, nie ein Teil, das gerade aufgehoben wird, nie zwei Korallen am selben Teil). Kosten bei
  100+ Müll und 50+ Korallen im Blick behalten (gestaffelt prüfen, `TickStagger`/`SpatialHashGrid` wiederverwenden).
- Sichtbarer Ablauf: das Teil löst sich über einige Sekunden auf (schrumpfen/einsinken + dezente Partikel),
  danach zerstören über einen Weg, der `TrashPickupHandler.Active` verlässt und `OnActiveChanged` feuert, aber
  **nicht** `OnTrashCollected` (sonst zählt es für Bestand/Quests). Wellness danach neu berechnen wie beim
  Einsammeln. Der Locator-Effekt räumt sich auf wie beim Aufheben.
- Optional, falls günstig: dezenter Radius-Hinweis um die Koralle, wenn der Spieler nah ist, oder Info im Tooltip
  des Korallen-Rings („zersetzt Strohhalme“).

## Teil D — Samen

- Ist genug zersetzt, erscheint neben der Koralle (auf dem Boden, innerhalb weniger Meter) eine **Samen-Kapsel**
  (kleines leuchtendes Objekt, im Code gebaut oder per Setup-Menü erzeugtes Prefab, Farbe nach `CoralType`).
- **Linksklick** über das Fadenkreuz hebt sie auf → `ICoralSeedlingService.Add(type, 1)` + Notification/Feedback.
  Eigene Komponente (kein `TrashPickupHandler`, zählt nicht als Müll); den Pickup-Strahl teilen, statt einen
  zweiten Raycast-Pfad zu bauen (prüfe `PickupInputHandler`/`TrashPickupHandler` — eine Stelle entscheidet, was
  unter dem Fadenkreuz aufgehoben wird). Kapseln sinken nicht durch den Boden (`TrashGroundRule`-Idee).
- Höchstens `maxSeedsPerCoral` liegende Kapseln je Koralle; ist das Maximum erreicht, pausiert der Samen-Fortschritt
  (die Koralle zersetzt weiter). Optional Kartenmarker für liegende Samen.
- **Speichern:** Samen-Fortschritt und liegende Kapseln je Koralle in die Korallen-Einträge von `SaveGameData`
  (über `TerrainSpawner` als Contributor). Neue Datei-Version + Migration nur in `SaveGameMigrations`.

## Teil E — Deko-Korallen

- **Assets sichten:** `Assets/Art/CustomModels/Korallen/*` (Euphylia_small, Euphylia_tip, Long_Sponge, Pilzkoralle,
  Seefächer, Short_Sponge, Sketchfab, gehirnkoralle; `Stone` nur wenn es eine Koralle ist),
  `Assets/Art/CustomModels/Plattenkoralle`, `Assets/ThirdParty/soft-coral-set/` (`Corals.prefab` enthält mehrere
  Korallen → in Einzel-Prefabs zerlegen; dort liegen auch `textures/Coral*.prefab`),
  `Assets/ThirdParty/Müll_gehirnkoralle_Staubsauger/gehirnkoralle.unitypackage` (erst prüfen, ob die Gehirnkoralle
  schon unter `CustomModels/Korallen/gehirnkoralle` + `gehirnkoralle_texture` liegt; sonst das Paket — ein
  gzip-Tar — entpacken oder den Nutzer bitten, es im Editor zu importieren). **Nicht** verwenden:
  `Korallen_Element_*` und `RedCoral` (L-System-Bauteile).
- ThirdParty-Teile nach `Assets/Art/DecorCorals/` kopieren (versioniert), Prefabs dort anlegen: Pivot am Boden,
  normalisierte Grundgröße, Collider für Aufheben/Raycast. Prüfe gegen `CameraObstacles`, ob Deko Spieler/Kamera
  blocken soll (Vorschlag: nicht blocken, damit man sich nicht in eigener Deko verfängt) — begründen.
- `DecorCoralCatalog` (SO, `Core/Config`): id, Anzeigename, Prefab, Icon (über `EditorIconRenderer`/`IconFraming`
  wie `CoralCatalogSetup`), Größenbereich. Bestand gecrafteter Deko in einem eigenen Service (Core, pure C#,
  `ISaveContributor`).
- **Platzieren:** Deko im Korallen-Ring auswählbar (eigener Abschnitt/Seite neben den Korallen, Anzahl wie bei den
  Setzlingen) oder eigener Platzier-Modus — entscheide, was zum bestehenden Ring passt. Halbtransparente Vorschau
  am Fadenkreuz auf dem Terrain, **Rechtsklick platziert** (wie Pflanzen). Steuerung im Platzier-Modus frei für
  Größe (z. B. 0,5–2×), Drehung um die Hochachse und Neigung, Umschalter „an Bodennormale ausrichten“.
  Tastenbelegung selbst wählen, aber **ohne Konflikt** mit der Tabelle „PC-Eingabe“ in `CLAUDE.md` (Mausrad =
  Ring-Auswahl/Kamera-Zoom, E = Interagieren, Q/E im Inventar, Strg/C = runter, Leertaste = hoch); alle Eingaben
  nur über `IInputService`.
- **Aufnehmen:** platzierte Deko unter dem Fadenkreuz wieder aufnehmen (zurück in den Bestand) — eindeutig vom
  Müll-Aufheben getrennt (z. B. gehaltener Linksklick oder eigene Taste), damit man nicht aus Versehen Deko einsammelt.
- Deko zählt nicht in `ICoralRegistry`/Wellness/`ICoralCollectionService`; gespeichert werden id, Position, Rotation,
  Skalierung. Sammlung-Reiter: neue Kategorie „Deko“ (gecraftet / entdeckt), wenn mit `CollectionCategory` günstig.

## Teil F — UI, Editor, DI

- Übersicht/HUD: Setzlinge + Deko-Bestand; Notification bei neuem Samen in der Nähe optional (gedrosselt).
- Editor-Menüs idempotent (bestehende Assets nie stillschweigend überschreiben), z. B. `Riff → Setup Coral Ecology`,
  `Riff → Setup Decor Corals` (kopieren, Prefabs, Icons, Katalog), danach `Setup Reef Trade`; Reihenfolge in
  `CLAUDE.md` dokumentieren.
- Neue Configs/Services in `GameLifetimeScope` registrieren; Bindings in Memory nachtragen.
- Kein Unity-Editor in der Session: Compile-Check wie bisher per Roslyn aus dem Unity-Install
  (Core → Gameplay → Tests → Editor).

## Tests (EditMode, pure C#)

- Zersetzung: nur passende Sorte, nur im Radius, nächstes zuerst, Takt, nie dasselbe Teil doppelt, nur ausgewachsen,
  zählt nicht für Quests/Bestand.
- Samen: Fortschritt → Samen, Maximum pausiert, Aufheben gibt Setzling des richtigen Typs.
- Crafting: Korallen-Rezept nur freigeschaltet, `ReefStateAtLeast`, Deko-Ergebnis landet im Deko-Bestand, atomares
  Abbuchen bleibt.
- Speichern: Roundtrip Samen-Fortschritt + liegende Kapseln + Deko-Platzierungen + Deko-Bestand, Migration der
  alten Version, Start-Setzlinge 0.
- Bestehende Tests grün halten bzw. bewusst anpassen (`RiffGameLoop`-Abhängige, `CoralSeedlingServiceTests`,
  `ReefTradeServiceTests`, `ReefTradePresenterTests`, `SaveContributorTests`).

## Doku (Workflow-Regel aus `CLAUDE.md`)

- `CLAUDE.md`: Projekt-Übersicht (Gameloop), Abschnitte „Spawn-Timing“ und „Korallen-Freischaltung“ anpassen,
  Wellness-Balancing, PC-Eingabe (Platzier-/Aufnahme-Tasten, Samen per Linksklick), neuer Eintrag unter
  „Geplante Features“ mit Entscheidungen + Editor-Reihenfolge, neue Klassen in der Architektur-Übersicht.
- Memory: `architecture_refactor_state.md`, `vcontainer_bindings.md`.
- `Docs/Prompts/STATUS.md` ergänzen.

## Nicht-Ziele

- Kein Crafting außerhalb der Stationen, keine neuen Freischalt-Wege neben den Story-Quests.
- Keine neuen L-System-Korallentypen, kein Object Pool (#2), keine Änderung an den SDK-Ordnern.

## Abnahme (Play-Test im Editor — bitte beschreiben, was nicht geprüft werden konnte)

- Neuer Spielstand: keine Korallen, Müll liegt, 0 Setzlinge; nach einigen Minuten wächst nichts von selbst.
- Müll sammeln → an Gelb Blasenkoralle craften → pflanzen → ausgewachsen zersetzt sie Strohhalme im Radius
  (andere Sorten bleiben liegen) → Samen-Kapsel erscheint → Linksklick → +1 Setzling.
- Story-Quest schaltet Wildkoralle frei → Rezept erscheint an der Station.
- Deko craften, platzieren, drehen, skalieren, neigen, wieder aufnehmen; Wellness ändert sich dabei nicht.
- Speichern/Laden: Korallen, Samen-Fortschritt, liegende Samen, Deko an gleicher Stelle/Größe.
- Am Ende einen Commit `feat: …` auf dem aktuellen Branch, nicht pushen.
