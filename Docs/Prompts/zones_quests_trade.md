# Feature-Prompts: Zonen, prozedurale Quests, Riff-Tausch

Vier Prompts, die nacheinander laufen, weil jeder auf dem vorherigen aufbaut:

1. **Zonen**: Riff in geologisch benannte Zonen teilen, Namen beim Betreten einblenden, Zonen auf der Karte
2. **Riff-Tausch**: Setzlinge als Ressource, die vier Landmark-Riffe als Tauschstationen (Müll → Setzlinge)
3. **Prozedurale Quests**: Riff-Analyse, Quest-Generator, mehrere aktive Quests, Zonen-Filter, Setzling-Belohnung
4. **Quest-Tiere**: alle Tiere können Quest-Geber sein, sie schwimmen auf den Spieler zu, Dialoge werden aus Persönlichkeits-Vorlagen erzeugt

Entscheidungen des Users (20.11.2026):
- Pflanzen verbraucht Setzlinge (je CoralType), Startvorrat BubbleCoral, Riffe sind die Hauptquelle
- Bis zu 3 Quests gleichzeitig aktiv (1 Story + 2 prozedural)
- Jedes Feature wird einzeln committed

---

## Gemeinsamer Vorspann (gilt für jeden Prompt)

Du arbeitest im Unity-Projekt `C:\Users\flrnb\Uebung1\PS__TiltFive\PS__TiltFive_Riff` (Unity 2021.3.11f1, Built-in RP, VContainer, Branch `refactor/vcontainer-clean-arch`). Lies zuerst `CLAUDE.md` vollständig und halte dich an alle Regeln dort: Interfaces nur in `Core/Interfaces/`, Core referenziert Gameplay nicht, keine Editor-usings in Runtime, `_camelCase`, Kommentare nur fürs Why, Ubiquitous Language (Zone, Cleanliness, Trash, Coral, Quest, Dialog …), passive Views + pure-C#-Presenter wie bei `ReefMapPresenter`/`CollectionPresenter`, Farben/Größen aus `InventoryTheme`.

- **Nie anfassen:** `Assets/Tilt Five/`, `Assets/Plugins/FMOD/`, `Assets/UniGLTF/`, `Assets/VRMShaders/`.
- **`Riff.unity` nicht per Text editieren.** Szenen-Aufbau läuft über ein Editor-Menü unter `Riff → …` in `Assets/Editor/` (wie `DialogSceneSetup.cs`, `MapLandmarkSetup.cs`). Der User führt die Menüs selbst aus. Menüs müssen idempotent sein, also beim erneuten Ausführen ersetzen statt verdoppeln.
- Für neue `.cs`-Dateien **keine** `.meta` von Hand anlegen. Unity erzeugt sie.
- Logik, die sich ohne Szene testen lässt, kommt in pure-C#-Klassen mit EditMode-Tests in `Assets/Tests/EditMode/` (Assembly `PS_TiltFive.Tests.EditMode`; vorhandene Tests und `DialogTestDoubles.cs` als Muster).
- **Verifizieren:** Versuche die EditMode-Tests per Batchmode:
  `"C:\Program Files\Unity\Hub\Editor\2021.3.11f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\flrnb\Uebung1\PS__TiltFive\PS__TiltFive_Riff" -runTests -testPlatform EditMode -testResults <scratch>\results.xml -logFile <scratch>\unity.log`
  (im Hintergrund starten, kann mehrere Minuten dauern). Wenn das scheitert, weil das Projekt im Editor offen ist, wiederhole es nicht. Sag im Bericht klar, dass Kompilieren und Tests nicht geprüft wurden, und lies deinen Code dann besonders sorgfältig auf Compile-Fehler gegen die tatsächlichen Signaturen.
