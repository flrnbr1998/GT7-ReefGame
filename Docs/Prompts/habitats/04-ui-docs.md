# 04 — Agent D: UI, Feedback, Integration, Doku

Lies zuerst `Docs/Prompts/habitats/00-overview.md`, `CLAUDE.md` (Sammlung-Reiter `CollectionPresenter`/`CollectionCategory`,
Karte `ReefMapPresenter`/`MapMarker`/`ReefMapLegend`/`ReefMapBaker`, Deko-Bau-Modus `DecorBuildHudPresenter`,
Planungsansicht `PlanningViewController`/`GroundRingView`, `PlayerStatsPanel`, `IHUDService.ShowNotification`, `ThemeText`,
`InventoryTheme`) und die Abschlussberichte von A, B, C am Ende dieses Auftrags.

## Aufgabe
1. **Einzug-Einblendung:** bei `OnHabitatInhabited(…, restored: false)` Notification „Eine Clownfisch-Familie ist bei deiner
   Gehirnkoralle eingezogen“ (+ Zone, falls bekannt: „… im Westlichen Riffsaum“), bei erster Entdeckung einer Art zusätzlich
   „Neue Art entdeckt: Clownfisch“ + `IFeedbackService`; Auszug leise („Der Sonnenbarsch-Schwarm ist weitergezogen“), gedrosselt.
   Nichts bei `restored`. Texte an einer Stelle (pure, getestet).
2. **Sammlung:** neue `CollectionCategory.Residents` („Bewohner“, eigenes Icon aus `Riff → Generate Inventory UI Sprites`
   oder vorhandenes), Slots je `HabitatSpecies` mit Icon aus dem Katalog, Anzahl = `TimesMovedIn`, unentdeckt = Silhouette;
   Tooltip zeigt auch für unentdeckte Arten das **Rezept als Hinweis** („Braucht: Gehirnkoralle + Schwamm in 6 m“) —
   Entdecken soll durch Ausprobieren gehen, aber nicht raten müssen.
3. **Übersicht:** Abschnitt „Lebensräume“ in `PlayerStatsPanel` (bewohnte Lebensräume je Art + aktueller Wellness-Bonus
   „+0,05 Wellness“).
4. **Karte:** Marker je bewohntem Lebensraum (Art-Icon, Cluster wie Korallen), Ebene „Lebensräume“ in Legende/Filter-Reiter
   (eigene Taste nur, wenn frei — sonst nur per Klick), Notiz „3 Lebensräume bewohnt“.
5. **Deko-Bau-Modus:** im Platzieren-Sub-Modus zeigt das HUD (Detail-/Status-Zeile oder eine neue Zeile — View von
   `DecorBuildHudView` nur additiv erweitern) über `IHabitatService.Progress` mit der Vorschau-Position und dem gewählten
   Stück den nächsten Lebensraum-Fortschritt: „Lebensraum: Clownfisch-Familie ✓“ bzw. „Clownfisch-Familie: noch 1 Schwamm“.
   Nur bei Änderung neu setzen, keine Allokationen je Frame. Achte auf Zeichen, die der Font hat (`FontCharset`; ✓ ggf.
   durch Raute/Text ersetzen).
6. **Planungsansicht (H):** Radius-Ringe der bewohnten **und** anstehenden Lebensräume (gestrichelt = Einzug läuft) in einer
   Farbe je Art, über `GroundRingView` (Pool wiederverwenden).
7. **Integration:** alle Agent-Teile zusammen prüfen (Events, Restored-Pfad, Bonus im Wellness, Save-Roundtrip), Reste/
   tote Methoden entfernen, Compile-Check aller Assemblies fehlerfrei, Tests unter Unity-Mono.
8. **Doku:** `CLAUDE.md` — Projekt-Übersicht (Deko = Lebensraum), Wellness-Formel (Bonus), Architektur-Übersicht (neue
   Klassen von A–D), neuer **[DONE, Code]**-Eintrag „Lebensräume aus Deko“ unter Phase 2 (Warum, Rezept-Tabelle,
   Entscheidungen des Nutzers, Regeln, Bewohner-Stile, Editor-Reihenfolge, Tests, Offen/Play-Test). Memory:
   `architecture_refactor_state.md`, `vcontainer_bindings.md`. `Docs/Prompts/habitats/STATUS.md` (Muster:
   `Docs/Prompts/STATUS.md`): Stand je Agent, Teststand, Editor-Menüs in Reihenfolge, Annahmen.

## Abschlussbericht
Deutsch, knapp, für den Nutzer: was jetzt im Spiel passiert (Rezept-Tabelle), welche Editor-Menüs in welcher Reihenfolge
(erwartet: Setup Habitat Animals → Setup Habitats → ggf. Generate Inventory UI Sprites / Setup Inventory Panel → Szene
speichern), Teststand, was nur im Play-Test prüfbar ist.
