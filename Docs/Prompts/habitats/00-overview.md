# Lebensräume aus Deko — Gesamtbild (von allen Teil-Prompts zu lesen)

## Warum
Deko-Korallen sind bisher reine Optik (bewusst ohne Wellness-Einfluss). Der Nutzer hat neue Tiermodelle in
`Assets/Art/Animals/` gelegt und möchte, dass Deko als **Lebensraum** gilt: platziert man passende Deko nahe beieinander,
zieht dort eine Tierfamilie ein (z. B. Gehirnkoralle + Schwamm → Clownfisch-Familie) und bleibt immer in einem Radius
um diesen Lebensraum. Das macht den Deko-Garten zu einem Spielziel und passt zum gemütlichen Lebens-Sim ohne Ende.

## Entscheidungen des Nutzers (03.12.2026)
- **Bluegill** (Sonnenbarsch, eigentlich Süßwasser) = einfacher Schwarmfisch für den ersten, billigsten Lebensraum.
  **Myllokunmingia** (Urzeit-Fisch) = seltener Prestige-Bewohner eines großen, vielfältigen Gartens.
- **Hammerhai** und **animierter Mantarochen** sind **neue** Lebensraum-Bewohner. Hai Henrik und Mantarochen Mira
  (Quest-Tiere, `AnimalType`) bleiben unverändert.
- **Kleiner, gedeckelter Wellness-Bonus** je bewohntem Lebensraum. Dazu Sammlung-Einträge, Karten-Marker und eine
  Einblendung beim Einzug.

## Assets (Ordner → Art)
| Ordner | Inhalt | Art (`HabitatSpecies`) |
|---|---|---|
| `lownfish/` (Tippfehler für clownfish) | `source/anime1.fbx` + Base/Metallic/Normal(OpenGL)/Opacity | `Clownfish` |
| `yellow-tang-fish/` | `source/Fish 3_2.fbx` + Base/Alpha/Metallic/Normal/Roughness (UDIM 1001) | `YellowTang` |
| `model_70a_-_bluegill/` | `scene.gltf` + `scene.bin` (UniGLTF, wie `turtle.gltf`), `license.txt` | `Bluegill` |
| `firefly-squid/` | `source/Amime.fbx` + Base/Metallic/Normal(OpenGL)/`Opacityаа.png` (kyrillische Zeichen im Namen!) | `FireflySquid` |
| `firefly-squid-glowing/` | `source/Sveta.fbx` + nur `Emissive` | `FireflySquid` (leuchtende Variante, `alternatePrefab`) |
| `manta-ray-birostris-animated/` | `source/dd404….fbx.fbx` + Diffuse/Normal/Spec (jpg) | `MantaRay` (Riffmanta) |
| `great-hammerhead/` | `source/molot_anima.fbx` + Base/Metallic/**Normal_DirectX**/Roughness | `Hammerhead` |
| `myllokunmingia-fengjiaoa/` | `source/myllokunmingia.zip` (noch entpacken!) + diffuse/normal | `Myllokunmingia` |

## Lebensraum-Rezepte (Default, tunebar im `HabitatRuleConfig`)
Ein **Lebensraum** entsteht um ein **Anker-Stück**: alle Anforderungen müssen von platzierter Deko innerhalb des Radius
(horizontal, um den Anker) erfüllt sein. Kategorien = `DecorCoralCatalog.Entry.category`, Sorten = Deko-IDs
(`pilzkoralle`, `euphyllia_klein`, `euphyllia_spitze`, `schwamm_lang`, `schwamm_kurz`, `gehirnkoralle`, `plattenkoralle`,
`elfenbeinbusch`, `weichkoralle_1…6`).

| Art | Anker | Anforderungen im Radius | Radius | Mind. ReefState | Einzug nach | Gruppe | Bonus |
|---|---|---|---|---|---|---|---|
| Sonnenbarsch-Schwarm | beliebige Deko | ≥ 2 Deko-Stücke (beliebig) | 8 m | — | 20 s | 8–12 | +0,01 |
| Clownfisch-Familie | `gehirnkoralle` | + ≥ 1 Schwamm (`schwamm_lang`/`schwamm_kurz`) | 6 m | — | 20 s | 3–4 | +0,02 |
| Doktorfisch-Schwarm | Steinkoralle | ≥ 3 Steinkorallen (Kategorie) | 10 m | — | 30 s | 6–10 | +0,02 |
| Leuchtkalmar-Gruppe | `elfenbeinbusch` | + ≥ 2 Weichkorallen | 8 m | — | 30 s | 4–6 | +0,03 |
| Riffmanta | `plattenkoralle` | + ≥ 4 Weichkorallen | 15 m | Recovering | 60 s | 1 | +0,04 |
| Hammerhai-Paar | beliebige Deko | ≥ 8 Deko aus allen 3 Kategorien | 20 m | Restored | 90 s | 2 | +0,05 |
| Urzeit-Fischgruppe (Myllokunmingia) | `pilzkoralle` | ≥ 10 Deko, ≥ 6 verschiedene Sorten, beide Euphyllia | 15 m | Restored | 300 s | 3–5 | +0,05 |

