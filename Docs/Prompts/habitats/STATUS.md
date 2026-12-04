# Status „Lebensräume aus Deko“ (automatischer Lauf vom 03.12.2026)

Alle vier Teil-Prompts sind im Code umgesetzt. **Nichts committet, nichts gepusht** (Branch `refactor/vcontainer-clean-arch`).

| # | Agent | Prompt | Status |
|---|---|---|---|
| 01 | A | Regeln + Service (`HabitatRules`, `HabitatService`, Bonus in `WellnessBalance`, Save v4) | fertig (Code) |
| 02 | B | Assets + Prefabs (`Riff → Setup Habitat Animals`, Shader `Riff/Habitat Animal`, `HabitatSpeciesCatalog`) | fertig (Code), Menü nicht ausgeführt |
| 03 | C | Bewohner zur Laufzeit (`HabitatResidentDirector`, `HabitatResidentGroup`, `HabitatResidentMath`) | fertig (Code) |
| 04 | D | UI, Feedback, Doku (Einblendung, Sammlung „Bewohner“, Übersicht, Karte, Deko-Bau-HUD, Planungsansicht, CLAUDE.md, Memory) | fertig (Code) |

Details: `CLAUDE.md`, Eintrag **„Lebensräume aus Deko“** (Phase 2), inkl. Rezept-Tabelle und Entscheidungen.

## Wie geprüft wurde – und was nicht

- Unity hatte das Projekt offen, kein Batchmode.
- **Kompiliert:** alle Assemblies (Core, Input, Gameplay, Tests, Infrastructure/Assembly-CSharp, Editor) offline mit Roslyn gegen die Unity-2021.3-DLLs — 0 Fehler.
- **Tests:** EditMode-Tests per Reflection-Runner unter Unity-Mono: **552 grün, 0 rot**, 248 nicht lauffähig (brauchen native Unity-APIs wie `Quaternion.Euler`, `JsonUtility`, GameObjects — laufen im Unity-Test-Runner).
- **Nicht geprüft:** Shader nicht in Unity kompiliert, kein Play-Test, keine Editor-Menüs ausgeführt, keine Performance-Messung (80 Bewohner).
- **Meta-Dateien:** für neue `.cs`/Shader erzeugt Unity sie beim nächsten Öffnen — danach mit committen.

## Editor-Menüs in dieser Reihenfolge

Mit geöffneter `Assets/Scenes/Riff.unity`:

1. **Riff → Setup Habitat Animals** — Import-Einstellungen der 6 FBX, Materialien, Prefabs, Icons, `HabitatSpeciesCatalog.asset`, Zuweisung im `GameLifetimeScope`.
2. **Riff → Setup Habitats** — `HabitatRuleConfig.asset` (Rezepte, nie überschrieben), Zuweisung im `GameLifetimeScope`.
3. **Riff → Generate Inventory UI Sprites** — nur falls noch nicht gelaufen.
4. **Riff → Setup Inventory Panel** — Übersicht-Abschnitt „Lebensräume“, Sammlung-Kategorie „Bewohner“, Karten-Filter „Lebensräume“.
5. **Szene speichern.**

## Annahmen / Abweichungen

- Zone in der Einblendung als „– Zone „Westlicher Riffsaum““ statt gebeugt „im Westlichen Riffsaum“ (Zonen-Namen tragen ihre Adjektivendung, wie in den Quest-Texten). Der Deko-Name wird gebeugt („deiner Gehirnkoralle“).
- „Neue Art entdeckt“ und Einzug als **eine** zweizeilige Notification (zwei hintereinander hätten sich überschrieben).
- ✓ aus dem Auftrag durch Text ersetzt („– entsteht hier“, „– erfüllt“, „– bewohnt“): kein Glyph im UI-Font.
- Karten-Ebene „Lebensräume“ auf Taste **L** (war frei), Default ein.
- Auszug leise: höchstens alle 20 s, Einblendungen mit 4 s Abstand, max. 3 in der Warteschlange; nichts bei geladenen Lebensräumen.
- `FlockManager` für Bewohner bewusst nicht wiederverwendet (Agent C: nicht deterministisch, keine Laufzeit-API).
- Lebensräume werden nicht gespeichert (aus der Deko abgeleitet), nur entdeckte Arten + Einzugszähler.

## Nur im Play-Test prüfbar

- Kopfrichtung/Animation der Modelle (Kalmar, Manta, Doktorfisch, Bluegill), Bluegill-UniGLTF-Import, 16-bit-Normal-Map des Hammerhais
- Größen, Tempo, Höhenband je Art; Einzugs-Gefühl (Zeiten, Hereinschwimmen)
- Lesbarkeit der Deko-Bau-HUD-Zeile, der Karten-Icons und der zweizeiligen Notification (Legacy-Label)
- Kosten von 80 Bewohnern
