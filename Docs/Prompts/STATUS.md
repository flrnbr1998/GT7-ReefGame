# Status der Ausbau-Prompts (automatischer Lauf vom 20.11.2026)

Alle vier Prompts sind im Code umgesetzt und einzeln committet (Branch `refactor/vcontainer-clean-arch`, **nicht gepusht**).

| # | Prompt | Status | Commit |
|---|---|---|---|
| 0 | Vorbereitung: offene Änderungen (Icon-Framing-Fix, Prefab-Updates, Prompt-Dateien) | committet | `c795176` chore: pending icon framing fix and prefab updates |
| 01 | Schwebeteilchen + God Rays | fertig (Code) | `3e26694` feat: marine snow particles and god rays for the underwater look |
| 02 | Korallen-Freischaltung über Story-Quests + ReefStateService | fertig (Code) | `49e2e7e` feat: coral unlocks through story quests of crab, turtle and manta ray |
| 03 | Endlosspiel + Spielstände | fertig (Code) | `195bbed` feat: endless game with save slots, pause menu and player animal |
| 04 | Hauptmenü + Charaktererstellung | fertig (Code) | `dbd4fa3` feat: main menu with save slot list, settings and character creation |

Details zu jedem Feature stehen in `CLAUDE.md` (Abschnitte „Unterwasser-Look“, „Korallen-Freischaltung“, „Endlosspiel + Spielstände“, „Hauptmenü + Spielstand-Auswahl + Charaktererstellung“).

## Wie geprüft wurde – und was nicht

- Unity hatte das Projekt während des Laufs geöffnet, ein Batch-Mode-Lauf (Tests im Unity-Test-Runner) war deshalb nicht möglich.
- **Kompiliert:** alle Projekt-Assemblies (Core, Audio, Input, Gameplay, Tests, Assembly-CSharp, Assembly-CSharp-Editor) mit Roslyn `csc` gegen die Unity-2021.3-DLLs — fehlerfrei, keine neuen Warnungen.
- **Tests:** EditMode-Tests per Reflection-Runner unter Unitys Mono (Kopie der Tests mit `ScriptableObject.CreateInstance` → uninitialisiertes Objekt): **394 grün, 20 rot – alle 20 nur wegen des Runners**, nicht wegen des Codes:
  13 × `DialogShotMathTests` (`Quaternion.LookRotation` ist nativ), 5 × `TrashSpawnConfigTests` (brauchen GameObjects), 1 × `DialogServiceTests.StartDialog_UnknownEntry_Fails` (LogAssert), 1 × `JsonSaveSerializerTests.RoundTripsEverySection` (`JsonUtility` ist nativ). Diese liefen schon vor dem Lauf so bzw. laufen im Unity-Test-Runner normal.
- **Nicht geprüft:** Shader (`Underwater.shader` Pass 3, `MarineSnow.shader`) sind nicht kompiliert, kein Play-Test, keine Editor-Menüs ausgeführt, keine Performance-Messung (Ziel < 0,5 ms GPU für die Partikel ist ungemessen).
- **Meta-Dateien:** Für neue Skripte/Ordner (`Assets/Scripts/Core/Save/`, neue `.cs`, `.shader`) erzeugt Unity die `.meta`-Dateien beim nächsten Öffnen — danach bitte mit committen (wie schon bei früheren Features).

## Editor-Menüs in dieser Reihenfolge ausführen

Mit geöffneter `Assets/Scenes/Riff.unity`:

1. **Riff → Setup Underwater** — legt `MarineSnow.mat` an, hängt `MarineSnowRenderer` an die MainCamera. Achtung: `UnderwaterConfig.asset` steht noch auf `lookRevision 0`, das Menü setzt deshalb **beide Wasser-Presets auf die aktuellen Defaults zurück** (so war es schon vor diesem Lauf vorgesehen). Wer die Presets von Hand getunt hat, vorher sichern.
2. **Riff → Create Example Dialogs** — die Frage, ob der Krabben-Graph überschrieben werden soll, mit „Keep“ beantworten ist ok. Legt Selmas und Miras Quests, Dialog-Graphen und `TurtleDialog`/`MantaDialog` an (bestehende Assets werden nie überschrieben; Abweichungen werden in der Konsole gemeldet).
3. **Riff → Setup Animal Quest Givers** — gibt `turtle Variant` und `ray Variant` einen `QuestNpcHandler` mit ihrer Kette und entfernt den alten Szenen-Override an der Test-Schildkröte.
4. **Riff → Setup Save System** — `Assets/Resources/SaveGameConfig.asset`, `QuestCatalog` (+ Zuweisung), `Assets/Resources/PlayerAnimalCatalog.asset` + Portraits, `MainMenu.unity` (falls fehlend), Build Settings (MainMenu 0, Riff 1), entfernt das Missing-Script des gelöschten `GameSessionController`.
5. **Riff.unity speichern** (Strg+S).
6. **Riff → Setup Main Menu** — baut `MainMenu.unity` (öffnet sie, speichert, öffnet Riff wieder). Riff.unity sollte dabei offen sein, damit der Fischschwarm kopiert werden kann.
7. Play-Test aus `MainMenu.unity`. Riff.unity direkt starten geht weiterhin (nutzt den Dev-Spielstand); **Riff → Delete Dev Save** setzt ihn zurück.

