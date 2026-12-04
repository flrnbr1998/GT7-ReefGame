# 01 — Agent A: Lebensraum-Regeln, Service, Spielstand, Wellness-Bonus

Lies zuerst `Docs/Prompts/habitats/00-overview.md` (Rezepte, Regeln, Datei-Besitz) und `CLAUDE.md`. Agent B baut parallel
die Tier-Prefabs; du baust nur Logik + Bindings (keine Gameplay-Bewohner, keine UI).

## Ausgangslage
- `IDecorCoralService` (`Placements`, `OnDecorPlaced/Removed/Moved`, `OnPlacementsRestored`, `DecorPlacement` mit Handle/Id/
  Position/Rotation/Scale), `DecorCoralCatalog` (Kategorien, `DecorId.Matches/Normalize`).
- `IReefStateService` (ReefState + Hysterese), `WellnessBalance.Compute` (einzige Formelstelle), `RiffGameLoop` rechnet den
  Score bei Korallen-/Müll-Änderung neu, `WellnessConfig`.
- Spielstände: `ISaveContributor`, `SaveGameData`, `SaveGameMigrations` (aktuell Version 3), `SaveContributorTests`.
- Vorbilder für Config-Assets mit Defaults + Revision: `CoralEcologyConfig`, `TrashLocatorConfig`; für pure Regeln:
  `CoralDecomposition`, `ProceduralQuestRules`; für Director-Takt: `CoralEcologyDirector`/`QuestEventRelay`.

## Aufgabe
1. **Config (Core/Config):** `HabitatRuleConfig` (SO) mit einer `HabitatRecipe` je Art: Anker (Deko-ID **oder** Kategorie
   **oder** „beliebig“), Liste `HabitatRequirement` (Deko-IDs-Menge *oder* Kategorie *oder* beliebig, Mindestanzahl; plus
   optional „mindestens n verschiedene Sorten“, „alle Kategorien“), Radius, Mindest-ReefState, `moveInSeconds`, Bonus.
   Global: `moveOutSeconds` 15, `maxHabitatsPerSpecies` 4, `maxResidents` 80, `maxHabitatBonus` 0,15, Takt
   `evaluateInterval` (0,5 s). `HabitatRuleConfig.CreateDefaults()` = Tabelle aus 00 (einzige Quelle der Defaults); ohne
   Asset gelten die Defaults + Warnung. Editor-Menü `Riff → Setup Habitats` (`Assets/Editor/HabitatSetup.cs`): legt
   `Assets/Settings/HabitatRuleConfig.asset` an (nie überschreiben, Abweichungen von den Defaults melden), weist
   `GameLifetimeScope._habitatRuleConfig` zu. Den `_habitatSpeciesCatalog` weist Agent B's Menü zu — du legst nur das Feld an.
2. **Erkennung (Core, pure):** `HabitatRules` — aus Placements + Katalog-Kategorien + ReefState die erfüllten Kandidaten
   je Art (Anker, Zentrum = Mittelwert der beitragenden Deko, beitragende Handles), Verschmelzen gleicher Art, Kappung
   (`maxHabitatsPerSpecies`, dann `maxResidents` über `HabitatSpeciesCatalog.groupSizeMax` bzw. ohne Katalog 1 je Lebensraum,
   kleinste/billigste zuerst verwerfen? — entscheide und begründe; deterministisch). Dazu **Fortschritt** für die UI von
   Agent D: `HabitatRules.Progress(placements, …, position, hypotheticalDecorId?)` → je Art „erfüllt“ bzw. was fehlt
   (z. B. „noch 1 Schwamm“, „noch 2 Steinkorallen“, „ab Riff-Zustand Wiederhergestellt“), nach Nähe sortiert — damit
   kann das Deko-Bau-HUD beim Platzieren zeigen, was ein Stück an dieser Stelle bewirken würde.