**Regeln (eine Stelle, pure C#, getestet):**
- Selten = strenges Rezept + lange Einzugszeit, **kein Zufall** (testbar, verlässlich).
- Ein Deko-Stück darf zu mehreren Arten beitragen (ein Garten kann mehrere Arten beherbergen).
- Gleiche Art: Kandidaten, deren Anker näher als `2 × Radius` liegen, verschmelzen zu **einem** Lebensraum (gewinnt: mehr
  passende Deko, bei Gleichstand der kleinere Handle) → keine zwei Clownfisch-Familien am selben Stein.
- Höchstens `maxHabitatsPerSpecies` (4) bewohnte Lebensräume je Art, höchstens `maxResidents` (80) Tiere insgesamt.
- Identität = Art + Handle des Ankers (`DecorPlacement.Handle`). Verschiebt der Spieler den Anker (`IDecorCoralService.Move`)
  und das Rezept bleibt erfüllt, zieht der Lebensraum mit (kein Auszug, Tiere schwimmen hinterher).
- **Einzug:** Rezept ununterbrochen erfüllt für `moveInSeconds` → bewohnt. **Auszug:** unerfüllt für `moveOutSeconds`
  (15 s) → verlassen (Hysterese gegen kurzes Aufnehmen/Absetzen im Deko-Bau-Modus; Deko, die gerade **getragen** wird,
  zählt am alten Platz weiter, weil der Datensatz dort bleibt).
- **Laden:** erfüllte Lebensräume sind sofort bewohnt, ohne Einzugszeit und ohne Einblendung.
- **Wellness-Bonus:** Summe der Boni aller bewohnten Lebensräume, gedeckelt bei `maxHabitatBonus` 0,15 — Aufräumen bleibt
  der Hauptweg. Einzige Formelstelle bleibt `WellnessBalance.Compute` (Bonus als zusätzlicher Parameter). Kein
  Rückkopplungs-Flackern: Bonus-Arten mit ReefState-Bedingung ziehen erst nach `moveInSeconds` ein und erst nach
  `moveOutSeconds` aus; die ReefState-Hysterese (0,05) bleibt.

## Verhalten der Bewohner (Agent C)
- Bleiben immer im `homeRadius` um ihren Lebensraum, im Höhenband über Grund und unter der Wasseroberfläche.
- Stile (`HabitatMovementStyle`): Family (Clownfisch: dicht an der Anker-Deko, kurze Ausflüge, zurückhuschen), School
  (Sonnenbarsch, Doktorfisch: Boids in einer Kugel um das Zentrum), Drift (Leuchtkalmar: langsam, pulsierend, Leuchten),
  Glide (Riffmanta: weite Kreise darüber), Patrol (Hammerhai-Paar: Patrouille am Rand eines weiten Radius).
- Einzug: Tiere schwimmen von außerhalb herein (ist der Spieler weit weg, erscheinen sie einfach). Auszug: wegschwimmen +
  ausblenden.
- Keine Collider (Layer „Ignore Raycast“) → blockieren weder Spieler, Kamera, Aufheben-Strahl, Pflanzen noch den
  Bearbeiten-Strahl des Deko-Bau-Modus. Keine Quest-Tiere, kein `AnimalQuestGiver`, nicht in `SharkMovement.Active`
  (sonst flöhen alle Schwärme dauernd vor dem Hammerhai).
- LOD: weiter als ~70 m von der Kamera → Simulation + Renderer aus; der Lebensraum-Zustand läuft weiter.

## Aufteilung + Datei-Besitz (nicht in fremde Dateien schreiben)
| # | Agent | Inhalt | Startet |
|---|---|---|---|
| 01 | A — Regeln & Service | Core: Rezepte, Erkennung, Einzug/Auszug, Service, Spielstand, Wellness-Bonus, Scope-Bindings, Tests | sofort |
| 02 | B — Assets & Prefabs | Editor-Menü `Riff → Setup Habitat Animals`: Import, Materialien, Animation, Prefabs, Icons, Katalog-Asset | parallel zu A |
| 03 | C — Bewohner zur Laufzeit | Spawnen, Bewegung je Stil, Einzug/Auszug, Leuchten, LOD | nach A + B |
| 04 | D — UI, Feedback, Doku | Einblendung, Sammlung „Bewohner“, Karte, Deko-Bau-HUD-Hinweis, Planungsansicht, `CLAUDE.md`, Memory, STATUS | nach C |

**Vertrag (schon angelegt, nur additiv ändern und im Bericht nennen):**
- `Assets/Scripts/Core/Config/HabitatSpecies.cs` — `HabitatSpecies`, `HabitatMovementStyle`, `HabitatSpeciesNames`.
- `Assets/Scripts/Core/Config/HabitatSpeciesCatalog.cs` — Optik/Bewegung je Art (Prefab, Gruppengröße, Radius, Tempo …).
  Rezepte gehören **nicht** hinein, sondern in Agent A's `HabitatRuleConfig`.
- Felder im `GameLifetimeScope` (legt A an): `_habitatSpeciesCatalog` (`HabitatSpeciesCatalog`), `_habitatRuleConfig`
  (`HabitatRuleConfig`). Agent B's Menü weist `_habitatSpeciesCatalog` per `SerializedObject` über genau diesen Namen zu.
- Asset-Pfade: `Assets/Settings/HabitatSpeciesCatalog.asset` (B), `Assets/Settings/HabitatRuleConfig.asset` (A, per Menü
  `Riff → Setup Habitats`), Prefabs `Assets/Art/HabitatAnimals/<Species>/<Species>.prefab`, Icons
  `Assets/Sprites/HabitatIcons/<Species>.png` (B).

## Gemeinsame Regeln
- Lies `CLAUDE.md` vollständig (Architektur, Coding-Regeln, Deko-Abschnitte: Prompt 10, Deko-Platzierung, Deko-Bau-Modus;
  Tierbewegung + Schwarmverhalten; Spielstände). Clean Architecture/VContainer, Interfaces nur in `Core/Interfaces/`,
  Core referenziert Gameplay nicht, pure Logik in Core mit EditMode-Tests (`Assets/Tests/EditMode/`), keine Editor-usings in
  Runtime, `_camelCase`, Kommentare nur fürs Why, Ubiquitous Language (neu: **Habitat/Lebensraum**, **Resident/Bewohner**).
- **Nie anfassen:** `Assets/Tilt Five/`, `Assets/Plugins/FMOD/`, `Assets/UniGLTF/`, `Assets/VRMShaders/`.
- `Riff.unity` nicht per Text editieren; Szenen-/Asset-Aufbau über idempotente Editor-Menüs unter `Riff → …`. Keine `.meta`
  für neue `.cs` von Hand anlegen. Der Nutzer führt die Menüs selbst aus.
- **Nichts committen, nichts zurücksetzen** — der Arbeitsbaum hat viele uncommittete Änderungen anderer Features.
- Unity ist vermutlich offen → kein Batchmode. **Compile-Check offline** mit
  `bash C:/Users/flrnb/AppData/Local/Temp/claude/s/729172525626/scratchpad/build/build.sh` (Roslyn gegen die Unity-DLLs, alle
  Assemblies; Ausgangsstand: 0 Fehler). Tests unter Unity-Mono: `bash …/build/runtests.sh` nach dem Build (Tests mit
  nativen Unity-APIs wie `Quaternion.LookRotation`, `JsonUtility`, GameObjects scheitern dort erwartbar — nennen, nicht
  „reparieren“). Laufen parallel andere Agents, können Fehler in **deren** Dateien auftreten: ignorieren und nennen.
- `CLAUDE.md` und Memory-Dateien **nur Agent D**. A, B, C schreiben ihre Doku-Notizen in den Abschlussbericht.
- Abschlussbericht deutsch, knapp: Änderungen je Datei, öffentliche API für die Nachfolger, Abweichungen vom Plan mit Grund,
  Teststand (Compile + Tests), Editor-Menüs in Reihenfolge, was nur im Play-Test prüfbar ist.