- **Am Ende:** `CLAUDE.md` aktualisieren (Feature-Eintrag mit `[DONE, Code]` oder `[DONE]`, neue Klassen in der Architektur-Übersicht, neue Tasten in der PC-Eingabe-Tabelle, offene Editor-Schritte). Außerdem die Memory-Dateien `C:\Users\flrnb\.claude\projects\C--Users-flrnb-Uebung1-PS--TiltFive-PS--TiltFive-Riff\memory\architecture_refactor_state.md` (neue Klassen) und `...\memory\vcontainer_bindings.md` (neue Bindings). Danach **ein** Commit nur mit deinen Änderungen, Message auf Englisch im Stil `feat: …`, endend mit der Zeile `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Nicht pushen.
- **Bericht (kurz):** neue/geänderte Dateien, Editor-Menüs in Ausführungsreihenfolge, was getestet wurde und was nicht, bewusste Abweichungen vom Prompt mit Grund.

---

## Prompt 1: Riff-Zonen

**Ziel:** Das Riff ist in 6–10 räumliche Zonen geteilt. Jede hat einen klaren deutschen Namen, der sich aus ihrer physischen Geologie ergibt. Beim Betreten einer Zone wird der Name kurz eingeblendet. Jede Zone kennt ihre Cleanliness (Müll in der Zone). Spätere Prompts nutzen das für zonenbezogene Quests.

**Zonen ableiten (Editor-Bake, nicht zur Laufzeit):**
- Neues Menü `Riff → Bake Reef Zones` (`Assets/Editor/ReefZoneBaker.cs`), Tuning in einem Settings-Asset wie `ReefMapBakeSettings`.
- Merkmale je Terrain-Rasterzelle aus `TerrainData`: Höhe/Tiefe (relativ zum Höhenbereich), Hangneigung (`GetSteepness`), dominanter Terrain-Layer (Sand vs. Fels über die Alphamaps, siehe `TerrainTextureQuery`), optional Nähe zu einem `MapLandmark`-Riff.
- Daraus geologische Klassen (Vorschlag, anpassbar): Sandebene, Sandbank/Untiefe, Felsplateau, Steilhang/Abbruchkante, Tiefe Rinne/Senke, Geröllfeld (Fels + mittlere Neigung), Riffsaum (Ring um ein Landmark-Riff).
- Zellen gleicher Klasse zu zusammenhängenden Regionen verbinden. Kleine Regionen unter einer Mindestfläche gehen in den größten Nachbarn auf. Ränder glätten (Majority-Filter), damit es keine Fransen gibt.
- Namen automatisch erzeugen: Klasse + Himmelsrichtung relativ zur Terrain-Mitte, wenn eine Klasse mehrfach vorkommt („Nördliche Abbruchkante“, „Westliche Sandebene“, „Tiefe Rinne“). Die Namen müssen im Settings/Zone-Asset überschreibbar sein und dürfen beim erneuten Bake nicht verloren gehen (Zuordnung über stabile `zoneId`, z. B. Klasse + Schwerpunkt-Richtung).
- Ergebnis als ScriptableObject in Core/Config, z. B. `ReefZoneMap`: Raster der Zonen-Indizes (grob, z. B. 2–4 m pro Zelle) + Liste `ReefZoneDefinition` (`zoneId`, `displayName`, `geology`-Enum, Schwerpunkt, Fläche, Kartenfarbe). Lookup Weltposition → Zone in O(1).

**Laufzeit (Core + Gameplay):**
- `IReefZone` / `IReefZoneService` (in CLAUDE.md als geplant eingetragen; Schnitt bei Bedarf anpassen): `Zones`, `TryGetZoneAt(Vector3, out IReefZone)`, `GetZone(zoneId)`, `PlayerZone`, `event OnPlayerZoneChanged(IReefZone previous, IReefZone current)`, je Zone `TrashCount` und `Cleanliness` (0..1, normiert über die Fläche, Formel als Konstante an einer Stelle) + `event OnZoneCleanlinessChanged`.
- `ReefZoneService` als pure-C#-Kern (Lookup, Hysterese beim Zonenwechsel: erst nach ~1,5 s bzw. einigen Metern in der neuen Zone wechseln, damit es an Grenzen nicht flackert). Ein dünnes `ReefZoneManager`-MonoBehaviour (Repository-Rolle laut CLAUDE.md) liefert Spielerposition und Müll (`TrashPickupHandler.Active`) und tickt den Service. Müll pro Zone neu zählen, wenn sich Müll ändert (Spawn/Einsammeln), nicht in jedem Frame.
- Binding in `GameLifetimeScope`. Fehlt das Zonen-Asset, läuft das Spiel ohne Zonen weiter (Warnung statt Exception, wie bei `_trashCatalog`).

**Einblendung beim Betreten:**
- `ZoneEntryBanner` (passive View, uGUI am HUD-Canvas) + kleiner Presenter: oben mittig der Zonen-Name groß, darunter die Geologie-Klasse klein (z. B. „Felsplateau · 12 m Tiefe“), Fade in → ~2,5 s halten → Fade out, unscaled time, Stil aus `InventoryTheme` (Großbuchstaben + Rauten-Ornament wie im Sammlung-Reiter).
- Nicht anzeigen während Dialog oder offenem Inventar. Wird dabei eine Zone betreten, nach dem Schließen nachholen, aber nur die aktuelle Zone. Gleiche Zone nicht innerhalb von ~20 s erneut zeigen. Beim Spielstart die Startzone einmal zeigen.
- Setup über `Riff → Setup Zone UI` oder als Teil eines vorhandenen Setup-Menüs, je nachdem, was sauberer ist.

**Karte:**
- Zonen-Grenzen im `ReefMapBaker` als gestrichelte Tintenlinien mitbacken (nur wenn ein Zonen-Asset existiert). Zonen-Namen zur Laufzeit als TMP-Labels wie bei `MapLandmark` (kursiv, kleiner als Riff-Namen). Neue Kartenebene „Zonen“ in `ReefMapLegend` ein/aus. Die aktuelle Spielerzone erscheint in den Notizen oben links.
- Optional: Cleanliness je Zone als Wort in der Notiz („Nördliche Abbruchkante: stark vermüllt“). Schwellen an einer Stelle definieren (wie `ReefStateThresholds`).

**Tests:** Zonen-Lookup und Rand/außerhalb, Hysterese beim Zonenwechsel, Cleanliness-Berechnung, Namensvergabe mit Richtungen (die Bake-Logik als pure Funktion über ein Höhen-/Neigungs-/Layer-Raster, damit sie ohne Terrain testbar ist).

**Editor-Reihenfolge, die du dokumentieren sollst:** Bake Reef Zones → Bake Reef Map → Setup Zone UI (bzw. Inventory Panel).

---

## Prompt 2: Riff-Tauschstationen + Setzlinge

**Ziel:** Gesammelter Müll wird zur Währung. Die vier Landmark-Riffe in der Szene (`Riff_gelb` „Gelbes Riff“, `Riff_blau` „Blaues Riff“, `Riff_rosa` „Rotes Riff“, `Riff_lila` „Violettes Riff“, alle mit `MapLandmark`) sind Orte, an denen man Müll gegen Korallen-Setzlinge tauscht. Jedes Riff hat eigene Tauschbedingungen. Pflanzen verbraucht Setzlinge.

**Setzlinge (Core):**
- `ICoralSeedlingService` + `CoralSeedlingService` (pure C#): Bestand je `CoralType`, `GetCount`, `Add(type, n)`, `TrySpend(type)`, `event OnSeedlingsChanged`. Startvorrat aus Config (Vorschlag: 5× BubbleCoral, sonst 0).
- `CoralPlantHandler`: Pflanzen nur mit Setzling des gewählten Typs, sonst ungültiger Cursor + kurzer Hinweis (`IHUDService.ShowNotification`). Gesperrte Typen (`ICoralUnlockService`) bleiben gesperrt. Setzlinge sind zusätzliche Bedingung, Freischaltung bleibt der Story-Gate. Pflanzt `TerrainSpawner` automatisch Korallen, kostet das keine Setzlinge.
- `CoralRingInventory`: Anzahl je Slot sichtbar, Slots mit 0 abgedunkelt (anders als gesperrt). Übersicht/Sammlung im Inventar: Setzling-Bestand anzeigen (eigener Abschnitt in `PlayerStatsPanel` reicht).

**Müll ausgeben:**
- `ITrashCollectionService` trennt Statistik und Bestand. `Counts`/`TotalCount` bleiben die Lebenszeit-Zählung (Sammlung-Reiter „n× gesammelt“ darf sich nicht ändern). Neu sind `HeldCounts`/`GetHeld(trashId)`, `TrySpend(IReadOnlyList<(trashId, amount)>)` (atomar: alles oder nichts) und ein Event für Bestandsänderungen. Vergleiche nur über `TrashId.Matches`.
- `TrashCollectionPanel` im HUD zeigt den **Bestand**, nicht die Lebenszeit-Zahl. Prüfe, wo `Counts` sonst noch benutzt wird, und entscheide je Stelle bewusst.

**Tauschangebote (Config):**
- ScriptableObject `ReefTradeCatalog` oder je Riff `ReefTradeOffers`: Liste `TradeOffer` = Eingaben (trashId + Menge, 1–3 Posten) → Ausgabe (`CoralType` + Anzahl Setzlinge), optionale Bedingung (CoralType freigeschaltet / Wellness ≥ x), optional `stock` pro Sitzung (Default unbegrenzt).
- Jedes Riff hat einen erkennbaren Charakter, und die Angebote passen zu seiner Farbe und den vorhandenen Müllsorten (`becher`, `strohhalm`, `fass`, `absperrung`, `pylon`, `stuhl`, `tisch`, `random`; tatsächlich in `TrashCatalog.asset` nachsehen). Vorschlag: Gelbes Riff = günstiger Einstieg (Plastik → BubbleCoral/RandomCoral), Blaues Riff = Metall/Fässer → TreeCoral, Violettes Riff = gemischte Bündel → StaghornCoral, Rotes Riff = Prestige, teuer, RedCoral, erst ab Wellness ≥ 1,6. Balance-Werte als Assets, nicht im Code.
- Editor-Menü `Riff → Setup Reef Trade` legt die Angebots-Assets mit diesen Defaults an (bestehende nicht überschreiben) und hängt die Station-Komponente an die vier `MapLandmark`-Gruppen.

**Station (Gameplay):**
- `ReefTradeStation` (MB auf der Riff-Gruppe, statische Registry `Active` wie `QuestNpcHandler`): Interaktionsradius um die Bounds der Gruppe (`MapLandmark.CalculateBounds`; Vorsicht, die Gruppen enthalten bis 80 m große Blocker-Cubes, `IsPartOfSilhouette` filtert sie). Im Radius schwebt ein World-Space-Hinweis „E – Tauschen“. E öffnet das Tauschmenü, außer ein Quest-Tier ist näher (Interaktions-Priorität sauber an **einer** Stelle lösen, nicht zwei Handler auf E feuern lassen).
- Tauschmenü: `ReefTradePanel` (passive View, Stil Inventar/Messing aus `InventoryTheme`) + `ReefTradePresenter` (pure C#). Titel = Riff-Name. Je Angebot eine Zeile: Eingabe-Icons mit „Bestand/benötigt“ (rot, wenn zu wenig), Pfeil, Ausgabe-Icon + Anzahl, Button „Tauschen“ (deaktiviert mit Grund: „Zu wenig Becher“, „Ab Wellness 1,6“, „Noch nicht freigeschaltet“). Tastatur: W/S wählen, Leertaste/Enter tauschen, Escape/Tab schließen. Während offen: Bewegung gesperrt wie beim Inventar (`SetMovementEnabled`), Inventar-Toggle und Dialog gesperrt. Neue Eingaben über `IInputService`, nicht direkt `Input.*` im Panel.
- Erfolgreicher Tausch: Müll abbuchen, Setzlinge gutschreiben, Feedback über `IFeedbackService`/`IAudioService`, falls passend, Notification.
- Karte: Tausch-Symbol (gebackene Glyphe wie `ReefMap_Coral.png`) an jedem Riff-Label, in der Legende erklärt.

**Tests:** `TrySpend` atomar inkl. Groß-/Kleinschreibung der trashIds, Setzling-Verbrauch, Presenter-Logik (Zustand „leistbar/Grund“ je Angebot), Bedingungsprüfung.

---

## Prompt 3: Prozedurale Quests aus dem Riff-Zustand

**Voraussetzung:** Prompt 1 (Zonen) und 2 (Setzlinge) sind umgesetzt. Lies deren Einträge in `CLAUDE.md`.

**Ziel:** Das Spiel erzeugt zur Laufzeit Quests aus dem aktuellen Zustand des Riffs. Zwei Arten:
- **Zonen-Säuberung** (`TrashZoneClear`): Wenn in einer Zone besonders viel Müll liegt (niedrige Cleanliness aus `IReefZoneService`), entsteht eine Quest „Räume die Nördliche Abbruchkante auf: sammle 6 Müllteile dort“.
- **Müll-Schwemme** (`TrashTypeCollect`): Wenn von einer Müllsorte gerade besonders viel herumliegt (Anteil an `TrashPickupHandler.Active` deutlich über dem Durchschnitt bzw. über einer absoluten Schwelle), entsteht „Sammle 5 Strohhalme, die Strömung hat viele angespült“.

Belohnung ist Setzlinge (`ICoralSeedlingService`), die Menge skaliert mit der Schwierigkeit. Die Präsentation (welches Tier fragt, Dialog) macht Prompt 4. Dieser Prompt liefert Logik und Schnittstellen.

**Mehrere aktive Quests:**
- `IQuestService` auf **bis zu 3 aktive Quests** umbauen: 1 Story-Quest (bestehende `QuestDialog`-Ketten) + bis zu 2 prozedurale. `ActiveQuest` wird zu `ActiveQuests` (oder bleibt als „Story-Quest“ erhalten, wenn das weniger bricht; die Entscheidung im Bericht begründen). `GetProgress()` wird `GetProgress(QuestDefinition)`. Fortschritt zählt für alle aktiven Quests, für die das Ereignis passt.
- Alle Aufrufer anpassen: `QuestNpcHandler`, `HUDController`, `PlayerStatsPanel`, `QuestLogPanel`, `ReefMapPresenter`, `QuestObjectiveFormatter`, `DialogConditionEvaluator` (`NoActiveQuest` / `QuestAvailable` bedeuten jetzt: „Story-Slot frei“ bzw. „diese Quest ist startbar“), `QuestEventRelay`, bestehende Tests. Die Story-Kette der Krabbe muss sich unverändert verhalten.
- Zonen-Filter: `QuestService.NotifyTrashCollected` bekommt die `zoneId` des eingesammelten Mülls (bzw. die Position, die `QuestEventRelay` über `IReefZoneService` auflöst). `TrashPickupHandler.OnTrashCollected` muss dafür die Position mitgeben. `QuestDefinition.zoneId` wird endlich ausgewertet, und leer heißt überall.
- Belohnung: `QuestDefinition` bekommt Setzling-Belohnung (`rewardSeedlingType`, `rewardSeedlingAmount`), zusätzlich zur bestehenden `rewardUnlock`. Die Auszahlung passiert an einer Stelle beim Abschluss.

**Generator (Core, pure C#):**
- `ReefConditionSnapshot` (Value Object): Müll je Zone, Müll je trashId, Cleanliness je Zone, Wellness. Erstellt von einem Gameplay-Adapter aus `IReefZoneService` + `TrashPickupHandler.Active`.
- `ProceduralQuestGenerator`: aus Snapshot + Regeln eine Kandidatenliste mit Dringlichkeit. Regeln/Schwellen/Belohnungstabellen in einem `ProceduralQuestConfig`-SO (Zielmengen nie größer als der tatsächlich vorhandene Müll in der Zone/Sorte, Mindest- und Höchstmengen, Belohnung je Schwierigkeit, welcher CoralType als Belohnung infrage kommt, nur freigeschaltete). Erzeugt `QuestDefinition` per `ScriptableObject.CreateInstance` mit eindeutiger `questId` (`proc_zone_<zoneId>_<n>`), Anzeigetext über `QuestObjectiveFormatter`.
- `ProceduralQuestDirector` (pure C#, getickt von einem Gameplay-MB oder `QuestEventRelay`): prüft alle ~10 s, hält Cooldowns (nicht dieselbe Zone/Sorte direkt nochmal, globaler Mindestabstand zwischen Angeboten), keine Duplikate zu aktiven/angebotenen Quests, maximal 2 prozedurale gleichzeitig (aktiv + angeboten zusammen gedeckelt). Angebote verfallen, wenn sie zu lange nicht angenommen werden oder die Ursache weg ist (Zone schon sauber). Eine angenommene Zonen-Quest, deren Zone vorher sauber wird, wird abgeschlossen statt hängenzubleiben. Die Regel als Konstante an einer Stelle festhalten.
- Schnittstelle für Prompt 4: `IProceduralQuestService` in Core/Interfaces mit `event OnQuestOffered(QuestOffer)`, `event OnOfferWithdrawn(QuestOffer)`, `Accept(QuestOffer)`, `Decline(QuestOffer)` (Cooldown), `PendingOffers`. `QuestOffer` = Quest + Anlass (Zone/Sorte) + bevorzugter Geber-Typ (`AnimalType`, z. B. Krabbe für flache Sandzonen, Schildkröte für Riffsaum, Mantarochen für offene Ebenen; Mapping im Config-Asset) + ein paar Fakten für den Dialog-Text (Zonen-Name, Müll-Anzeigename, Menge, Belohnung).
- Questlog zeigt prozedurale Quests mit Zonen-Namen und eigener Markierung (z. B. Kompass-Symbol). Auf der Karte wird die Ziel-Zone der aktiven Zonen-Quests hervorgehoben (Rahmen/Label in Akzentfarbe).
- Bis Prompt 4 fertig ist, braucht es einen Fallback, damit es testbar ist: Ohne Tier-Präsentation werden Angebote per Notification + Taste angenommen, oder nur geloggt. Das Einfachste wählen und dokumentieren.

**Tests:** Generator (Schwellen, Mengen-Deckel, nur freigeschaltete Belohnungen), Director (Cooldowns, Deckel 2, Verfall, Auto-Abschluss bei sauberer Zone), QuestService mit mehreren aktiven Quests und Zonen-Filter, bestehende `QuestServiceTests`/`DialogConditionEvaluatorTests` weiterhin grün.

---

## Prompt 4: Quest-Tiere kommen auf dich zu + Dialoge über alle Tiere

**Voraussetzung:** Prompts 1–3 sind umgesetzt. Lies deren Einträge in `CLAUDE.md`, besonders `IProceduralQuestService`/`QuestOffer`.

**Ziel:** Alle Tiere im Riff (Krabbe, Schildkröte, Mantarochen, Hai; `AnimalType`) können prozedurale Quests überbringen. Bei einem neuen Angebot schwimmt ein passendes Tier aktiv zum Spieler, spricht ihn an und bietet die Quest in einem Dialog an, der zur Persönlichkeit des Tiers passt. Die bestehende Story-Kette der Krabbe bleibt erhalten.

**Wer überbringt:**
- `QuestCourierDispatcher` (Gameplay): hört auf `OnQuestOffered`, wählt das Tier: bevorzugter `AnimalType` aus dem Angebot, falls gespawnt (`IAnimalSpawnService`), sonst das nächste gespawnte Tier mit freier Kapazität. Ein Tier überbringt immer nur ein Angebot gleichzeitig. Ist kein Tier da, wartet das Angebot. Verteilung fair halten: dasselbe Tier nicht dreimal hintereinander, wenn andere da sind.
- Jedes Tier-Prefab bekommt eine Komponente `AnimalQuestGiver` (implementiert `IDialogParticipant` + `IQuestGiver`, nutzt dieselbe Dialog-Infrastruktur wie `QuestNpcHandler`). Gemeinsames lieber in eine Basisklasse oder einen Helfer ziehen, statt zu duplizieren. Hinzufügen über ein Editor-Menü (`Riff → Setup Animal Quest Givers`), das die Prefabs in `Assets/Art/Animals/...` (Variants) bestückt, inkl. LookTarget und Label.

**Auf den Spieler zukommen:**
- `AnimalMovementBase`/`AnimalSteering` bekommt einen Modus „Annähern“: Ziel = Spielerposition mit Halteabstand (je Tierart, abhängig von der Größe), Ausweichen bleibt aktiv, weiches Abbremsen, am Ziel zum Spieler drehen und warten (Krabbe: bleibt am Boden und läuft seitwärts heran; Mantarochen: kreist langsam; Hai: kommt vorsichtig, bleibt auf größerem Abstand). Nicht durch Wände schummeln. Escape-Logik und Stuck-Erkennung gelten weiter.
- Ankündigung: „!“-Symbol über dem Tier (Stil wie das Quest-Geber-„!“ der Karte), auf der Karte als hervorgehobener Quest-Geber-Marker, kurze Notification „Schildkröte Selma möchte mit dir sprechen“. In Reichweite: „E – Sprechen“.
- Ignoriert der Spieler das Tier (z. B. 45 s nicht angesprochen oder weggeschwommen), gibt es auf und kehrt zum Wandern zurück. Das Angebot bleibt im Questlog als „Verfügbar“ mit Geber-Namen und kann später beim Tier angenommen werden, bis es verfällt (`OnOfferWithdrawn`). Kein Verfolgen über die ganze Karte: Reichweite und Zeitlimit im Config.
- Während Dialog/Inventar/Tauschmenü nicht annähern (warten).

**Dialoge aus Vorlagen:**
- `DialogGraph` ist statisch. Für prozedurale Angebote den Graph zur Laufzeit erzeugen (`ProceduralDialogBuilder`, pure C#, testbar): Begrüßung → Anliegen (mit Fakten aus `QuestOffer`) → Antworten „Ich kümmere mich darum“ (`StartCurrentQuest` bzw. neue Aktion `AcceptOffer`) / „Was bekomme ich dafür?“ (Belohnung, zurück) / „Wo genau?“ (Zonen-Beschreibung inkl. Geologie, optional Kamera-Shot Wide) / „Gerade nicht“ (`Decline` + Cooldown). Bei aktiver Quest: Zwischenstand-Zeile. Nach Abschluss: Dank, falls das Tier in der Nähe ist (sonst Notification).
- Neue Dialog-Aktionen über die vorhandene Aktionstabelle in `DialogService` ergänzen (Enum-Wert + ein Eintrag), keine Sonderwege.
- Persönlichkeit je Tierart als SO `AnimalPersonality` (Core/Config): Sprechername (z. B. „Krabbe Kalle“, „Schildkröte Selma“, „Mantarochen Mira“, „Hai Henrik“), Ton und pro Situation (Begrüßung, Zonen-Anliegen, Schwemme-Anliegen, Belohnung, Ablehnung akzeptiert, Zwischenstand, Dank) 3–5 Textzeilen mit Platzhaltern `{zone}`, `{geology}`, `{trash}`, `{amount}`, `{reward}`, `{name}`. Zufällig wählen, aber nicht zweimal hintereinander dieselbe Zeile. Tonalität laut CLAUDE.md: Krabbe knapp/praktisch, Schildkröte weise/ruhig, Mantarochen poetisch/mystisch, Hai grummelig, aber auf seine Art fürsorglich. Texte auf Deutsch, eigene Formulierungen. Ein Editor-Menü (`Riff → Create Animal Personalities`) legt die vier Assets mit diesen Texten an, ohne bestehende zu überschreiben.
- Die Kamera (`DialogCameraDirector`/`DialogShotMath`) muss mit größeren/schwimmenden Tieren klarkommen (Mantarochen, Hai: Bounds-Radius, Höhe über Grund). Prüfen und bei Bedarf Tests ergänzen.

**Story-Krabbe:** Die Krabbe mit `QuestNpcHandler`-Story-Kette bleibt Story-Geber. Kann sie zusätzlich ein prozedurales Angebot haben, entscheidet ein Einstiegsknoten mit zwei Optionen („Über die Aufgabe von vorhin …“ / „Du hast noch etwas anderes?“) statt zweier konkurrierender E-Handler. Die Interaktions-Priorität zwischen Story-NPC, Kurier-Tier und Tauschstation an der einen Stelle aus Prompt 2 lösen.

**Tests:** `ProceduralDialogBuilder` (Platzhalter ersetzt, alle Pfade enden, Aktionen korrekt), Kurier-Auswahl (bevorzugter Typ, Fairness, Kapazität 1), Annähern-Steering in `AnimalSteeringTests`-Stil (erreicht Halteabstand, überschießt nicht, gibt nach Zeitlimit auf).