## Getroffene Annahmen / Entscheidungen

**Prompt 01**
- Schwebeteilchen als GPU-Wrap-around (ein statisches Quad-Mesh, Animation + Umklappen im Vertex-Shader) statt `ParticleSystem`: keine CPU-Last, kein Respawn-Ploppen, Dichte stufenlos per Rang-Schnitt.
- God Rays ohne Verschattung durch Geometrie (Strahlen auch unter Überhängen) — für 8–16 Schritte ohne Shadow-Map nicht sinnvoll machbar.
- `lookRevision` 3; Assets mit Revision 2 bekommen nur die neuen Felder, ältere werden wie bisher ganz zurückgesetzt.

**Prompt 02**
- `ReefStateService` existierte schon; erweitert um Hysterese (0,05), Startzustand aus dem aktuellen Score, Event `(previous, current)` und Tier-Rückkehr (`IsAnimalReturned`/`OnAnimalReturnChanged`). `AnimalSpawnService` hängt jetzt daran.
- Krabben-Kette umverteilt (Assets direkt editiert): `crab_01` → Wildkoralle (vorher keine), `crab_02` → nur Setzlinge (vorher Wildkoralle), `crab_03` → nur Setzlinge (vorher Baumkoralle). Das alte Test-Asset `Assets/Quests/QuestDefinition.asset` schaltete Rote Koralle frei → auf „keine“ gesetzt.
- Quests von Selma/Mira: Typ-Mix, moderate Ziele; Zonen-Quest von Selma im größten Riffsaum laut gebackenem Zonen-Asset (`fringe_c`), Mira-Quest 3 = 3 Fässer.
- Optionale Sperre „Mira-Quest 3 erst nach Selmas Kette“ **nicht** umgesetzt (bräuchte eine negierbare Dialog-Bedingung).

**Prompt 03**
- Alle Korallen werden gespeichert (nicht nur gepflanzte), weil der Wellness-Score aus der Korallenzahl berechnet wird. Beim Laden wachsen sie ohne Wartezeit neu — die Form wird neu gewürfelt.
- Prozedurale Quests (Angebote **und** angenommene) werden nicht gespeichert: sie hängen an Laufzeit-Definitionen und an Müll, der neu spawnt; es geht keine Belohnung verloren.
- Story-Quests werden über einen `QuestCatalog` sofort wiederhergestellt; ohne Katalog kommen sie zurück, sobald ihr Geber in der Szene ist.
- Root-Scope `ProjectLifetimeScope` wird bei Bedarf erzeugt (`Ensure()`), Kind-Scopes setzen `parentReference.Object` — kein VContainerSettings-Asset nötig, keine statischen Singletons.
- `GameSessionController` (Sieg/Niederlage, Endscreen) gelöscht; `endScreenPanel` bleibt nur versteckt in der Szene.
- Pause-Menü wird zur Laufzeit gebaut (kein Setup-Schritt).
- Spieler-Tier ist reine Optik; der Fisch behält sein eigenes Modell (Kaiserfisch nur für Vorschau/Portrait).

**Prompt 04**
- Menü-Hintergrund ist ein statisches Diorama, nicht Riff.unity im Hintergrund (würde alle Spiel-Services starten).
- UI komplett aus Code gebaut (passive View), Editor-Menü baut Szene/Kameras/Diorama und verdrahtet nur Referenzen.
- Größe + Farbton sind umgesetzt (günstig), Farbton überschreibt `_Color` per MaterialPropertyBlock (bei Materialien mit eigener Grundfarbe ≠ weiß ersetzt er diese).
- „Weitere Einstellungen“ ist ein Platzhalter; Einstellungen: Gesamtlautstärke, Musik (nur gespeichert), Vollbild. Maus-Empfindlichkeit gibt es im Spiel nicht (Drehen per Tastatur).