3. **Zustand (Core, pure):** `HabitatService` (`IHabitatService` in `Core/Interfaces/`): Timer je Kandidat (Einzug) und je
   bewohntem Lebensraum (Auszug), Identität Art + Anker-Handle, Mitziehen beim `Move`, sofort bewohnt nach `Restore`/
   `OnPlacementsRestored` (ohne Events für die Einblendung — eigenes Flag oder eigenes Event, damit Agent C die Tiere
   ohne Einzugs-Animation setzt und Agent D nichts einblendet). Öffentliche API mindestens:
   `Habitats` (bewohnt; `Habitat` = Id, Species, AnchorHandle, Center, Radius, ContributingHandles), `Pending` (mit
   verbleibender Einzugszeit), `WellnessBonus`, `IsDiscovered(species)`, `TimesMovedIn(species)`,
   Events `OnHabitatInhabited(Habitat, bool restored)`, `OnHabitatVacated(Habitat)`, `OnHabitatMoved(Habitat)`,
   `OnSpeciesDiscovered(HabitatSpecies)`, `OnWellnessBonusChanged`, `Tick(float dt)`, `Progress(...)` (s. o.).
   Neu berechnen bei Deko-Events und ReefState-Wechsel, sonst nur Timer im Takt — keine Allokationen je Frame.
4. **Takt:** ein kleiner EntryPoint (Gameplay oder Infrastructure, wie `CoralEcologyDirector`/`QuestEventRelay` — keine
   Unity-Typen in Core) tickt den Service.
5. **Wellness:** `WellnessBalance.Compute(..., habitatBonus)` (Bonus nach den Korallen/Müll-Termen addiert, dann geklemmt;
   alte Überladung entfernen und alle Aufrufer anpassen), `RiffGameLoop` rechnet bei `OnWellnessBonusChanged` neu. Kommentar
   der Balancing-Rechnung in `WellnessBalance` ergänzen (Bonus max. 0,15 ≈ 5 Korallen).
6. **Spielstand:** `HabitatService` ist `ISaveContributor`: entdeckte Arten + `TimesMovedIn` (für die Sammlung). Bewohnte
   Lebensräume werden **nicht** gespeichert (aus der Deko abgeleitet). Save-Version 3 → 4, `SaveGameMigrations.MigrateFrom3`
   (leere Habitat-Daten), alte Stände laden ohne Fehler.
7. **DI:** `GameLifetimeScope` — Felder `_habitatSpeciesCatalog`, `_habitatRuleConfig`, Registrierung Service
   (`AsImplementedInterfaces().AsSelf()` wie üblich, inkl. `ISaveContributor`), Configs als Instanz (Fallback Defaults).
8. **Tests** (`HabitatRulesTests`, `HabitatServiceTests`, erweitert `SaveContributorTests`/Migration, `WellnessBalance`):
   jedes Default-Rezept erfüllt/knapp nicht erfüllt (Radius-Grenze, fehlende Sorte, Kategorie), ReefState-Bedingung,
   Verschmelzen gleicher Art, mehrere Arten an einem Garten, Kappung deterministisch, Einzug erst nach Zeit, Auszug erst nach
   15 s, kurzes Aufnehmen/Absetzen = kein Auszug, Anker verschieben = gleicher Lebensraum, Restore = sofort bewohnt mit
   `restored`, Bonus summiert + gedeckelt, Fortschritt-Texte („noch 1 Schwamm“), Save-Roundtrip + Migration 3 → 4.

## Nicht deine Dateien
`Assets/Editor/HabitatAnimalSetup.cs`, `HabitatSpeciesCatalog.asset`, Prefabs/Icons (B); Bewohner-Code (C); UI, `CLAUDE.md`,
Memory (D). `HabitatSpecies.cs`/`HabitatSpeciesCatalog.cs` nur additiv ändern und im Bericht nennen.

## Abschlussbericht
Zusätzlich: die finale öffentliche API von `IHabitatService`/`Habitat`/Fortschritt (Signaturen), damit C und D direkt
darauf bauen können.