## Offene Fragen an dich

1. **Wellness-0-Reset** (`RiffGameLoop.ResetAfterDelay`: nach 60 s bei Wellness 0 wird aller Müll zerstört und der Score auf 1,0 gesetzt) passt nur halb zu „Spiel ohne Ende“. Er ist bewusst **unverändert**. Vorschlag: abmildern statt entfernen — z. B. „Die Strömung hat Müll fortgetragen“: nur ~50 % des Mülls entfernen, Score nicht hart setzen, Notification statt stillem Reset, und nur einmal pro X Minuten. Soll ich das so umsetzen?
2. **Titel** im Hauptmenü ist „RIFF“ / „Ein Riff kehrt zurück“ (im Inspector von `MainMenuUI` änderbar). Wunschtitel?
3. **Font:** Es gibt nur LiberationSans SDF. Für den Referenz-Look würde eine OFL-lizenzierte Serifenschrift viel bringen, z. B. **Cinzel** (Titel, verwitterte Antiqua-Versalien) + **Cormorant Garamond** oder **EB Garamond** (Menütext) von Google Fonts. Wenn du sie herunterlädst und in `Assets/Fonts/` legst, kann ich daraus TMP-Font-Assets erzeugen und sie im Theme hinterlegen.
4. **Zwei Selmas:** In Riff.unity steht eine Szenen-Schildkröte (Instanz von `turtle Variant`), zusätzlich spawnt ab Wellness 1,4 eine zweite. Beide bieten dieselbe Kette an (unschädlich, das Log ist geteilt). Szenen-Schildkröte löschen?
5. **Musiklautstärke** wird gespeichert, ist aber noch nicht an den FMOD-Musikbus angebunden (FMOD-Pfade sind laut Issue #3 ohnehin noch ungeprüft).
6. **Tiermodelle als Spieler/Vorschau:** Zielgrößen und Rotations-Offsets in `PlayerAnimalCatalog` sind geschätzt — besonders das Hai-glTF muss im Editor kontrolliert werden.

---

# Prompt 08 — Spieler-Kamera-Steuerung (Lauf vom 03.12.2026)

**Status:** im Code umgesetzt, **nicht committet**. Details + Entscheidungen: `CLAUDE.md` → „Spieler steckt nicht mehr im Boden + Third-Person-Kamera + Maussteuerung“.

## Geprüft
- **Kompiliert:** alle 7 Assemblies (Core, Input, Audio, Gameplay, Tests, Assembly-CSharp, Assembly-CSharp-Editor) offline mit Unitys Roslyn gegen die 2021.3-DLLs — 0 Fehler, keine neuen Warnungen.
- **Tests (Reflection-Runner unter Unitys Mono):** `PlayerMotionMathTests`, `ThirdPersonCameraMathTests`, `MouseSensitivityTests`, `MainMenuPresenterTests`, `CharacterCreationTests` — 59/59 grün. Die übrigen Suiten scheitern im Runner nur an nativen Unity-Aufrufen (`ScriptableObject.CreateInstance`, `Quaternion.LookRotation`, `JsonUtility` …), wie schon bei früheren Läufen; im Unity-Test-Runner bitte einmal komplett laufen lassen.
- **Nicht geprüft:** kein Play-Test, Editor-Menü nicht ausgeführt, keine `.meta`-Dateien für die neuen Skripte (erzeugt Unity beim Öffnen).

## Editor-Schritte
1. Riff.unity öffnen → **Riff → Setup Player Controls** → Szene speichern.
2. Play-Test aus MainMenu.unity (oder Riff.unity direkt).

## Entscheidungen
- Bodenregel aus den sichtbaren Avatar-Bounds (5×5 Proben über den Grundriss, mit Körperneigung gedreht), Avatar-Unterseite auf den Pivot ausgerichtet.
- Bewegung per SphereCast mit Gleiten statt CharacterController/Rigidbody; unsichtbare Blocker-Cubes werden (wie bei Tieren und Dialogkamera) ignoriert.
- Cursor gesperrt + Fadenkreuz; Aufheben/Pflanzen zielen durch die Bildmitte. „Rechte Maustaste = umsehen“ verworfen (Rechtsklick = Pflanzen).
- Kamera als eigener Follow-Rig an der MainCamera (nicht mehr Kind des Spielers), Dialog-Kamera übergibt per Blend an dessen Pose.
- Gefunden: Das „Fisch“-Modell unter FishPlayer ist eine ~10 m große `turtle Variant`-Instanz mit aktivem `AnimalQuestGiver` — der Spieler war selbst ein Kurier-Tier. Wird jetzt zur Laufzeit (und vom Menü als Override) entfernt.

## Offene Fragen
1. Soll der Fisch-Spieler wirklich die große Schildkröte unter FishPlayer zeigen, oder das Kaiserfisch-Modell aus dem Katalog (`replacePlayerModel` beim Fisch auf an)?
2. `swimSpeed` ist 12 m/s (alt: 19,85, war zugleich Drehtempo) — nach dem Play-Test nachjustieren.

---

# Prompt 10 — Korallen craften, Zersetzung, Deko (Lauf vom 03.12.2026)

**Status:** im Code umgesetzt und committet (`feat: crafting at the reefs, coral decomposition with seeds, decor corals`, nicht gepusht). Details + Entscheidungen: `CLAUDE.md` → „Korallen craften statt wachsen + Zersetzung + Deko-Korallen“.

## Geprüft
- **Kompiliert:** alle 7 Assemblies offline mit Unitys Roslyn gegen die 2021.3-DLLs — 0 Fehler.
- **Tests (Reflection-Runner unter Unitys Mono):** `CoralEcologyTests`, `CoralEconomyTests`, `ReefTradeServiceTests`, `CoralSeedlingServiceTests`, `TrashCollectionServiceTests`, `SaveGameServiceTests` — 67/67 grün; gesamt 293 grün, 199 scheitern **nur** an nativen Unity-Aufrufen (`MissingMethodException`: ScriptableObject, JsonUtility, GameObject, ParticleSystem), keine Assertion schlägt fehl. `ReefTradePresenterTests` und `CollectionPresenterTests` brauchen `ScriptableObject.CreateInstance` und liefen deshalb **nur im Compile-Check** — bitte im Unity-Test-Runner laufen lassen.
- **Nicht geprüft:** kein Play-Test, keine Editor-Menüs ausgeführt, keine `.meta`-Dateien für die neuen Skripte (erzeugt Unity beim Öffnen), Deko-Prefabs/Icons existieren erst nach dem Menü.

## Editor-Schritte (Riff.unity offen)
1. **Riff → Setup Coral Ecology** — `CoralEcologyConfig.asset`, entfernt die Plattenkoralle aus `TerrainSpawner.corals`.
2. **Riff → Setup Decor Corals** — kopiert 15 Modelle nach `Assets/Art/DecorCorals/`, Prefabs + Icons + `DecorCoralCatalog.asset`.
3. **Riff → Reset Reef Trade Recipes…** — bestätigen; schreibt die neuen Rezepte (Deko, Pylon/Absperrung/Stuhl/Tisch) in die vier `ReefTrade_*.asset`. Ohne diesen Schritt bleiben die alten Rezepte (Setup Reef Trade überschreibt nie, meldet nur Abweichungen).
4. **Riff → Setup Reef Trade** (Panel-Texte „Craften“), **Riff → Setup Inventory Panel** (Abschnitt „Deko-Korallen“, Kategorie „Deko“, Legende „Craft-Station“).
5. Szene speichern, `Assets/Art/DecorCorals/` + `Assets/Sprites/DecorIcons/` + Settings committen, Play-Test.

## Entscheidungen
- Klassen `ReefTrade*` behalten ihre Namen (Assets/Szenen-Referenzen), nur die UI sagt „Craften“.
- Gesperrte und Riff-Zustand-gebundene Rezepte sind versteckt („n Rezepte noch verborgen“); Korallen-Rezepte brauchen ihre Koralle immer freigeschaltet.
- Beim Laden spawnt so viel Müll, wie beim Speichern lag (max. 80); neuer Slot 25. Positionen werden nicht gespeichert.
- „Strömungsfang“: bis 35 % der Spawns landen als passende Sorte im Radius einer gewachsenen Koralle — sonst fände eine Koralle auf ~1 km² Terrain kaum Müll.
- Deko blockiert nichts (nur Trigger-Collider), zählt für nichts außer Sammlung und Bestand.

## Offene Fragen
1. Balancing (coralValue 3 / trashValue 2, Zersetzungszeiten, Rezeptpreise) nach dem Play-Test nachjustieren?
2. Deko-Auswahl: 15 Modelle; die Sketchfab-Sets `coral`, `corals`, `fungal-coral` und der Stein sind nicht dabei (mehrteilig/Fels). Weitere gewünscht?

---

# Prompt 13 — Korallen-Ernte: zersetzter Müll wird Crafting-Material (Lauf vom 03.12.2026)

**Status:** im Code umgesetzt und committet (`feat: harvest decomposed trash and seeds at the coral`, nicht gepusht). Details + Entscheidungen: `CLAUDE.md` → „Korallen-Ernte“.

## Geprüft
- **Kompiliert:** Core, Gameplay, Tests, Infrastructure (Assembly-CSharp-Teil) und Editor offline mit Unitys Roslyn — 0 Fehler.
- **Tests (Reflection-Runner unter Unitys Mono):** `CoralEcologyTests`, `CoralEconomyTests`, `TrashCollectionServiceTests` 45/45 grün; `CoralHarvestQuestTests` braucht `ScriptableObject` und lief nur im Compile-Check. Gesamt 389 grün, 0 rot, der Rest scheitert nur an nativen Unity-Aufrufen.
- **Nicht geprüft:** kein Play-Test, Menü nicht ausgeführt.

## Editor-Schritte (Riff.unity offen)
1. **Riff → Setup Coral Ecology** — ergänzt `stashCapacity` (6, Rote Koralle 4) und `harvestGlow` im vorhandenen `CoralEcologyConfig.asset`, übriges Tuning bleibt.
2. Szene/Asset speichern, Play-Test: Blasenkoralle zersetzt Strohhalme → Partikel, bei vollem Vorrat Stopp; Linksklick → „Geerntet: …“, HUD-Bestand steigt, Sammlung/Quests unverändert; Speichern/Laden mit Vorrat + Samen.

## Entscheidungen
- Ernte-Klickfläche = vorhandener Root-BoxCollider der Korallen-Prefabs (3–4 m); eine Koralle ohne Ernte blockiert keinen Müll dahinter.
- `SeedCapsule` gelöscht, Samen sind ein Zähler an der Koralle; alte Kapseln werden beim Laden (Save v2 → v3) zu Samen.
- `Harvest` nimmt die `PlantedCoral` statt einer coralId (der Service führt keine eigene Korallenliste).

## Offene Fragen
1. Partikel-Look/Größe und Kapazität 6/4 nach dem Play-Test nachjustieren?
2. Karten-Marker für erntbare Korallen (optional, nicht umgesetzt) — gewünscht?

---

# Prompt 14 — Korallen planbar: Radius sichtbar, zersetzte Müllsorte erkennbar (Lauf vom 03.12.2026)

**Status:** im Code umgesetzt und committet (`feat: planning view with coral radius rings and decompose info`, nicht gepusht). Details + Entscheidungen: `CLAUDE.md` → „Korallen planbar“.

## Geprüft
- **Kompiliert:** Core, Gameplay, Tests, Infrastructure (Assembly-CSharp-Teil) und Editor offline mit Unitys Roslyn — 0 Fehler.
- **Tests (Reflection-Runner unter Unitys Mono):** `CoralPlanningTests` 19/19 grün; gesamt 408 grün, 0 rot, 239 scheitern nur an nativen Unity-Aufrufen (darunter die 2 neuen `ReefTradePresenterTests`, die `ScriptableObject` brauchen).
- **Nicht geprüft:** kein Play-Test, Menü nicht ausgeführt.

## Editor-Schritte (Riff.unity offen)
1. **Riff → Setup Coral Ecology** — ergänzt die Planungs-Einstellungen (`planning`) im vorhandenen `CoralEcologyConfig.asset`, übriges Tuning bleibt.
2. Asset/Szene speichern, Play-Test: H → Ringe um Korallen in der Nähe (über Hügel/Senken), wachsende gestrichelt, passender Müll markiert; Korallen-Ring offen → Radius + „zersetzt: …“ am Cursor, Überlappung heller + Hinweis; Zersetzung → Partikelfaden Müll → Koralle; Craft-Menü, Korallen-Ring, Sammlung-Tooltip zeigen die Sorte.

## Entscheidungen
- H blendet bei gesperrter Bewegung (Inventar, Dialog, Craft-, Pause-Menü) nur aus; der Zustand bleibt.
- Tuning in `CoralEcologySettings.planning` statt im `InventoryTheme` (kein Theme-Feld nötig).
- Reichweiten-Regel aus `FindTarget` als `CoralDecomposition.InReach` herausgezogen; `FindCoralFor` nutzt dieselbe.

## Offene Fragen
1. Radien auf der Karte (optional) und gefüllte Innenfläche — gewünscht?
2. Ring-Breite/Alpha und Label-Größe nach dem Play-Test nachjustieren?
